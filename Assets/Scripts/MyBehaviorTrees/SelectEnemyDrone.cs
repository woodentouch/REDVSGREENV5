using UnityEngine;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("MyTasks")]
[TaskDescription("Select non targeted enemy Drone")]
public class SelectEnemyDrone : Action
{
    IArmyElement m_ArmyElement;
    public SharedTransform target;
    public SharedFloat minRadius;
    public SharedFloat maxRadius;
    public float distanceWeight = 1.1f;
    public float woundedPriorityBonus = 3.5f;
    public float protectTurretWeight = 2.2f;
    public float protectDroneWeight = 2.5f;
    public float healingTurretBonus = 3f;
    public float protectTurretRadius = 35f;
    public float protectDroneRadius = 28f;
    [UnityEngine.Tooltip("Hard cap so turrets don't waste salvos on very distant drones at spawn.")]
    public float turretMaxEngageDistance = 45f;
    [UnityEngine.Tooltip("How long a turret keeps its target before considering a retarget (if still alive).")]
    public float turretRetargetCooldown = 1.0f;
    [UnityEngine.Tooltip("Bonus for enemies close to martyr turrets (area denial).")]
    public float martyrThreatBonus = 3.5f;
    public float martyrThreatRadius = 40f;
    [Header("Squad bully mode")]
    [UnityEngine.Tooltip("If true, squads keep their target until it dies instead of retargeting every tick.")]
    public bool squadPersistentTarget = true;

    Transform m_LastTarget;
    float m_LastLockTime;
    int m_OpeningShots;

    public override void OnAwake()
    {
        m_ArmyElement =(IArmyElement) GetComponent(typeof(IArmyElement));
    }

    public override void OnStart()
    {
        m_LastTarget = null;
        m_LastLockTime = -999f;
    }

    public override TaskStatus OnUpdate()
    {
        if (m_ArmyElement.ArmyManager == null) return TaskStatus.Running; // la reference a l'armee n'a pas encore ete injectee

        if (!(m_ArmyElement.ArmyManager is ArmyManagerRed redManager))
        {
            return PickRandomDrone();
        }

        float min = minRadius != null ? Mathf.Max(0f, minRadius.Value) : 0f;
        float max = maxRadius != null && maxRadius.Value > 0f ? maxRadius.Value : Mathf.Infinity;

        bool isTurret = m_ArmyElement is Turret;

        // Tourelles : focus first sur la tourelle verte la plus proche encore en vie
        if (isTurret)
        {
            var enemyTurret = FindBestEnemyTurret(min, max);
            if (enemyTurret != null)
            {
                target.Value = enemyTurret;
                m_LastTarget = enemyTurret;
                m_LastLockTime = Time.time;
                RedBattleLogger.Log($"Turret hard-focus enemy turret: {enemyTurret.name}");
                return TaskStatus.Success;
            }
        }

        var best = FindBestTarget<Drone>(min, max, isTurret ? redManager : null, false);

        if (best == null)
        {
            if (target != null) target.Value = null;
            return TaskStatus.Failure;
        }

        // Mode bully : si une cible existe déjà et est vivante, on la garde pour éviter le sur-retarget
        if (squadPersistentTarget && target != null && target.Value != null && IsAlive(target.Value))
        {
            return TaskStatus.Success;
        }

        if (target != null) target.Value = best;
        m_LastTarget = best;
        m_LastLockTime = Time.time;
        if (isTurret)
        {
            redManager.AssignTurretFocusTarget(best);
        }
        RedBattleLogger.Log($"Drone threat selected: {best.name}");
        return TaskStatus.Success;

    }

    TaskStatus PickRandomDrone()
    {
        float min = minRadius != null ? Mathf.Max(0f, minRadius.Value) : 0f;
        float max = maxRadius != null && maxRadius.Value > 0f ? maxRadius.Value : Mathf.Infinity;
        var random = m_ArmyElement.ArmyManager.GetRandomEnemy<Drone>(transform.position, min, max);
        if (target != null)
        {
            target.Value = random != null ? random.transform : null;
        }
        return random != null ? TaskStatus.Success : TaskStatus.Failure;
    }

