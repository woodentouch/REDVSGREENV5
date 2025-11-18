using System.Collections.Generic;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Support")]
[TaskDescription("Selects the most injured ally within range.")]
public class SelectAllyToHeal : Action
{
    public SharedTransform healTarget;
    public SharedFloat maxDistance = 15f;
    public SharedFloat minMissingHealth = 5f;
    public bool includeTurrets = true;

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

        float bestRatio = 1f;
        Transform best = null;
        Vector3 origin = transform.position;
        float maxDist = Mathf.Max(1f, maxDistance.Value);
        float minMissing = Mathf.Max(0f, minMissingHealth.Value);

        foreach (var ally in m_Element.ArmyManager.GetAllFriendlies())
        {
            if (ally == null || ally == m_Element) continue;
            if (!includeTurrets && ally is Turret) continue;
            var mono = ally as Component;
            if (mono == null) continue;
            var health = mono.GetComponentInChildren<Health>();
            if (health == null) continue;
            if (health.Value <= 0) continue;
            float missing = health.MaxValue - health.Value;
            if (missing < minMissing) continue;
            float distance = Vector3.Distance(origin, mono.transform.position);
            if (distance > maxDist) continue;
            float ratio = health.Value / Mathf.Max(1f, health.MaxValue);
            if (ratio < bestRatio)
            {
                bestRatio = ratio;
                best = mono.transform;
            }
        }

        if (best == null)
        {
            if (healTarget != null) healTarget.Value = null;
            return TaskStatus.Failure;
        }

        if (healTarget != null)
        {
            healTarget.Value = best;
        }
        RedBattleLogger.Log($"Healing target selected: {best.name}");
        return TaskStatus.Success;
    }
}
