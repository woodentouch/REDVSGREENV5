using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;
using UnityEngine.AI;

[TaskCategory("RedArmy/Targeting")]
[TaskDescription("Instantly rotates the owner towards the current target, allowing shooting while moving.")]
public class SnapAimAtTarget : Action
{
    public SharedTransform target;
    public bool ignoreVertical = true;
    public float leadOffset = 0f;
    public float projectileSpeed = 30f;
    public float maxLeadTime = 2f;

    NavMeshAgent m_NavMeshAgent;
    bool m_PreviousUpdateRotation;

    public override void OnAwake()
    {
        m_NavMeshAgent = GetComponent<NavMeshAgent>();
    }

    public override void OnStart()
    {
        if (m_NavMeshAgent != null)
        {
            m_PreviousUpdateRotation = m_NavMeshAgent.updateRotation;
            m_NavMeshAgent.updateRotation = false;
        }
    }

    public override TaskStatus OnUpdate()
    {
        if (target == null || target.Value == null)
        {
            return TaskStatus.Failure;
        }

        Vector3 aimPoint = ComputeAimPoint();
        var direction = aimPoint - transform.position;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return TaskStatus.Failure;
        }

        transform.rotation = Quaternion.LookRotation(direction.normalized);
        return TaskStatus.Success;
    }

    public override void OnEnd()
    {
        if (m_NavMeshAgent != null)
        {
            m_NavMeshAgent.updateRotation = m_PreviousUpdateRotation;
        }
    }

    Vector3 ComputeAimPoint()
    {
        Vector3 shooterPos = transform.position;
        Vector3 targetPos = target.Value.position;
        Vector3 targetVelocity = EstimateTargetVelocity(target.Value);

        float speed = Mathf.Max(1f, projectileSpeed);
        Vector3 relativePos = targetPos - shooterPos;
        Vector3 relativeVel = targetVelocity;
        float leadTime = CalculateLeadTime(relativePos, relativeVel, speed);
        if (leadTime > 0f)
        {
            leadTime = Mathf.Min(leadTime, maxLeadTime);
            targetPos += targetVelocity * leadTime;
        }

        if (ignoreVertical)
        {
            targetPos.y = shooterPos.y + leadOffset;
        }

        return targetPos;
    }

    float CalculateLeadTime(Vector3 relativePos, Vector3 relativeVel, float projectileSpeedValue)
    {
        float a = Vector3.Dot(relativeVel, relativeVel) - projectileSpeedValue * projectileSpeedValue;
        float b = 2f * Vector3.Dot(relativeVel, relativePos);
        float c = Vector3.Dot(relativePos, relativePos);

        if (Mathf.Abs(a) < 0.0001f)
        {
            if (Mathf.Abs(projectileSpeedValue) < 0.0001f) return 0f;
            return c / (projectileSpeedValue * projectileSpeedValue);
        }

        float discriminant = b * b - 4f * a * c;
        if (discriminant < 0f)
        {
            return 0f;
        }

        float sqrt = Mathf.Sqrt(discriminant);
        float t1 = (-b + sqrt) / (2f * a);
        float t2 = (-b - sqrt) / (2f * a);

        float leadTime = Mathf.Min(t1, t2);
        if (leadTime < 0f)
        {
            leadTime = Mathf.Max(t1, t2);
        }

        return Mathf.Max(0f, leadTime);
    }

    Vector3 EstimateTargetVelocity(Transform targetTransform)
    {
        if (targetTransform == null) return Vector3.zero;

        var nav = targetTransform.GetComponent<NavMeshAgent>();
        if (nav != null && nav.enabled)
        {
            return nav.velocity;
        }

        var rigidbody = targetTransform.GetComponent<Rigidbody>();
        if (rigidbody != null)
        {
            return rigidbody.linearVelocity;
        }

        var rigidbodyChild = targetTransform.GetComponentInChildren<Rigidbody>();
        if (rigidbodyChild != null)
        {
            return rigidbodyChild.linearVelocity;
        }

        return Vector3.zero;
    }
}
