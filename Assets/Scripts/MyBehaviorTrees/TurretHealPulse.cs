using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Support")]
[TaskDescription("Triggers the healing pulse on the red turret.")]
public class TurretHealPulse : Action
{
    public SharedTransform healTarget;
    public SharedFloat cooldown = new SharedFloat { Value = 0.4f };

    RedHealingTurret m_HealingTurret;
    float m_NextPulseTime;

    public override void OnAwake()
    {
        m_HealingTurret = GetComponent<RedHealingTurret>();
        if (!m_HealingTurret)
        {
            m_HealingTurret = gameObject.AddComponent<RedHealingTurret>();
        }
    }

    public override TaskStatus OnUpdate()
    {
        if (m_HealingTurret == null)
        {
            return TaskStatus.Failure;
        }

        if (Time.time < m_NextPulseTime)
        {
            return TaskStatus.Running;
        }

        bool healed = m_HealingTurret.PulseHeal(healTarget != null ? healTarget.Value : null);
        if (healed)
        {
            float wait = cooldown != null ? cooldown.Value : 0.4f;
            m_NextPulseTime = Time.time + Mathf.Max(0f, wait);
            return TaskStatus.Success;
        }

        return TaskStatus.Failure;
    }
}
