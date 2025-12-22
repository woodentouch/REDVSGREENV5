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
        [Tooltip("Enable hit-and-run behavior once enemy turrets are gone.")]
        public bool enableEndgameKite = true;
        [Tooltip("Minimum distance to keep from enemy drones during endgame.")]
        public float droneKiteMinDistance = 14f;
        [Tooltip("Maximum distance before re-approaching enemy drones during endgame.")]
        public float droneKiteMaxDistance = 28f;
        [Tooltip("Distance to retreat when too close to an enemy drone.")]
        public float droneKiteRetreatDistance = 16f;
        [Tooltip("Side offset to create an arc while kiting.")]
        public float droneKiteStrafeDistance = 10f;
        [Tooltip("Minimum time between destination updates when kiting.")]
        public float droneKiteRepathInterval = 0.2f;
        [Tooltip("Minimum distance change before updating the kite destination.")]
        public float droneKiteDestinationThreshold = 0.6f;
        float m_NextKiteRepathTime;
        Vector3 m_LastKiteDestination;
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
            m_NextKiteRepathTime = 0f;
            m_LastKiteDestination = transform.position;

        }

        // Seek the destination. Return success once the agent has reached the destination.
        // Return running if the agent hasn't reached the destination yet
        public override TaskStatus OnUpdate()
        {
            // Pas encore de cible : on laisse la séquence avancer.
            if (target.Value == null) return TaskStatus.Success;

            if (ShouldKiteTarget())
            {
                return KiteTarget();
            }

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

        bool ShouldKiteTarget()
        {
            if (!enableEndgameKite || target.Value == null) return false;
            if (m_Element == null || !(m_Element.ArmyManager is ArmyManagerRed redManager)) return false;
            if (redManager.CountAliveEnemies<Turret>() > 0) return false;
            if (redManager.CountEnemies<Drone>() == 0) return false;
            return target.Value.GetComponent<Drone>() != null || target.Value.GetComponent<FlyingDrone>() != null;
        }

        TaskStatus KiteTarget()
        {
            Vector3 selfPos = transform.position;
            Vector3 targetPos = target.Value.position;
            Vector3 toTarget = targetPos - selfPos;
            float distance = toTarget.magnitude;
            if (distance <= 0.001f)
            {
                return TaskStatus.Success;
            }

            float minDist = Mathf.Max(1f, droneKiteMinDistance);
            float maxDist = Mathf.Max(minDist + 0.1f, droneKiteMaxDistance);
            Vector3 dir = toTarget / distance;

            if (distance < minDist)
            {
                Vector3 retreat = selfPos - dir * Mathf.Max(1f, droneKiteRetreatDistance);
                if (SamplePosition(ref retreat))
                {
                    SetKiteDestination(retreat);
                }
                return TaskStatus.Success;
            }

            if (distance > maxDist)
            {
                SetKiteDestination(targetPos);
                return TaskStatus.Running;
            }

            Vector3 perpendicular = Vector3.Cross(Vector3.up, dir);
            if ((index % 2) == 0)
            {
                perpendicular = -perpendicular;
            }
            Vector3 orbitPoint = targetPos - dir * ((minDist + maxDist) * 0.5f) + perpendicular.normalized * droneKiteStrafeDistance;
            if (SamplePosition(ref orbitPoint))
            {
                SetKiteDestination(orbitPoint);
            }
            return TaskStatus.Success;
        }

        void SetKiteDestination(Vector3 destination)
        {
            float threshold = Mathf.Max(0.05f, droneKiteDestinationThreshold);
            float interval = Mathf.Max(0.02f, droneKiteRepathInterval);
            if (Time.time < m_NextKiteRepathTime)
            {
                if ((destination - m_LastKiteDestination).sqrMagnitude < threshold * threshold)
                {
                    return;
                }
            }

            SetDestination(destination);
            m_LastKiteDestination = destination;
            m_NextKiteRepathTime = Time.time + interval;
        }
    }
}
