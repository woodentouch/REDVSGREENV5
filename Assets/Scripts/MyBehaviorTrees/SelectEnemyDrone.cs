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
    public float woundedPriorityBonus = 2f;
    public float protectTurretWeight = 2.2f;
    public float protectDroneWeight = 2.5f;
    public float healingTurretBonus = 3f;
    public float protectTurretRadius = 35f;
    public float protectDroneRadius = 28f;

    public override void OnAwake()
    {
        m_ArmyElement =(IArmyElement) GetComponent(typeof(IArmyElement));
    }

    public override TaskStatus OnUpdate()
    {
        if (m_ArmyElement.ArmyManager == null) return TaskStatus.Running; // la reference a l'armee n'a pas encore ete injectee

        if (!(m_ArmyElement.ArmyManager is ArmyManagerRed))
        {
            return PickRandomDrone();
        }

        float min = minRadius != null ? Mathf.Max(0f, minRadius.Value) : 0f;
        float max = maxRadius != null && maxRadius.Value > 0f ? maxRadius.Value : Mathf.Infinity;
        var best = FindBestTarget<Drone>(min, max);

        if (best == null)
        {
            if (target != null) target.Value = null;
            return TaskStatus.Failure;
        }

        if (target != null) target.Value = best;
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

    Transform FindBestTarget<T>(float minRadiusValue, float maxRadiusValue) where T : ArmyElement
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

            float score = ComputeScore(enemy, distance, enemy.transform.position);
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
}
