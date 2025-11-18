using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using BehaviorDesigner.Runtime.Tasks.Movement;
using UnityEngine;

[TaskCategory("RedArmy/Support")]
[TaskDescription("Moves inside the nearest healing aura (usually the assigned friendly turret).")]
public class MoveIntoHealAura : NavMeshMovement
{
    public SharedTransform healingTurret;
    public SharedFloat stopRadius = 1.5f;

    Transform TargetTurret => healingTurret != null && healingTurret.Value != null ? healingTurret.Value : null;
    Vector3 m_LastDestination;

    public override void OnStart()
    {
        base.OnStart();
        UpdateDestination(true);
    }

    public override TaskStatus OnUpdate()
    {
        if (TargetTurret == null)
        {
            return TaskStatus.Failure;
        }

        UpdateDestination(false);

        var flatDelta = transform.position - m_LastDestination;
        flatDelta.y = 0f;
        float radius = Mathf.Max(0.1f, stopRadius != null ? stopRadius.Value : 1.5f);
        if (flatDelta.sqrMagnitude <= radius * radius)
        {
            return TaskStatus.Success;
        }

        return TaskStatus.Running;
    }

    bool UpdateDestination(bool force)
    {
        if (TargetTurret == null)
        {
            return false;
        }

        Vector3 destination = TargetTurret.position;
        destination.y = transform.position.y;
        bool changed = force || (Vector3.SqrMagnitude(destination - m_LastDestination) > 0.1f);
        if (!changed)
        {
            return false;
        }

        m_LastDestination = destination;
        SetDestination(destination);
        return true;
    }
}

