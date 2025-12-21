using System.Collections.Generic;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Targeting")]
[TaskDescription("Locks an enemy that threatens the red home position, prioritizing drones and units near allies.")]
public class AcquirePriorityTarget : Action
{
    public SharedTransform target;
    public SharedFloat maxSearchRadius = 120f;
    public SharedFloat protectTurretRadius = 40f;
    public SharedFloat protectDroneRadius = 32f;
    public float protectTurretWeight = 2.5f;
    public float protectDroneWeight = 3.5f;
    public float distanceWeight = 1.2f;
    public float droneBias = 6f;
    public float turretBias = 2f;
    [UnityEngine.Tooltip("Reduces long range picks so each squad focuses nearby enemies")]
    public float proximityBonus = 0.6f;
    [UnityEngine.Tooltip("Penalty applied when a target sits far beyond the preferred distance.")]
    public float beyondRangePenalty = 0.25f;
    [UnityEngine.Tooltip("Encourages finishing weakened targets to reduce enemy DPS quickly.")]
    public float woundedPriorityBonus = 2.25f;
    [UnityEngine.Tooltip("Extra bias to protect healing turrets when enemies get close.")]
    public float healingTurretBonus = 4f;
    public float healingTurretRadius = 28f;
    [UnityEngine.Tooltip("Multiplier on drone targeting while Phase 1 is running.")]
    public float phaseOneDroneFocus = 1.75f;
    [UnityEngine.Tooltip("Penalty on turret targeting while Phase 1 is running.")]
    public float phaseOneTurretPenalty = 0.6f;
    [UnityEngine.Tooltip("Penalty on turret targeting while enemy drones are still alive (outside Phase 1).")]
    public float liveDroneTurretPenalty = 0.75f;
    [UnityEngine.Tooltip("Non-anti-turret squads can target turrets only when enemy drones are below this count.")]
    public int allowTurretWhenEnemyDronesBelow = 4;
    [UnityEngine.Tooltip("After this time (seconds), force squads to prioritize drones to finish the match.")]
    public float forceDroneFocusAfter = 32f;
    [UnityEngine.Tooltip("Multiplier applied to drone targeting after the forced focus time.")]
    public float forceDroneFocusBoost = 2.5f;

    IArmyElement m_Element;
    static float s_LastLogTime;

    public override void OnAwake()
    {
        m_Element = (IArmyElement)GetComponent(typeof(IArmyElement));
    }

