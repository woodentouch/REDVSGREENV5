using UnityEngine;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Shoots using the predictive point computed by TurretSeekTargetRed.")]
public class TurretShootRed : Action
{
    public SharedTransform target;
    public SharedVector3 predictedImpactPoint;
    Turret turret;

    public override void OnAwake()
    {
        turret = GetComponent<Turret>();
    }

    public override TaskStatus OnUpdate()
    {
        if (turret == null)
        {
            return TaskStatus.Failure;
        }

        Vector3 shotPos = target != null && target.Value != null
            ? target.Value.position
            : turret.transform.position + turret.transform.forward;

        if (predictedImpactPoint != null)
        {
            Vector3 predicted = predictedImpactPoint.Value;
            if (predicted != Vector3.zero)
            {
                shotPos = predicted;
            }
        }

        turret.Shoot(shotPos);
        var turretName = gameObject != null ? gameObject.name : "Turret";
        var targetName = target != null && target.Value != null ? target.Value.name : "predicted point";
        RedBattleLogger.Log($"Turret {turretName} fired at {targetName}");
        return TaskStatus.Success;
    }
}
