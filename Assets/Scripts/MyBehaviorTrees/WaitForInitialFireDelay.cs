using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEngine;

[TaskCategory("RedArmy/Phase")]
[TaskDescription("Blocks until the global timer exceeds the given delay so the first shot happens later.")]
public class WaitForInitialFireDelay : Conditional
{
    public SharedFloat delaySeconds = 2f;

    public override TaskStatus OnUpdate()
    {
        float requiredDelay = (delaySeconds != null && delaySeconds.Value > 0f) ? delaySeconds.Value : 0f;
        float currentTime = Timer.Instance ? Timer.Value : Time.timeSinceLevelLoad;
        if (currentTime >= requiredDelay)
        {
            return TaskStatus.Success;
        }

        return TaskStatus.Running;
    }
}