    public override TaskStatus OnUpdate()
    {
        if (m_Element == null || m_Element.ArmyManager == null)
        {
            return TaskStatus.Running;
        }

        var redManager = m_Element.ArmyManager as ArmyManagerRed;
        var squadRole = redManager != null ? redManager.GetSquadRole(m_Element) : ArmyManagerRed.SquadRole.AntiDroneClose;
        float droneWeight = droneBias;
        float turretWeight = turretBias;
        bool phaseOne = redManager != null && redManager.IsPhaseOneActive;
        int enemyDroneCount = redManager != null ? redManager.CountEnemies<Drone>() : 0;
        int enemyTurretCount = redManager != null ? redManager.CountAliveEnemies<Turret>() : 0;
        bool dronesAlive = enemyDroneCount > 0;
        int turretThreshold = allowTurretWhenEnemyDronesBelow;
        if (redManager != null)
        {
            turretThreshold = Mathf.Max(0, redManager.TurretSwitchEnemyDroneThreshold);
        }
        bool allowTurretTargets = enemyDroneCount <= turretThreshold;
        bool turretRush = redManager != null && redManager.TurretRushActive;
        switch (squadRole)
        {
            case ArmyManagerRed.SquadRole.AntiDroneFar:
                droneWeight *= 1.5f;
                break;
            case ArmyManagerRed.SquadRole.AntiTurret:
                turretWeight *= 4f;
                droneWeight *= 0.35f;
                break;
        }

        if (phaseOne)
        {
            droneWeight *= phaseOneDroneFocus;
            turretWeight *= phaseOneTurretPenalty;
        }

        if (dronesAlive && squadRole != ArmyManagerRed.SquadRole.AntiTurret)
        {
            turretWeight *= liveDroneTurretPenalty;
        }
        if (turretRush && enemyTurretCount > 0)
        {
            allowTurretTargets = true;
            turretWeight = Mathf.Max(turretWeight, 10f);
            droneWeight = 0f;
        }
        else
        {
            if (!allowTurretTargets)
            {
                turretWeight = 0f;
            }

            if (enemyTurretCount == 0)
            {
                allowTurretTargets = false;
                turretWeight = 0f;
                droneWeight *= 1.5f;
            }
        }

        bool forceDroneFocus = enemyDroneCount > 0
            && (enemyTurretCount == 0 || (forceDroneFocusAfter > 0f && Timer.Value >= forceDroneFocusAfter));
        if (forceDroneFocus)
        {
            turretRush = false;
            allowTurretTargets = false;
            turretWeight = 0f;
            droneWeight *= forceDroneFocusBoost;
            if (redManager != null)
            {
                redManager.AssignTurretFocusTarget(null);
            }
        }

        float fallbackDroneWeight = droneWeight;

        if (forceDroneFocus && enemyTurretCount == 0 && redManager != null)
        {
            var endgameTarget = redManager.GetOrSelectEndgameDroneTarget();
            if (endgameTarget != null)
            {
                if (target != null)
                {
                    target.Value = endgameTarget;
                }
                redManager.AssignSquadTarget(m_Element, endgameTarget);
                return TaskStatus.Success;
            }
        }
        if (turretRush && enemyTurretCount > 0 && redManager != null)
        {
            var rushTarget = redManager.GetTurretFocusTarget();
            if (IsValidTurretTarget(rushTarget))
            {
                if (target != null)
                {
                    target.Value = rushTarget;
                }
                redManager.AssignSquadTarget(m_Element, rushTarget);
                RedBattleLogger.Log($"Squad target set to {rushTarget.name}");
                return TaskStatus.Success;
            }
        }

        var sharedTarget = redManager?.GetSquadTarget(m_Element);
        if (sharedTarget != null)
        {
            bool isTurret = sharedTarget.GetComponent<Turret>() != null;
            if (forceDroneFocus && isTurret && redManager != null)
            {
                redManager.ClearSquadTarget(m_Element);
            }
            else if (turretRush && !isTurret && redManager != null)
            {
                redManager.ClearSquadTarget(m_Element);
            }
            else if (isTurret && !allowTurretTargets && redManager != null)
            {
                redManager.ClearSquadTarget(m_Element);
            }
            else if (target != null)
            {
                if (Timer.Value >= 30f)
                {
                    RedBattleLogger.Log($"[After30s] Reusing squad target: {sharedTarget.name}");
                }
                target.Value = sharedTarget;
                RedBattleLogger.Log($"Squad target reused: {sharedTarget.name}");
                return TaskStatus.Success;
            }
        }

        var origin = transform.position;
        var baseRadius = Mathf.Max(5f, maxSearchRadius != null && maxSearchRadius.Value > 0f ? maxSearchRadius.Value : 120f);
        float bestScore = float.MinValue;
        Transform bestTarget = null;

        var droneRadius = ResolveSearchRadius(squadRole, false, baseRadius);
        var turretRadius = ResolveSearchRadius(squadRole, true, baseRadius);
        if (!allowTurretTargets)
        {
            turretRadius = 0f;
            turretWeight = 0f;
        }

        if (!turretRush || enemyTurretCount == 0)
        {
            Evaluate(m_Element.ArmyManager.GetEnemyElements<Drone>(), droneWeight, origin, droneRadius, squadRole, false, ref bestTarget, ref bestScore);
            Evaluate(m_Element.ArmyManager.GetEnemyElements<FlyingDrone>(), droneWeight * 0.9f, origin, droneRadius, squadRole, false, ref bestTarget, ref bestScore);
        }
        if (allowTurretTargets && turretRadius > 0.1f)
        {
            Evaluate(m_Element.ArmyManager.GetEnemyElements<Turret>(), turretWeight, origin, turretRadius, squadRole, true, ref bestTarget, ref bestScore);
        }

        if (bestTarget == null && turretRush && enemyTurretCount > 0)
        {
            Evaluate(m_Element.ArmyManager.GetEnemyElements<Drone>(), fallbackDroneWeight, origin, droneRadius, squadRole, false, ref bestTarget, ref bestScore);
            Evaluate(m_Element.ArmyManager.GetEnemyElements<FlyingDrone>(), fallbackDroneWeight * 0.9f, origin, droneRadius, squadRole, false, ref bestTarget, ref bestScore);
            if (bestTarget != null)
            {
                RedBattleLogger.Log("AcquirePriorityTarget: turret rush had no valid turret, fallback to drones");
                if (Timer.Value >= 30f)
                {
                    RedBattleLogger.Log($"[After30s] Turret rush fallback target: {bestTarget.name}");
                }
            }
        }

        // Fallback : si rien trouvé, on prend le plus proche ennemi (ignore les rayons/pondérations) pour éviter l'inactivité.
        if (bestTarget == null)
        {
            if (turretRush && enemyTurretCount > 0)
            {
                bestTarget = FindNearestTurret(origin, 500f);
            }
            if (bestTarget == null)
            {
                bestTarget = FindNearestEnemyAny(origin, 500f, allowTurretTargets);
            }
            if (bestTarget == null)
            {
                if (target != null)
                {
                    target.Value = null;
                }
                if (Timer.Value >= 30f)
                {
                    RedBattleLogger.Log("[After30s] AcquirePriorityTarget: no enemy found (even fallback)");
                }
                RedBattleLogger.Log("AcquirePriorityTarget: no enemy found (even fallback)");
                return TaskStatus.Failure;
            }
            bestScore = -1f; // marqueur sans importance
            RedBattleLogger.Log($"AcquirePriorityTarget: fallback to nearest {bestTarget.name}");
            if (Timer.Value >= 30f)
            {
                RedBattleLogger.Log($"[After30s] Fallback target: {bestTarget.name}");
            }
        }

        if (bestTarget == null)
        {
            if (target != null)
            {
                target.Value = null;
            }
            return TaskStatus.Failure;
        }

        if (Timer.Value >= 30f && Time.time - s_LastLogTime > 0.5f)
        {
            float dist = Vector3.Distance(origin, bestTarget.position);
            RedBattleLogger.Log($"[After30s] AcquirePriorityTarget chose {bestTarget.name} (role={squadRole}, score={bestScore:0.00}, dist={dist:0.0}, droneRadius={droneRadius:0.0}, turretRadius={turretRadius:0.0})");
            s_LastLogTime = Time.time;
        }

        if (redManager != null)
        {
            if (turretRush && bestTarget.GetComponent<Turret>() != null)
            {
                redManager.AssignTurretFocusTarget(bestTarget);
            }
            redManager.AssignSquadTarget(m_Element, bestTarget);
            RedBattleLogger.Log($"Squad target set to {bestTarget.name}");
        }

        if (target != null)
        {
            target.Value = bestTarget;
        }

        return TaskStatus.Success;
    }

