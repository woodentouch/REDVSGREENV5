using UnityEngine;
using UnityEngine.AI;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Predictive aim for red turrets.")]
public class TurretSeekTargetRed : Action
{
    public SharedTransform target;
    public SharedBool instantAim;
    public SharedVector3 predictedImpactPoint;
    public bool usePredictiveAim = true;
    public float additionalPredictionTime = 0.2f;
    public float maxPredictionTime = 3f;

    Turret turret;
    bool hasRotated;

    public override void OnAwake()
    {
        turret = GetComponent<Turret>();
    }

    public override void OnStart()
    {
        hasRotated = false;
        if (target.Value == null || turret == null) return;

        Vector3 aimPoint = ComputeAimPoint(target.Value);
        if (predictedImpactPoint != null)
        {
            predictedImpactPoint.Value = aimPoint;
        }

        turret.RotateTowards(aimPoint, () => hasRotated = true);
        var turretName = gameObject != null ? gameObject.name : "Turret";
        var targetName = target.Value ? target.Value.name : "unknown";
        RedBattleLogger.Log($"Turret {turretName} aiming at {targetName} (predictive)");

        if (instantAim != null && instantAim.Value)
        {
            ForceInstantAlignment(aimPoint);
            hasRotated = true;
        }
    }

    public override TaskStatus OnUpdate()
    {
        if (!target.Value) return TaskStatus.Failure;
        return hasRotated ? TaskStatus.Success : TaskStatus.Running;
    }

    Vector3 ComputeAimPoint(Transform targetTransform)
    {
        Vector3 aimPoint = targetTransform.position;
        if (!usePredictiveAim || turret == null)
        {
            return aimPoint;
        }

        Vector3 velocity = EstimateTargetVelocity(targetTransform);
        float travelTime = Mathf.Max(0f, turret.RocketTravelDuration + additionalPredictionTime);
        if (maxPredictionTime > 0f)
        {
            travelTime = Mathf.Min(travelTime, maxPredictionTime);
        }

        aimPoint += velocity * travelTime;
        return aimPoint;
    }

    Vector3 EstimateTargetVelocity(Transform targetTransform)
    {
        if (targetTransform == null) return Vector3.zero;

        var nav = targetTransform.GetComponent<NavMeshAgent>();
        if (nav != null && nav.enabled)
        {
            return nav.velocity;
        }

        var rb = targetTransform.GetComponent<Rigidbody>();
        if (rb != null)
        {
            return rb.linearVelocity;
        }

        var childRb = targetTransform.GetComponentInChildren<Rigidbody>();
        if (childRb != null)
        {
            return childRb.linearVelocity;
        }

        return Vector3.zero;
    }

    void ForceInstantAlignment(Vector3 aimPoint)
    {
        Transform head = turret.m_TurretHead ? turret.m_TurretHead : turret.transform;
        Vector3 aimDirection = aimPoint - head.position;
        if (aimDirection.sqrMagnitude < 0.0001f) return;
        head.rotation = Quaternion.LookRotation(aimDirection.normalized);
    }
}
