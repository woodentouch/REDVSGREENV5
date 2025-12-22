using UnityEngine;
using UnityEngine.AI;
using BehaviorDesigner.Runtime;

[RequireComponent(typeof(Drone))]
public class RedKamikazeDrone : MonoBehaviour
{
    [SerializeField] float m_DetonationRadius = 2f;
    [SerializeField] float m_Damage = 100f;
    [SerializeField] float m_ChargeSpeed = 10f;
    [SerializeField] float m_RepathInterval = 0.2f;
    [SerializeField] float m_TargetSampleRadius = 2.5f;
    [SerializeField] float m_PathFailGrace = 0.4f;
    [SerializeField] ExplosionSize m_ExplosionSize = ExplosionSize.big;
    [SerializeField] Vector3 m_BombLocalOffset = new Vector3(0f, 1.8f, 0f);
    [SerializeField] float m_BombScale = 1.75f;
    [SerializeField] Color m_BombColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [SerializeField] Color m_BombFuseColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    NavMeshAgent m_Agent;
    BehaviorTree m_BehaviorTree;
    Transform m_Target;
    Transform m_ExplicitTarget;
    Transform m_BombVisual;
    NavMeshPath m_Path;
    string m_TeamTag;
    float m_NextRepathTime;
    float m_LastPathSuccessTime;
    Vector3 m_CurrentDestination;
    bool m_HasExploded;
    bool m_UseDirectChase;

    void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_BehaviorTree = GetComponent<BehaviorTree>();
        m_TeamTag = gameObject.tag;
        m_Path = new NavMeshPath();
        EnsureBombVisual();
    }

    void OnDisable()
    {
        CleanupBombVisual();
    }

    void OnDestroy()
    {
        CleanupBombVisual();
    }

    void OnEnable()
    {
        if (m_BehaviorTree != null)
        {
            m_BehaviorTree.enabled = false;
        }

        EnsureBombVisual();
        if (m_Agent != null)
        {
            m_Agent.isStopped = false;
            m_Agent.speed = Mathf.Max(m_Agent.speed, m_ChargeSpeed);
            m_Agent.acceleration = Mathf.Max(m_Agent.acceleration, m_ChargeSpeed * 6f);
            m_Agent.angularSpeed = Mathf.Max(m_Agent.angularSpeed, 720f);
            m_Agent.stoppingDistance = Mathf.Max(0.1f, m_DetonationRadius * 0.3f);
            m_Agent.autoBraking = false;
            m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            m_Agent.avoidancePriority = 0;
        }
    }

    void EnsureBombVisual()
    {
        if (m_BombVisual != null)
        {
            return;
        }

        var existing = transform.Find("KamikazeBomb");
        if (existing != null)
        {
            m_BombVisual = existing;
            return;
        }

        var bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bomb.name = "KamikazeBomb";
        bomb.transform.SetParent(transform, false);
        bomb.transform.localPosition = m_BombLocalOffset;
        bomb.transform.localScale = Vector3.one * Mathf.Max(0.01f, m_BombScale);
        var collider = bomb.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        var renderer = bomb.GetComponent<Renderer>();
        if (renderer != null)
        {
            var shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            var material = new Material(shader);
            material.color = m_BombColor;
            renderer.material = material;
        }

        var fuse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fuse.name = "KamikazeFuse";
        fuse.transform.SetParent(bomb.transform, false);
        fuse.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        fuse.transform.localScale = new Vector3(0.08f, 0.2f, 0.08f);
        var fuseCollider = fuse.GetComponent<Collider>();
        if (fuseCollider != null)
        {
            Destroy(fuseCollider);
        }
        var fuseRenderer = fuse.GetComponent<Renderer>();
        if (fuseRenderer != null)
        {
            var fuseShader = Shader.Find("Unlit/Color");
            if (fuseShader == null)
            {
                fuseShader = Shader.Find("Standard");
            }
            var fuseMaterial = new Material(fuseShader);
            fuseMaterial.color = m_BombFuseColor;
            fuseRenderer.material = fuseMaterial;
        }

        m_BombVisual = bomb.transform;
    }

    void CleanupBombVisual()
    {
        if (m_BombVisual != null)
        {
            Destroy(m_BombVisual.gameObject);
            m_BombVisual = null;
            return;
        }

        var existing = transform.Find("KamikazeBomb");
        if (existing != null)
        {
            Destroy(existing.gameObject);
        }
    }

    void Update()
    {
        if (m_HasExploded)
        {
            return;
        }

        if (IsTargetValid(m_ExplicitTarget))
        {
            m_Target = m_ExplicitTarget;
        }
        else if (m_ExplicitTarget != null)
        {
            m_ExplicitTarget = null;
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
            Vector3 destination = m_Target.position;
            if (NavMesh.SamplePosition(destination, out var hit, Mathf.Max(0.1f, m_TargetSampleRadius), NavMesh.AllAreas))
            {
                destination = hit.position;
            }
            m_CurrentDestination = destination;
            if (NavMesh.CalculatePath(m_Agent.transform.position, destination, NavMesh.AllAreas, m_Path) && m_Path.status == NavMeshPathStatus.PathComplete)
            {
                m_Agent.isStopped = false;
                m_Agent.SetPath(m_Path);
                m_UseDirectChase = false;
                m_LastPathSuccessTime = Time.time;
            }
            else
            {
                if (Time.time - m_LastPathSuccessTime > m_PathFailGrace)
                {
                    m_UseDirectChase = true;
                }
            }
            m_NextRepathTime = Time.time + m_RepathInterval;
        }

        if (m_UseDirectChase)
        {
            if (m_Agent != null)
            {
                m_Agent.isStopped = true;
            }
            Vector3 dir = (m_Target.position - transform.position);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                dir.Normalize();
                transform.position += dir * (m_ChargeSpeed * Time.deltaTime);
                transform.forward = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            }
        }

        float sqrDistance = (m_Target.position - transform.position).sqrMagnitude;
        if (sqrDistance <= m_DetonationRadius * m_DetonationRadius)
        {
            Explode();
        }
    }

    public void SetExplicitTarget(Transform target)
    {
        if (!IsTargetValid(target))
        {
            return;
        }
        m_ExplicitTarget = target;
        m_Target = target;
        m_CurrentDestination = target.position;
        RedBattleLogger.Log($"Kamikaze {name} assigned explicit target {target.name}");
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
