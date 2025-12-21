using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using BehaviorDesigner.Runtime.Tasks.Movement;
using UnityEngine;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Moves the drone to a defensive slot around the selected turret.")]
public class MoveToTurretPosition : NavMeshMovement
{
    public SharedTransform turret;
    public SharedFloat formationRadius = 4f;
    public SharedBool adaptRadiusToSquad = true;
    public SharedFloat replanDistance = 0.75f;
    public SharedVector3 defensiveAnchor;
    public SharedFloat orbitSpeed = 0f;
    public SharedBool orbitClockwise;
    public SharedTransform advanceTarget;
    public SharedBool advanceWhenNoEnemyDrones;
    public SharedFloat attackOffset = 8f;

    IArmyElement m_ArmyElement;
    Vector3 m_CurrentDestination;

    public override void OnAwake()
    {
        base.OnAwake();
        m_ArmyElement = (IArmyElement)GetComponent(typeof(IArmyElement));
    }

    public override void OnStart()
    {
        base.OnStart();
        UpdateDestination(true);
    }

    public override TaskStatus OnUpdate()
    {
        bool hasTurret = turret != null && turret.Value != null;
        if (!hasTurret && !ShouldAdvance())
        {
            return TaskStatus.Failure;
        }

        UpdateDestination(false);

        if (defensiveAnchor != null)
        {
            defensiveAnchor.Value = m_CurrentDestination;
        }

        if (HasArrived())
        {
            return TaskStatus.Success;
        }

        if (!m_NavMeshAgent.pathPending)
        {
            var flatDelta = transform.position - m_CurrentDestination;
            flatDelta.y = 0f;
            var minDistance = Mathf.Max(0.1f, replanDistance.Value);
            if (flatDelta.sqrMagnitude > minDistance * minDistance)
            {
                SetDestination(m_CurrentDestination);
            }
        }

        return TaskStatus.Running;
    }

    bool UpdateDestination(bool forceSet)
    {
        var desiredAnchor = CalculateAnchor();
        var hasChanged = forceSet || (Vector3.SqrMagnitude(desiredAnchor - m_CurrentDestination) > 0.25f);
        if (!hasChanged)
        {
            return false;
        }

        if (SamplePosition(ref desiredAnchor))
        {
            m_CurrentDestination = desiredAnchor;
        }
        else
        {
            m_CurrentDestination = desiredAnchor;
        }

        SetDestination(m_CurrentDestination);
        return true;
    }

    Vector3 CalculateAnchor()
    {
        Vector3 anchor;
        if (ShouldAdvance() && advanceTarget != null && advanceTarget.Value != null)
        {
            anchor = advanceTarget.Value.position;
            anchor.y = transform.position.y;
            var dir = (anchor - transform.position).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            float offset = attackOffset != null && attackOffset.Value > 0f ? attackOffset.Value : 6f;
            anchor -= dir * offset;
        }
        else if (turret != null && turret.Value != null)
        {
            anchor = turret.Value.position;
            anchor.y = transform.position.y;
        }
        else
        {
            // Aucun ancrage : rester sur place (évite un NaN) en attendant une cible d'avance.
            anchor = transform.position;
        }

        return anchor + GetFormationOffset();
    }

    Vector3 GetFormationOffset()
    {
        var radius = Mathf.Max(0.5f, formationRadius.Value);
        if (adaptRadiusToSquad != null && adaptRadiusToSquad.Value && m_ArmyElement != null && m_ArmyElement.ArmyManager is ArmyManagerRed redManager)
        {
            radius = redManager.GetFormationRadius(m_ArmyElement);
        }
        var angle = GetFormationAngle();
        return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    float GetFormationAngle()
    {
        var seed = gameObject.GetInstanceID();
        if (m_ArmyElement != null && m_ArmyElement.ArmyManager != null)
        {
            var index = m_ArmyElement.ArmyManager.GetElementIndex(m_ArmyElement);
            if (index >= 0)
            {
                seed = index;
            }
        }

        var angle = Mathf.Repeat(seed * 41.7f, 360f) * Mathf.Deg2Rad;
        if (orbitSpeed != null && Mathf.Abs(orbitSpeed.Value) > 0.01f)
        {
            float direction = (orbitClockwise != null && orbitClockwise.Value) ? -1f : 1f;
            if (m_ArmyElement != null && m_ArmyElement.ArmyManager != null)
            {
                int index = m_ArmyElement.ArmyManager.GetElementIndex(m_ArmyElement);
                if (index >= 0)
                {
                    direction *= (index % 2 == 0) ? 1f : -1f;
                }
            }
            angle += Time.time * orbitSpeed.Value * direction;
        }
        return angle;
    }

    bool ShouldAdvance()
    {
        if (m_ArmyElement?.ArmyManager is ArmyManagerRed redManager && redManager.PushForward)
        {
            return true;
        }
        if (advanceWhenNoEnemyDrones == null || !advanceWhenNoEnemyDrones.Value) return false;
        if (!(m_ArmyElement?.ArmyManager is ArmyManagerRed fallbackManager)) return false;
        return fallbackManager.CountEnemies<Drone>() == 0;
    }
}
