using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("RedArmy/Phase")]
[TaskDescription("Succeeds while the defensive phase timer has not expired.")]
public class CheckPhaseTimer : Conditional
{
    public SharedFloat phaseTimer;
    public SharedFloat phaseDuration = 30f;
    public SharedBool breakIfNoEnemyDrones;
    public SharedInt remainingEnemyDrones;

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

        var redManager = m_ArmyElement.ArmyManager as ArmyManagerRed;
        if (!redManager)
        {
            return TaskStatus.Success;
        }

        var timerValue = redManager.PhaseTimer;
        if (phaseTimer != null)
        {
            phaseTimer.Value = timerValue;
        }

        if (breakIfNoEnemyDrones != null && breakIfNoEnemyDrones.Value)
        {
            int enemyCount = redManager.CountEnemies<Drone>();
            if (remainingEnemyDrones != null)
            {
                remainingEnemyDrones.Value = enemyCount;
            }
            if (enemyCount == 0)
            {
                return TaskStatus.Failure;
            }
        }

        var duration = phaseDuration != null && phaseDuration.Value > 0f
            ? phaseDuration.Value
            : redManager.PhaseOneDuration;

        return timerValue < duration ? TaskStatus.Success : TaskStatus.Failure;
    }
}
