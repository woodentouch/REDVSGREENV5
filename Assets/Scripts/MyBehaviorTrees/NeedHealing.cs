using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Support")]
[TaskDescription("Returns success if the unit's health ratio falls below the threshold.")]
public class NeedHealing : Conditional
{
    public SharedFloat healthThreshold = 0.85f;
    Health m_Health;

    public override void OnAwake()
    {
        m_Health = gameObject != null ? gameObject.GetComponentInChildren<Health>() : null;
    }

    public override TaskStatus OnUpdate()
    {
        var elem = (IArmyElement)GetComponent(typeof(IArmyElement));
        var red = elem != null ? elem.ArmyManager as ArmyManagerRed : null;
        if (red != null && !red.EnableHealing) return TaskStatus.Failure;
        if (red != null && red.CountAliveEnemies<Turret>() == 0 && red.CountEnemies<Drone>() > 0)
        {
            return TaskStatus.Failure;
        }

        if (m_Health == null || m_Health.MaxValue <= 0f) return TaskStatus.Failure;

        float ratio = m_Health.Value / m_Health.MaxValue;
        float threshold = healthThreshold != null ? healthThreshold.Value : 0.7f;
        return ratio <= threshold ? TaskStatus.Success : TaskStatus.Failure;
    }
}
