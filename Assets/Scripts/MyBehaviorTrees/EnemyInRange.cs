using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Checks if the current target can be safely engaged from the defensive perimeter.")]
public class EnemyInRange : Conditional
{
    public SharedTransform target;
    public SharedFloat maxDistance = 35f;
    public bool requireLineOfSight = true;
    public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
    public SharedVector3 lastKnownTargetPosition;

    public override TaskStatus OnUpdate()
    {
        if (target == null || target.Value == null)
        {
            return TaskStatus.Failure;
        }

        var droneEye = transform.position + Vector3.up;
        var goal = target.Value.position + Vector3.up;
        var allowedDistance = Mathf.Max(0.1f, maxDistance.Value);

        if ((goal - droneEye).sqrMagnitude > allowedDistance * allowedDistance)
        {
            return TaskStatus.Failure;
        }

        if (requireLineOfSight)
        {
            var direction = (goal - droneEye).normalized;
            if (Physics.Raycast(droneEye, direction, out var hit, allowedDistance, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target.Value))
                {
                    return TaskStatus.Failure;
                }
            }
        }

        if (lastKnownTargetPosition != null)
        {
            lastKnownTargetPosition.Value = target.Value.position;
        }

        return TaskStatus.Success;
    }
}
