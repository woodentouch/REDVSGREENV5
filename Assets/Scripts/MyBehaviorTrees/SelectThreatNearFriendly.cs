using System.Collections.Generic;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Selects the most dangerous enemy near friendly turrets or drones to provide mutual protection.")]
public class SelectThreatNearFriendly : Action
{
    public SharedTransform target;
    public SharedFloat protectTurretRadius = 45f;
    public SharedFloat protectDroneRadius = 32f;
    public SharedFloat maxEngageDistance = 80f;
    public float turretWeight = 2.5f;
    public float droneWeight = 3.5f;
    public float selfZoneWeight = 2f;

    IArmyElement m_Element;

    public override void OnAwake()
    {
        m_Element = (IArmyElement)GetComponent(typeof(IArmyElement));
    }

    public override TaskStatus OnUpdate()
    {
        if (m_Element == null || m_Element.ArmyManager == null)
        {
            return TaskStatus.Running;
        }

        var origin = transform.position;
        float maxDistance = Mathf.Max(5f, maxEngageDistance != null && maxEngageDistance.Value > 0f ? maxEngageDistance.Value : 80f);
        float bestScore = float.MinValue;
        Transform bestTarget = null;

        Evaluate(m_Element.ArmyManager.GetEnemyElements<Drone>(), droneWeight, origin, maxDistance, ref bestTarget, ref bestScore);
        Evaluate(m_Element.ArmyManager.GetEnemyElements<FlyingDrone>(), droneWeight * 0.9f, origin, maxDistance, ref bestTarget, ref bestScore);
        Evaluate(m_Element.ArmyManager.GetEnemyElements<Turret>(), turretWeight, origin, maxDistance, ref bestTarget, ref bestScore);

        if (bestTarget == null)
        {
            if (target != null)
            {
                target.Value = null;
            }
            return TaskStatus.Failure;
        }

        if (target != null)
        {
            target.Value = bestTarget;
        }

        RedBattleLogger.Log($"Turret defense selected {bestTarget.name}");
        return TaskStatus.Success;
    }

    void Evaluate(IEnumerable<ArmyElement> enemies, float typeBonus, Vector3 origin, float maxDistance, ref Transform bestTarget, ref float bestScore)
    {
        if (enemies == null) return;
        float maxSqr = maxDistance * maxDistance;
        foreach (var enemy in enemies)
        {
            if (enemy == null) continue;
            var position = enemy.transform.position;
            float sqrDistance = (position - origin).sqrMagnitude;
            if (sqrDistance > maxSqr)
            {
                continue;
            }

            float score = typeBonus;
            score += Mathf.Max(0.1f, 1f / (1f + Mathf.Sqrt(sqrDistance)));
            score += ComputeProtectionScore(position);

            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = enemy.transform;
            }
        }
    }

    float ComputeProtectionScore(Vector3 enemyPos)
    {
        float score = 0f;
        float turretRadius = Mathf.Max(1f, protectTurretRadius != null && protectTurretRadius.Value > 0f ? protectTurretRadius.Value : 45f);
        float droneRadius = Mathf.Max(1f, protectDroneRadius != null && protectDroneRadius.Value > 0f ? protectDroneRadius.Value : 32f);
        float selfRadius = Mathf.Min(turretRadius, droneRadius);

        foreach (var turret in m_Element.ArmyManager.GetFriendlyElements<Turret>())
        {
            if (turret == null) continue;
            float distance = Vector3.Distance(enemyPos, turret.transform.position);
            if (distance < turretRadius)
            {
                score += turretWeight * (turretRadius - distance) / turretRadius;
            }
        }

        foreach (var drone in m_Element.ArmyManager.GetFriendlyElements<Drone>())
        {
            if (drone == null) continue;
            float distance = Vector3.Distance(enemyPos, drone.transform.position);
            if (distance < droneRadius)
            {
                score += droneWeight * (droneRadius - distance) / droneRadius;
            }
        }

        float distToSelf = Vector3.Distance(enemyPos, transform.position);
        if (distToSelf < selfRadius)
        {
            score += selfZoneWeight * (selfRadius - distToSelf) / selfRadius;
        }

        return score;
    }
}
