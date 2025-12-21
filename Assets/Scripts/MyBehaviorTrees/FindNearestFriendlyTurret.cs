using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Defense")]
[TaskDescription("Caches the closest friendly turret so the drone can rally to it.")]
public class FindNearestFriendlyTurret : Action
{
    public SharedTransform friendlyTurret;
    [SerializeField] float m_HealingTurretBonus = 12f;
    [SerializeField] float m_LowHealthPenalty = 6f;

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

        Turret bestTurret = null;
        float bestScore = float.NegativeInfinity;
        var currentPos = transform.position;

        foreach (var turret in m_ArmyElement.ArmyManager.GetFriendlyElements<Turret>())
        {
            if (turret == null)
            {
                continue;
            }

            var sqrDistance = (turret.transform.position - currentPos).sqrMagnitude;
            float score = ComputeScore(turret, sqrDistance);
            if (score > bestScore)
            {
                bestScore = score;
                bestTurret = turret;
            }
        }

        if (bestTurret == null)
        {
            if (friendlyTurret != null)
            {
                friendlyTurret.Value = null;
            }
            // Pas de tourelle : on laisse le BT poursuivre avec un fallback (avance directe).
            return TaskStatus.Success;
        }

        if (friendlyTurret != null)
        {
            friendlyTurret.Value = bestTurret.transform;
        }

        return TaskStatus.Success;
    }

    float ComputeScore(Turret turret, float sqrDistance)
    {
        float distance = Mathf.Sqrt(Mathf.Max(0f, sqrDistance));
        float score = -distance; // closer by default

        var health = turret.GetComponentInChildren<Health>();
        if (health != null && health.MaxValue > 0f)
        {
            float ratio = health.Value / health.MaxValue;
            if (ratio < 0.6f)
            {
                score -= m_LowHealthPenalty * (0.6f - ratio);
            }
        }

        if (turret.GetComponent<RedHealingTurret>() != null)
        {
            score += m_HealingTurretBonus;
        }

        return score;
    }
}
