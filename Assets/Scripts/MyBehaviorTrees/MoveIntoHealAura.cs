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

    public override TaskStatus OnUpdate()
    {
        var elem = (IArmyElement)GetComponent(typeof(IArmyElement));
        var red = elem != null ? elem.ArmyManager as ArmyManagerRed : null;
        if (red != null && !red.EnableHealing) return TaskStatus.Failure;

        if (healingTurret == null || healingTurret.Value == null) return TaskStatus.Failure;

        Vector3 dest = healingTurret.Value.position;
        dest.y = transform.position.y;
        SetDestination(dest);

        var flatDelta = transform.position - dest;
        flatDelta.y = 0f;
        float radius = Mathf.Max(0.1f, stopRadius != null ? stopRadius.Value : 1.5f);
        return flatDelta.sqrMagnitude <= radius * radius ? TaskStatus.Success : TaskStatus.Running;
    }
}