    Transform FindNearestEnemyAny(Vector3 origin, float maxRadius, bool allowTurretTargets)
    {
        float bestDist = float.MaxValue;
        Transform best = null;

        // Parcours drones et tourelles adverses sans pondération, pour garantir un lock.
        foreach (var enemy in m_Element.ArmyManager.GetEnemyElements<Drone>())
        {
            TryPick(enemy, origin, maxRadius, ref best, ref bestDist);
        }
        foreach (var enemy in m_Element.ArmyManager.GetEnemyElements<FlyingDrone>())
        {
            TryPick(enemy, origin, maxRadius, ref best, ref bestDist);
        }
        if (allowTurretTargets)
        {
            foreach (var enemy in m_Element.ArmyManager.GetEnemyElements<Turret>())
            {
                TryPick(enemy, origin, maxRadius, ref best, ref bestDist);
            }
        }
        return best;
    }

    Transform FindNearestTurret(Vector3 origin, float maxRadius)
    {
        float bestDist = float.MaxValue;
        Transform best = null;

        foreach (var enemy in m_Element.ArmyManager.GetEnemyElements<Turret>())
        {
            TryPick(enemy, origin, maxRadius, ref best, ref bestDist);
        }
        return best;
    }

    void TryPick(ArmyElement enemy, Vector3 origin, float maxRadius, ref Transform best, ref float bestDist)
    {
        if (enemy == null) return;
        if (!enemy.gameObject.activeInHierarchy) return;
        var health = enemy.GetComponentInChildren<Health>();
        if (health != null && health.Value <= 0f) return;
        var enemyElem = enemy.GetComponent<IArmyElement>();
        if (enemyElem != null && m_Element != null && enemyElem.ArmyManager == m_Element.ArmyManager)
        {
            return;
        }
        float dist = Vector3.Distance(origin, enemy.transform.position);
        if (dist < bestDist && dist <= maxRadius)
        {
            bestDist = dist;
            best = enemy.transform;
        }
    }

