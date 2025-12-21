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
    public bool clearTargetOnFailure = true;
    [UnityEngine.Tooltip("Keeps the target valid for a short duration even if LoS is momentarily lost.")]
    public float lineOfSightGrace = 0.6f;
    [UnityEngine.Tooltip("If true, the target is cleared when LoS is broken; otherwise it is kept.")]
    public bool clearOnLineOfSightFailure = false;
    IArmyElement m_Element;
    float m_LastVisibleTime;

    public override void OnAwake()
    {
        m_Element = (IArmyElement)GetComponent(typeof(IArmyElement));
        m_LastVisibleTime = -999f;
    }

    public override TaskStatus OnUpdate()
    {
        if (target == null || target.Value == null)
        {
            return Fail("missing target");
        }

        var droneEye = transform.position + Vector3.up;
        var goal = target.Value.position + Vector3.up;
        var allowedDistance = Mathf.Max(0.1f, maxDistance.Value);

        if ((goal - droneEye).sqrMagnitude > allowedDistance * allowedDistance)
        {
            if (Timer.Value >= 30f)
            {
                RedBattleLogger.Log($"[After30s] EnemyInRange out of range for {target.Value.name} at dist={Vector3.Distance(droneEye, goal):0.0} > {allowedDistance}");
            }
            return TaskStatus.Running; // on laisse le mouvement rapprocher la cible
        }

        if (requireLineOfSight)
        {
            var direction = (goal - droneEye).normalized;
            if (Physics.Raycast(droneEye, direction, out var hit, allowedDistance, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target.Value))
                {
                    float grace = Mathf.Max(0f, lineOfSightGrace);
                    if (Time.time - m_LastVisibleTime <= grace)
                    {
                        return TaskStatus.Success;
                    }
                    return Fail("line of sight");
                }
            }
        }

        m_LastVisibleTime = Time.time;
        if (lastKnownTargetPosition != null)
        {
            lastKnownTargetPosition.Value = target.Value.position;
        }

        return TaskStatus.Success;
    }

    TaskStatus Fail(string reason)
    {
        if (clearTargetOnFailure && target != null && target.Value != null)
        {
            var clearedName = target.Value.name;
            bool isLineOfSightFailure = reason == "line of sight";
            bool shouldClear = !(isLineOfSightFailure && !clearOnLineOfSightFailure);
            if (shouldClear)
            {
                target.Value = null;
                if (Timer.Value >= 30f)
                {
                    RedBattleLogger.Log($"[After30s] Target cleared ({reason}): {clearedName}");
                }
                if (m_Element != null && m_Element.ArmyManager is ArmyManagerRed redManager)
                {
                    redManager.ClearSquadTarget(m_Element);
                }
            }
        }
        return reason == "range" ? TaskStatus.Running : TaskStatus.Failure;
    }
}