    Transform FindBestTarget<T>(float minRadiusValue, float maxRadiusValue, ArmyManagerRed redManager = null, bool isMartyrTurret = false) where T : ArmyElement
    {
        Vector3 origin = transform.position;
        float bestScore = float.MinValue;
        Transform best = null;

        foreach (var enemy in m_ArmyElement.ArmyManager.GetEnemyElements<T>())
        {
            if (enemy == null) continue;
            float distance = Vector3.Distance(origin, enemy.transform.position);
            if (distance < minRadiusValue || distance > maxRadiusValue)
            {
                continue;
            }

            if (redManager != null && turretMaxEngageDistance > 0f && distance > turretMaxEngageDistance)
            {
                continue; // trop loin pour un tir utile (balistique lente)
            }

            float score = ComputeScore(enemy, distance, enemy.transform.position);
            if (redManager != null && martyrThreatBonus > 0f)
            {
                score += MartyrBias(enemy.transform.position, redManager);
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = enemy.transform;
            }
        }

        return best;
    }

    Transform FindBestEnemyTurret(float minRadiusValue, float maxRadiusValue)
    {
        Vector3 origin = transform.position;
        float bestScore = float.MinValue;
        Transform best = null;
        foreach (var enemy in m_ArmyElement.ArmyManager.GetEnemyElements<Turret>())
        {
            if (enemy == null) continue;
            float distance = Vector3.Distance(origin, enemy.transform.position);
            if (distance < minRadiusValue || distance > maxRadiusValue) continue;
            float score = Mathf.Max(0.05f, 1f / (distanceWeight + distance));
            var health = enemy.GetComponentInChildren<Health>();
            if (health != null && health.MaxValue > 0f)
            {
                float ratio = Mathf.Clamp01(health.Value / health.MaxValue);
                score += (1f - ratio) * woundedPriorityBonus;
            }
            if (score > bestScore)
            {
                bestScore = score;
                best = enemy.transform;
            }
        }
        return best;
    }

    float ComputeScore(ArmyElement enemy, float distance, Vector3 position)
    {
        float score = Mathf.Max(0.05f, 1f / (distanceWeight + distance));

        var health = enemy.GetComponentInChildren<Health>();
        if (health != null && health.MaxValue > 0f)
        {
            float ratio = Mathf.Clamp01(health.Value / health.MaxValue);
            score += (1f - ratio) * woundedPriorityBonus;
        }

        score += ProtectionBias(position);
        return score;
    }

    float ProtectionBias(Vector3 enemyPos)
    {
        float score = 0f;
        float turretRadius = Mathf.Max(1f, protectTurretRadius);
        float droneRadius = Mathf.Max(1f, protectDroneRadius);

        foreach (var turret in m_ArmyElement.ArmyManager.GetFriendlyElements<Turret>())
        {
            if (turret == null) continue;
            float dist = Vector3.Distance(enemyPos, turret.transform.position);
            if (dist < turretRadius)
            {
                score += protectTurretWeight * (turretRadius - dist) / turretRadius;
            }
            if (healingTurretBonus > 0f && turret.GetComponent<RedHealingTurret>() != null)
            {
                score += healingTurretBonus * Mathf.Clamp01((turretRadius - dist) / turretRadius);
            }
        }

        foreach (var drone in m_ArmyElement.ArmyManager.GetFriendlyElements<Drone>())
        {
            if (drone == null) continue;
            float dist = Vector3.Distance(enemyPos, drone.transform.position);
            if (dist < droneRadius)
            {
                score += protectDroneWeight * (droneRadius - dist) / droneRadius;
            }
        }

        return score;
    }

    float MartyrBias(Vector3 enemyPos, ArmyManagerRed redManager)
    {
        float score = 0f;
        return score;
    }

    Transform FindGuardianTarget(ArmyManagerRed redManager, float minRadiusValue, float maxRadiusValue)
    {
        return null;
    }

    bool IsNearMartyr(Vector3 pos, ArmyManagerRed redManager)
    {
        return false;
    }

    bool IsAlive(Transform t)
    {
        if (t == null) return false;
        var health = t.GetComponentInChildren<Health>();
        return t.gameObject.activeInHierarchy && (health == null || health.Value > 0f);
    }
}