    void Evaluate(IEnumerable<ArmyElement> enemies, float typeBias, Vector3 origin, float radius, ArmyManagerRed.SquadRole role, bool isTurretList, ref Transform bestTarget, ref float bestScore)
    {
        if (enemies == null) return;
        float radiusSqr = radius * radius;
        float preferredDistance = ResolvePreferredDistance(role, isTurretList);
        foreach (var enemy in enemies)
        {
            if (enemy == null) continue;
            var enemyHealth = enemy.GetComponentInChildren<Health>();
            if (enemyHealth != null && enemyHealth.Value <= 0f)
            {
                continue;
            }
            // skip friendlies defensively
            var enemyElem = enemy.GetComponent<IArmyElement>();
            if (enemyElem != null && m_Element != null && enemyElem.ArmyManager == m_Element.ArmyManager)
            {
                continue;
            }
            var enemyTransform = enemy.transform;
            float sqrDistance = (enemyTransform.position - origin).sqrMagnitude;
            if (sqrDistance > radiusSqr)
            {
                continue;
            }

            float score = typeBias;
            float distance = Mathf.Sqrt(sqrDistance);
            if (role == ArmyManagerRed.SquadRole.AntiTurret)
            {
                score *= isTurretList ? 1.5f : 0.25f;
            }
            if (!isTurretList && role == ArmyManagerRed.SquadRole.AntiDroneFar && distance < 18f)
            {
                score *= 0.4f;
            }
            score += Mathf.Max(0.01f, 1f / (distanceWeight + distance));

            var health = enemyHealth;
            if (health != null && health.MaxValue > 0f)
            {
                float ratio = Mathf.Clamp01(health.Value / health.MaxValue);
                score += (1f - ratio) * woundedPriorityBonus;
            }

            if (preferredDistance > 0f)
            {
                float delta = preferredDistance - distance;
                if (delta >= 0f)
                {
                    score += delta * proximityBonus;
                }
                else
                {
                    score += delta * beyondRangePenalty;
                }
            }
            score += ComputeProtectionScore(enemyTransform.position);

            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = enemyTransform;
            }
        }
    }

    float ResolveSearchRadius(ArmyManagerRed.SquadRole role, bool isTurretList, float baseRadius)
    {
        switch (role)
        {
            case ArmyManagerRed.SquadRole.AntiDroneClose:
                return Mathf.Max(5f, Mathf.Min(baseRadius, isTurretList ? 80f : 90f));
            case ArmyManagerRed.SquadRole.AntiDroneFar:
                return Mathf.Max(5f, Mathf.Min(baseRadius, isTurretList ? 100f : 120f));
            case ArmyManagerRed.SquadRole.AntiTurret:
                if (isTurretList)
                {
                    return Mathf.Max(baseRadius, 150f);
                }
                return Mathf.Max(5f, Mathf.Min(baseRadius, 60f));
            default:
                return baseRadius;
        }
    }

    float ResolvePreferredDistance(ArmyManagerRed.SquadRole role, bool isTurretList)
    {
        switch (role)
        {
            case ArmyManagerRed.SquadRole.AntiDroneClose:
                return isTurretList ? 45f : 35f;
            case ArmyManagerRed.SquadRole.AntiDroneFar:
                return isTurretList ? 70f : 60f;
            case ArmyManagerRed.SquadRole.AntiTurret:
                return isTurretList ? 110f : 45f;
            default:
                return 0f;
        }
    }

    float ComputeProtectionScore(Vector3 enemyPos)
    {
        float score = 0f;
        float turretRadius = Mathf.Max(1f, protectTurretRadius != null && protectTurretRadius.Value > 0f ? protectTurretRadius.Value : 40f);
        float droneRadius = Mathf.Max(1f, protectDroneRadius != null && protectDroneRadius.Value > 0f ? protectDroneRadius.Value : 32f);

        foreach (var turret in m_Element.ArmyManager.GetFriendlyElements<Turret>())
        {
            if (turret == null) continue;
            var dist = Vector3.Distance(enemyPos, turret.transform.position);
            if (dist < turretRadius)
            {
                score += protectTurretWeight * (turretRadius - dist) / turretRadius;
            }

            if (healingTurretBonus > 0f && healingTurretRadius > 0f && turret.GetComponent<RedHealingTurret>() != null)
            {
                float healRadius = Mathf.Max(1f, healingTurretRadius);
                score += healingTurretBonus * Mathf.Clamp01((healRadius - dist) / healRadius);
            }
        }

        foreach (var drone in m_Element.ArmyManager.GetFriendlyElements<Drone>())
        {
            if (drone == null) continue;
            var dist = Vector3.Distance(enemyPos, drone.transform.position);
            if (dist < droneRadius)
            {
                score += protectDroneWeight * (droneRadius - dist) / droneRadius;
            }
        }

        return score;
    }

    bool IsValidTurretTarget(Transform candidate)
    {
        if (candidate == null) return false;
        if (candidate.GetComponent<Turret>() == null) return false;
        var health = candidate.GetComponentInChildren<Health>();
        return health == null || health.Value > 0f;
    }

    bool HasFriendlyTurrets(ArmyManagerRed redManager)
    {
        foreach (var turret in redManager.GetFriendlyElements<Turret>())
        {
            if (turret != null)
            {
                return true;
            }
        }
        return false;
    }
}
