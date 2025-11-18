using UnityEngine;
using UnityEngine.AI;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("RedArmy/Weapons")]
[TaskDescription("Predictive missile shot used by red drones only.")]
public class DroneShootRed : Action
{
    public SharedTransform target;
    public bool usePredictiveAim = true;
    public float projectileSpeed = 25f;
    public float maxLeadTime = 1.5f;
    public bool lockAimToGround = true;
    public float aimHeightOffset = 0f;
    public bool singleBarrel = true;
    [UnityEngine.Tooltip("Hard safety so a drone can't fire multiple missiles within the same frame.")]
    public float minFireInterval = 0.15f;

    Drone m_Drone;
    float m_NextAllowedFireTime;

    public override void OnStart()
    {
        m_Drone = GetComponent<Drone>();
        m_NextAllowedFireTime = 0f;
    }

    public override TaskStatus OnUpdate()
    {
        if (m_Drone == null)
        {
            return TaskStatus.Failure;
        }

        if (minFireInterval > 0f && Time.time < m_NextAllowedFireTime)
        {
            return TaskStatus.Running;
        }

        Vector3 direction = ComputeAimDirection();
        m_Drone.ShootDirectional(direction, singleBarrel);
        m_NextAllowedFireTime = Time.time + Mathf.Max(0f, minFireInterval);
        var droneName = gameObject != null ? gameObject.name : "Drone";
        var targetName = target != null && target.Value != null ? target.Value.name : "unknown";
        RedBattleLogger.Log($"Drone {droneName} fired toward {targetName} (singleBarrel={singleBarrel})");
        return TaskStatus.Success;
    }

    Vector3 ComputeAimDirection()
    {
        Vector3 shooterPos = transform.position;
        Vector3 fallbackDir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (fallbackDir.sqrMagnitude < 0.0001f)
        {
            fallbackDir = transform.forward;
        }

        if (target == null || target.Value == null)
        {
            return fallbackDir;
        }

        Vector3 aimPoint = target.Value.position;
        if (usePredictiveAim)
        {
            Vector3 velocity = EstimateTargetVelocity(target.Value);
            float speed = Mathf.Max(1f, projectileSpeed);
            float lead = CalculateLeadTime(shooterPos, aimPoint, velocity, speed);
            lead = Mathf.Clamp(lead, 0f, maxLeadTime);
            aimPoint += velocity * lead;
        }

        if (lockAimToGround)
        {
            aimPoint.y = shooterPos.y + aimHeightOffset;
        }

        Vector3 direction = (aimPoint - shooterPos).normalized;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return fallbackDir;
        }

        return direction;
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

    float CalculateLeadTime(Vector3 shooterPos, Vector3 targetPos, Vector3 targetVel, float projectileSpeedValue)
    {
        Vector3 relativePos = targetPos - shooterPos;
        Vector3 relativeVel = targetVel;

        float a = Vector3.Dot(relativeVel, relativeVel) - projectileSpeedValue * projectileSpeedValue;
        float b = 2f * Vector3.Dot(relativeVel, relativePos);
        float c = Vector3.Dot(relativePos, relativePos);

        const float epsilon = 0.0001f;
        if (Mathf.Abs(a) < epsilon)
        {
            if (Mathf.Abs(b) < epsilon)
            {
                return 0f;
            }
            float t = -c / b;
            return Mathf.Max(0f, t);
        }

        float discriminant = b * b - 4f * a * c;
        if (discriminant < 0f)
        {
            return 0f;
        }

        float sqrt = Mathf.Sqrt(discriminant);
        float t1 = (-b + sqrt) / (2f * a);
        float t2 = (-b - sqrt) / (2f * a);

        float leadTime = float.MaxValue;
        if (t1 > 0f) leadTime = Mathf.Min(leadTime, t1);
        if (t2 > 0f) leadTime = Mathf.Min(leadTime, t2);

        if (leadTime == float.MaxValue)
        {
            return 0f;
        }

        return leadTime;
    }
}
