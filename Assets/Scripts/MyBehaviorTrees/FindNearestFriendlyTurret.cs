using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Caches the closest friendly turret so the drone can rally to it.")]
public class FindNearestFriendlyTurret : Action
{
    public SharedTransform friendlyTurret;

    IArmyElement m_ArmyElement;

    public override void OnAwake()
    {
        m_ArmyElement = (IArmyElement)GetComponent(typeof(IArmyElement));
    }

    public override TaskStatus OnUpdate()
    {
        if (m_ArmyElement == null || m_ArmyElement.ArmyManager == null)
        {
            return TaskStatus.Running;
        }

        Turret nearestTurret = null;
        float bestDistance = float.PositiveInfinity;
        var currentPos = transform.position;

        foreach (var turret in m_ArmyElement.ArmyManager.GetFriendlyElements<Turret>())
        {
            if (turret == null)
            {
                continue;
            }

            var sqrDistance = (turret.transform.position - currentPos).sqrMagnitude;
            if (sqrDistance < bestDistance)
            {
                bestDistance = sqrDistance;
                nearestTurret = turret;
            }
        }

        if (nearestTurret == null)
        {
            if (friendlyTurret != null)
            {
                friendlyTurret.Value = null;
            }
            return TaskStatus.Failure;
        }

        if (friendlyTurret != null)
        {
            friendlyTurret.Value = nearestTurret.transform;
        }

        return TaskStatus.Success;
    }
}
