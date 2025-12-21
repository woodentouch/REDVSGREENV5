using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("RedArmy/Squad")]
[TaskDescription("Succeeds if the squad is the anti-turret squad (optionally inverted).")]
public class IsAntiTurretSquad : Conditional
{
    public bool invert = false;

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

        if (!(m_Element.ArmyManager is ArmyManagerRed redManager))
        {
            return TaskStatus.Running;
        }

        if (redManager.CountAliveEnemies<Turret>() == 0)
        {
            bool endGameResult = !invert;
            return endGameResult ? TaskStatus.Success : TaskStatus.Failure;
        }

        if (redManager.TurretRushActive)
        {
            bool rushResult = !invert;
            return rushResult ? TaskStatus.Success : TaskStatus.Failure;
        }

        bool isAntiTurret = redManager.GetSquadRole(m_Element) == ArmyManagerRed.SquadRole.AntiTurret;
        if (isAntiTurret)
        {
            int threshold = redManager.TurretSwitchEnemyDroneThreshold;
            if (threshold >= 0 && redManager.CountEnemies<Drone>() > threshold)
            {
                isAntiTurret = false;
            }
        }
        if (invert)
        {
            isAntiTurret = !isAntiTurret;
        }

        return isAntiTurret ? TaskStatus.Success : TaskStatus.Failure;
    }
}
