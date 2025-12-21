using UnityEngine;
using UnityEngine.AI;
using BehaviorDesigner.Runtime;

[RequireComponent(typeof(Drone))]
public class RedKamikazeDrone : MonoBehaviour
{
    [SerializeField] float m_DetonationRadius = 2f;
    [SerializeField] float m_Damage = 50f;
    [SerializeField] float m_ChargeSpeed = 10f;
    [SerializeField] float m_RepathInterval = 0.2f;
    [SerializeField] ExplosionSize m_ExplosionSize = ExplosionSize.big;

    NavMeshAgent m_Agent;
    BehaviorTree m_BehaviorTree;
    Transform m_Target;
    string m_TeamTag;
    float m_NextRepathTime;
    bool m_HasExploded;

    void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_BehaviorTree = GetComponent<BehaviorTree>();
        m_TeamTag = gameObject.tag;
    }

    void OnEnable()
    {
        if (m_BehaviorTree != null)
        {
            m_BehaviorTree.enabled = false;
        }

        if (m_Agent != null)
        {
            m_Agent.isStopped = false;
            m_Agent.speed = Mathf.Max(m_Agent.speed, m_ChargeSpeed);
            m_Agent.acceleration = Mathf.Max(m_Agent.acceleration, m_ChargeSpeed * 6f);
            m_Agent.angularSpeed = Mathf.Max(m_Agent.angularSpeed, 720f);
            m_Agent.stoppingDistance = Mathf.Max(0.1f, m_DetonationRadius * 0.3f);
            m_Agent.autoBraking = false;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }
    }

    void Update()
    {
        if (m_HasExploded)
        {
            return;
        }

        if (!IsTargetValid(m_Target))
        {
            m_Target = FindNearestEnemyTurret();
            if (!IsTargetValid(m_Target))
            {
                return;
            }
        }

        if (m_Agent != null && Time.time >= m_NextRepathTime)
        {
            m_Agent.SetDestination(m_Target.position);
            m_NextRepathTime = Time.time + m_RepathInterval;
        }

        float sqrDistance = (m_Target.position - transform.position).sqrMagnitude;
        if (sqrDistance <= m_DetonationRadius * m_DetonationRadius)
        {
            Explode();
        }
    }

    Transform FindNearestEnemyTurret()
    {
        Turret[] turrets = FindObjectsOfType<Turret>();
        Transform best = null;
        float bestSqr = float.MaxValue;

        foreach (var turret in turrets)
        {
            if (turret == null) continue;
            if (turret.CompareTag(m_TeamTag)) continue;

            var health = turret.GetComponentInChildren<Health>();
            if (health != null && health.Value <= 0f) continue;

            float sqr = (turret.transform.position - transform.position).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = turret.transform;
            }
        }

        if (best != null)
        {
            RedBattleLogger.Log($"Kamikaze {name} locked {best.name}");
        }

        return best;
    }

    bool IsTargetValid(Transform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        var health = target.GetComponentInChildren<Health>();
        return health == null || health.Value > 0f;
    }

    void Explode()
    {
        if (m_HasExploded)
        {
            return;
        }
        m_HasExploded = true;

        Vector3 dir = transform.forward;
        GameObject explosionTarget = gameObject;
        if (m_Target != null)
        {
            dir = (m_Target.position - transform.position).normalized;
            if (dir.sqrMagnitude < 0.001f)
            {
                dir = transform.forward;
            }
            explosionTarget = m_Target.gameObject;

            var health = m_Target.GetComponentInChildren<Health>();
            if (health != null)
            {
                health.InflictDamage(m_Damage);
            }
        }

        if (ExplosionManager.Instance != null)
        {
            ExplosionManager.Instance.SpawnExplosionOnObject(transform.position, dir, explosionTarget, m_ExplosionSize);
        }

        RedBattleLogger.Log($"Kamikaze {name} exploded on {(m_Target != null ? m_Target.name : "no target")} for {m_Damage:0.#} damage");

        var drone = GetComponent<Drone>();
        if (drone != null)
        {
            drone.Die();
            return;
        }

        var element = GetComponent<ArmyElement>();
        if (element != null)
        {
            element.Die();
            return;
        }

        Destroy(gameObject);
    }
}
