using UnityEngine;

namespace BehaviorDesigner.Runtime.Tasks.Movement
{
    [TaskDescription("Seek the target specified using the Unity NavMesh.")]
    [TaskCategory("Movement")]
    [HelpURL("https://www.opsive.com/support/documentation/behavior-designer-movement-pack/")]
    [TaskIcon("Assets/Behavior Designer Movement/Editor/Icons/{SkinColor}SeekIcon.png")]
    public class MySeek : NavMeshMovement
    {
        [Tooltip("The GameObject that the agent is seeking")]
        public SharedTransform target;

        int index;
        static int nObjects = 0;
        static float s_LastLogTime;
		public override void OnAwake()
		{
			base.OnAwake();
            index = nObjects++;
		}

		public override void OnStart()
        {
            base.OnStart();
            m_NavMeshAgent.stoppingDistance = m_ArriveDistance.Value; // DAVID B. le 15/09/2025
            if (target.Value) SetDestination(target.Value.position);

        }

        // Seek the destination. Return success once the agent has reached the destination.
        // Return running if the agent hasn't reached the destination yet
        public override TaskStatus OnUpdate()
        {
            if (target.Value == null) return TaskStatus.Failure;

            // Recalcule en continu la destination pour suivre les cibles mobiles.
            SetDestination(target.Value.position);

            if (Timer.Value >= 30f && Time.time - s_LastLogTime > 0.5f)
            {
                float dist = Vector3.Distance(transform.position, target.Value.position);
                RedBattleLogger.Log($"[After30s] MySeek toward {target.Value.name} dist={dist:0.0}");
                s_LastLogTime = Time.time;
            }

            if (HasArrived()) return TaskStatus.Success;

            //if((Time.frameCount % nObjects) ==index)
            //    SetDestination(target.Value.position);

            return TaskStatus.Running;
        }
        
        public override void OnReset()
        {
            base.OnReset();
            target = null;
        }
    }
}
