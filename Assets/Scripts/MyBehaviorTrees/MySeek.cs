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
        IArmyElement m_Element;
        const float k_RedTurretEngageDistance = 55f;
		public override void OnAwake()
		{
			base.OnAwake();
            index = nObjects++;
            m_Element = (IArmyElement)GetComponent(typeof(IArmyElement));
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
            // Pas encore de cible : on laisse la séquence avancer.
            if (target.Value == null) return TaskStatus.Success;

            // Recalcule en continu la destination pour suivre les cibles mobiles.
            SetDestination(target.Value.position);

            if (HasArrived()) return TaskStatus.Success;

            if (IsRedTurretInEngageRange())
            {
                return TaskStatus.Success;
            }

            //if((Time.frameCount % nObjects) ==index)
            //    SetDestination(target.Value.position);

            return TaskStatus.Running;
        }
        
        public override void OnReset()
        {
            base.OnReset();
            target = null;
        }

        bool IsRedTurretInEngageRange()
        {
            if (m_Element == null || !(m_Element.ArmyManager is ArmyManagerRed))
            {
                return false;
            }

            if (target.Value == null || target.Value.GetComponent<Turret>() == null)
            {
                return false;
            }

            float sqrDistance = (target.Value.position - transform.position).sqrMagnitude;
            return sqrDistance <= k_RedTurretEngageDistance * k_RedTurretEngageDistance;
        }
    }
}
