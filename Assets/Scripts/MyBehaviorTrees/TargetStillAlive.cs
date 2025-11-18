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

        var health = target.Value.GetComponentInChildren<Health>();
        if (health != null && health.Value <= 0f)
        {
            ClearTarget("dead");
            return TaskStatus.Failure;
        }

        if (maxDistance != null && maxDistance.Value > 0f)
        {
            var sqrLimit = maxDistance.Value * maxDistance.Value;
            var sqrDistance = (target.Value.position - transform.position).sqrMagnitude;
            if (sqrDistance > sqrLimit)
            {
                ClearTarget("out of range");
                return TaskStatus.Failure;
            }
        }

        return TaskStatus.Success;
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
