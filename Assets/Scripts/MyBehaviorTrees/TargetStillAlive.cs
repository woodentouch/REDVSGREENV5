using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Targeting")]
[TaskDescription("Succeeds only if the cached target is still alive and within the allowed distance.")]
public class TargetStillAlive : Conditional
{
    public SharedTransform target;
    public SharedFloat maxDistance;
    public bool clearOnFailure = true;
    [UnityEngine.Tooltip("Minimum time to keep the current target locked before allowing a clear (unless dead).")]
    public float minLockDuration = 1.2f;
    [UnityEngine.Tooltip("Ignore distance checks while the lock window is active.")]
    public bool ignoreDistanceDuringLock = true;
    [UnityEngine.Tooltip("Non-anti-turret squads drop turret targets while enemy drones are above this count.")]
    public int allowTurretWhenEnemyDronesBelow = 4;
    float m_LockStartTime = -999f;

    public override void OnStart()
    {
        m_LockStartTime = Time.time;
    }

    public override TaskStatus OnUpdate()
    {
        if (target == null || target.Value == null)
        {
            return TaskStatus.Failure;
        }

        if (!target.Value.gameObject.activeInHierarchy)
        {
            ClearTarget("inactive");
            return TaskStatus.Failure;
        }

        if (ShouldDropTurretTarget())
        {
            ClearTarget("turret deprioritized");
            return TaskStatus.Failure;
        }

        if (ShouldDropNonTurretDuringRush())
        {
            ClearTarget("turret rush override");
            return TaskStatus.Failure;
        }

        var health = target.Value.GetComponentInChildren<Health>();
        if (health != null && health.Value <= 0f)
        {
            ClearTarget("dead");
            return TaskStatus.Failure;
        }

        float lockElapsed = Time.time - m_LockStartTime;
        if (maxDistance != null && maxDistance.Value > 0f)
        {
            var sqrLimit = maxDistance.Value * maxDistance.Value;
            var sqrDistance = (target.Value.position - transform.position).sqrMagnitude;
            if (sqrDistance > sqrLimit && (!ignoreDistanceDuringLock || lockElapsed >= minLockDuration))
            {
                if (Timer.Value >= 30f)
                {
                    RedBattleLogger.Log($"[After30s] TargetStillAlive clearing (out of range) {target.Value.name} at dist={Mathf.Sqrt(sqrDistance):0.0} > {maxDistance.Value}");
                }
                ClearTarget("out of range");
                return TaskStatus.Failure;
            }
        }

        return TaskStatus.Success;
    }

    bool ShouldDropTurretTarget()
    {
        if (target == null || target.Value == null) return false;
        if (target.Value.GetComponent<Turret>() == null) return false;

        var elem = (IArmyElement)GetComponent(typeof(IArmyElement));
        if (elem == null || !(elem.ArmyManager is ArmyManagerRed redManager)) return false;

        if (redManager.TurretRushActive)
        {
            return false;
        }

        if (redManager.CountAliveEnemies<Turret>() == 0)
        {
            return true;
        }

        int threshold = Mathf.Max(0, redManager.TurretSwitchEnemyDroneThreshold);
        int enemyDrones = redManager.CountEnemies<Drone>();
        return enemyDrones > threshold;
    }

    bool ShouldDropNonTurretDuringRush()
    {
        if (target == null || target.Value == null) return false;
        if (target.Value.GetComponent<Turret>() != null) return false;

        var elem = (IArmyElement)GetComponent(typeof(IArmyElement));
        if (elem == null || !(elem.ArmyManager is ArmyManagerRed redManager)) return false;

        if (!redManager.TurretRushActive) return false;
        return redManager.CountAliveEnemies<Turret>() > 0;
    }

    void ClearTarget(string reason)
    {
        if (clearOnFailure && target != null && target.Value != null)
        {
            var clearedName = target.Value.name;
            target.Value = null;
            RedBattleLogger.Log($"Target cleared ({reason}): {clearedName}");
        }
    }
}
