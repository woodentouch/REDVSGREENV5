using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Linq;
using UnityEngine.SceneManagement;
using BehaviorDesigner.Runtime;

public class ArmyManagerRed : ArmyManager
{
    [Header("Phase Control")]
    [SerializeField] float m_PhaseOneDuration = 5f;
    public enum SquadRole { AntiDroneClose, AntiDroneFar, AntiTurret }

    [Header("Squads")]
    [SerializeField] int[] m_SquadPattern = new int[] { 5, 5, 3 };
    [SerializeField] SquadRole[] m_SquadRoles = new SquadRole[] { SquadRole.AntiDroneClose, SquadRole.AntiDroneFar, SquadRole.AntiTurret };

    [Header("Engagement")]
    [SerializeField] int m_TurretSwitchEnemyDroneThreshold = 4;
    [SerializeField] bool m_ForceTurretRushUntilTurretsDown = true;

    [Header("Formation Radii")]
    [SerializeField] float m_CloseRadius = 6f;
    [SerializeField] float m_FarRadius = 10f;
    [SerializeField] float m_TurretRadius = 14f;
    [Header("Push Mode")]
    [SerializeField] bool m_PushForward = true;
    [Header("Healing")]
    [SerializeField] bool m_EnableHealing = true;

    [Header("Kamikaze")]
    [SerializeField] bool m_EnableKamikaze = true;
    [SerializeField] int m_KamikazeCount = 1;
    [SerializeField] int[] m_KamikazeTurretTargets = new int[] { 2 };

    float m_PhaseTimer;
    readonly Dictionary<IArmyElement, int> m_SquadIndexByElement = new Dictionary<IArmyElement, int>();
    readonly Dictionary<int, Transform> m_SquadTargets = new Dictionary<int, Transform>();
    Transform m_TurretFocusTarget;
    Transform m_EndgameDroneTarget;

    public static ArmyManagerRed Instance { get; private set; }

    public float PhaseTimer => m_PhaseTimer;
    public float PhaseOneDuration => m_PhaseOneDuration;
    public bool IsPhaseOneActive => PhaseTimer < m_PhaseOneDuration;
    public float RemainingPhaseOneTime => Mathf.Max(0f, m_PhaseOneDuration - PhaseTimer);
    public bool PushForward => m_PushForward;
    public bool EnableHealing => m_EnableHealing;
    public int TurretSwitchEnemyDroneThreshold => m_TurretSwitchEnemyDroneThreshold;
    public bool TurretRushActive => m_ForceTurretRushUntilTurretsDown && CountAliveEnemies<Turret>() > 0;
    public bool ForceTurretRushUntilTurretsDown => m_ForceTurretRushUntilTurretsDown;

	private void Awake()
	{
		Instance = this;
		m_PhaseTimer = 0f;
	}

    private void Update()
    {
        if (Timer.Instance != null)
        {
            m_PhaseTimer = Timer.Value;
        }
        else
        {
            m_PhaseTimer += Time.deltaTime;
        }
    }

    public void ResetPhaseTimer()
    {
        m_PhaseTimer = 0f;
    }

    public override IEnumerator Start()
    {
        yield return base.Start();
        RedBattleLogger.Initialize(SceneManager.GetActiveScene().name);
        RedBattleLogger.Log($"DataPath: {Application.dataPath}");
        RedBattleLogger.Log($"Config: squadPattern=[{FormatIntArray(m_SquadPattern)}], squadRoles=[{FormatRoles(m_SquadRoles)}], enableHealing={m_EnableHealing}, phaseOneDuration={m_PhaseOneDuration:0.##}, turretSwitchThreshold={m_TurretSwitchEnemyDroneThreshold}, turretRush={m_ForceTurretRushUntilTurretsDown}, kamikaze={m_EnableKamikaze}x{m_KamikazeCount}");
        RedBattleLogger.Log("Phase 1 defense window: " + m_PhaseOneDuration + "s");
        BuildSquads();
        EnsureHealingTurrets();
        AssignKamikazeDrones();
    }

    public override void ArmyElementHasBeenKilled(GameObject go)
    {
        base.ArmyElementHasBeenKilled(go);
        int nDrones = 0, nTurrets = 0, health = 0;
        ComputeStatistics(ref nDrones, ref nTurrets, ref health);
        RedBattleLogger.Log($"Lost unit: {go.name} | drones left: {nDrones} | turrets left: {nTurrets} | total HP: {health}");

        IArmyElement element = go.GetComponent<IArmyElement>();
        if (element != null && m_SquadIndexByElement.TryGetValue(element, out int squadIdx))
        {
            m_SquadIndexByElement.Remove(element);
            if (!m_SquadIndexByElement.ContainsValue(squadIdx))
            {
                m_SquadTargets.Remove(squadIdx);
            }
        }
        else
        {
            if (m_TurretFocusTarget != null && !IsTargetValid(m_TurretFocusTarget))
            {
                m_TurretFocusTarget = null;
            }
        }

        if (m_ArmyElements.Count == 0)
        {
            GUIUtility.systemCopyBuffer = "0\t" + ((int)Timer.Value).ToString() + "\t0\t0\t0";
            RedBattleLogger.Log("Red army defeated");
            RedBattleLogger.FlushToConsole("Red defeat log");
        }
    }

    public void GreenArmyIsDead(string deadArmyTag)
    {
        int nDrones = 0, nTurrets = 0, health = 0;
        ComputeStatistics(ref nDrones, ref nTurrets, ref health);
        GUIUtility.systemCopyBuffer = "1\t" + ((int)Timer.Value).ToString() + "\t" + nDrones.ToString() + "\t" + nTurrets.ToString() + "\t" + health.ToString();

        RefreshHudDisplay(); //pour une derniŠre mise … jour en cas de victoire
        RedBattleLogger.Log("Green army defeated");
        RedBattleLogger.FlushToConsole("Victory log");
        RedBattleLogger.Disable();
    }

    void BuildSquads()
    {
        m_SquadIndexByElement.Clear();
        m_SquadTargets.Clear();

        var drones = m_ArmyElements.OfType<Drone>().ToList();
        int droneIndex = 0;
        int squadIdx = 0;
        RedBattleLogger.Log($"Building squads for {drones.Count} drones");

        if (m_SquadPattern != null && m_SquadPattern.Length > 0)
        {
            for (int i = 0; i < m_SquadPattern.Length && droneIndex < drones.Count; i++)
            {
                int squadSize = Mathf.Max(1, m_SquadPattern[i]);
                for (int j = 0; j < squadSize && droneIndex < drones.Count; j++)
                {
                    m_SquadIndexByElement[drones[droneIndex++]] = squadIdx;
                }
                RedBattleLogger.Log($"Squad {squadIdx} planned size {squadSize}");
                squadIdx++;
            }
        }

        while (droneIndex < drones.Count)
        {
            m_SquadIndexByElement[drones[droneIndex++]] = squadIdx;
        }
        RedBattleLogger.Log($"Total squads created: {squadIdx + 1}");
    }

    void EnsureHealingTurrets()
    {
        if (!m_EnableHealing)
        {
            foreach (var turret in GetFriendlyElements<Turret>())
            {
                if (turret == null) continue;
                var existing = turret.GetComponent<RedHealingTurret>();
                if (existing != null)
                {
                    Destroy(existing);
                }
            }
            return;
        }

        foreach (var turret in GetFriendlyElements<Turret>())
        {
            if (turret == null) continue;
            if (!turret.GetComponent<RedHealingTurret>())
            {
                turret.gameObject.AddComponent<RedHealingTurret>();
            }
        }
    }

    public Transform GetSquadTarget(IArmyElement element)
    {
        if (element == null) return null;
        if (!m_SquadIndexByElement.TryGetValue(element, out int squadIdx))
        {
            return null;
        }

        return GetSquadTargetInternal(squadIdx);
    }

    public void AssignSquadTarget(IArmyElement element, Transform target)
    {
        if (element == null) return;
        if (!m_SquadIndexByElement.TryGetValue(element, out int squadIdx))
        {
            return;
        }

        if (target == null)
        {
            ClearSquadTarget(element);
            return;
        }

        m_SquadTargets[squadIdx] = target;
        RedBattleLogger.Log($"Squad {squadIdx} targeting {target.name}");
    }

    SquadRole GetRoleForIndex(int squadIdx)
    {
        if (m_SquadRoles != null && squadIdx >= 0 && squadIdx < m_SquadRoles.Length) return m_SquadRoles[squadIdx];
        if (m_SquadRoles != null && m_SquadRoles.Length > 0) return m_SquadRoles[Mathf.Clamp(squadIdx, 0, m_SquadRoles.Length - 1)];
        return SquadRole.AntiDroneClose;
    }

    public SquadRole GetSquadRole(IArmyElement element)
    {
        if (element == null) return SquadRole.AntiDroneClose;
        if (!m_SquadIndexByElement.TryGetValue(element, out int squadIdx)) return SquadRole.AntiDroneClose;
        return GetRoleForIndex(squadIdx);
    }

    public float GetFormationRadius(IArmyElement element)
    {
        return GetFormationRadius(GetSquadRole(element));
    }

    public float GetFormationRadius(SquadRole role)
    {
        switch (role)
        {
            case SquadRole.AntiDroneFar:
                return m_FarRadius;
            case SquadRole.AntiTurret:
                return m_TurretRadius;
            default:
                return m_CloseRadius;
        }
    }

    Transform GetSquadTargetInternal(int squadIdx)
    {
        if (m_SquadTargets.TryGetValue(squadIdx, out Transform target))
        {
            if (IsTargetValid(target))
            {
                return target;
            }
            m_SquadTargets.Remove(squadIdx);
        }
        return null;
    }

    bool IsTargetValid(Transform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        var health = target.GetComponentInChildren<Health>();
        return health == null || health.Value > 0f;
    }

    public void ClearSquadTarget(IArmyElement element)
    {
        if (element == null) return;
        if (!m_SquadIndexByElement.TryGetValue(element, out int squadIdx))
        {
            return;
        }

        if (m_SquadTargets.Remove(squadIdx))
        {
            RedBattleLogger.Log($"Squad {squadIdx} target cleared");
        }
    }

    public Transform GetTurretFocusTarget()
    {
        if (IsTargetValid(m_TurretFocusTarget)) return m_TurretFocusTarget;
        m_TurretFocusTarget = null;
        return null;
    }

    public void AssignTurretFocusTarget(Transform target)
    {
        if (target == null || !IsTargetValid(target) || target.GetComponent<Turret>() == null)
        {
            m_TurretFocusTarget = null;
            return;
        }

        // Ne remplace la cible partagée que si aucune cible ou si l'actuelle n'est plus valide.
        if (!IsTargetValid(m_TurretFocusTarget))
        {
            m_TurretFocusTarget = target;
        }
    }

    public Transform GetEndgameDroneTarget()
    {
        if (IsTargetValid(m_EndgameDroneTarget) && IsDroneTarget(m_EndgameDroneTarget))
        {
            return m_EndgameDroneTarget;
        }
        m_EndgameDroneTarget = null;
        return null;
    }

    public Transform GetOrSelectEndgameDroneTarget()
    {
        var existing = GetEndgameDroneTarget();
        if (existing != null)
        {
            return existing;
        }

        Transform best = null;
        float bestRatio = float.MaxValue;
        float bestDist = float.MaxValue;
        Vector3 origin = GetEndgameOrigin();
        ConsiderEndgameTargets(GetAllEnemiesOfType<Drone>(false), origin, ref best, ref bestRatio, ref bestDist);
        ConsiderEndgameTargets(GetAllEnemiesOfType<FlyingDrone>(false), origin, ref best, ref bestRatio, ref bestDist);

        if (best != null)
        {
            m_EndgameDroneTarget = best;
            RedBattleLogger.Log($"Endgame focus target: {best.name}");
        }
        return best;
    }

    void ConsiderEndgameTargets(IEnumerable<ArmyElement> enemies, Vector3 origin, ref Transform best, ref float bestRatio, ref float bestDist)
    {
        if (enemies == null) return;
        foreach (var enemy in enemies)
        {
            if (enemy == null) continue;
            var health = enemy.GetComponentInChildren<Health>();
            if (health != null && health.Value <= 0f) continue;
            float ratio = 1f;
            if (health != null && health.MaxValue > 0f)
            {
                ratio = health.Value / health.MaxValue;
            }
            float dist = (enemy.transform.position - origin).sqrMagnitude;
            if (ratio < bestRatio - 0.0001f || (Mathf.Abs(ratio - bestRatio) < 0.0001f && dist < bestDist))
            {
                best = enemy.transform;
                bestRatio = ratio;
                bestDist = dist;
            }
        }
    }

    bool IsDroneTarget(Transform candidate)
    {
        if (candidate == null) return false;
        if (candidate.GetComponent<Drone>() != null) return true;
        return candidate.GetComponent<FlyingDrone>() != null;
    }

    Vector3 GetEndgameOrigin()
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (var element in m_ArmyElements)
        {
            if (element is Drone || element is FlyingDrone)
            {
                var comp = element as Component;
                if (comp != null)
                {
                    sum += comp.transform.position;
                    count++;
                }
            }
        }
        return count > 0 ? sum / count : transform.position;
    }

    // Legacy API used by target selectors; roles are currently disabled.
    public bool IsMartyr(IArmyElement element) => false;
    public bool IsGuardian(IArmyElement element) => false;
    public IReadOnlyList<Turret> GetMartyrTurrets() => Array.Empty<Turret>();

    static string FormatIntArray(int[] values)
    {
        if (values == null || values.Length == 0) return "";
        return string.Join(", ", values);
    }

    void AssignKamikazeDrones()
    {
        if (!m_EnableKamikaze || m_KamikazeCount <= 0)
        {
            RemoveKamikazeFromAll();
            return;
        }

        int desiredCount = m_KamikazeCount;
        if (m_KamikazeTurretTargets != null && m_KamikazeTurretTargets.Length > 0)
        {
            desiredCount = Mathf.Min(desiredCount, m_KamikazeTurretTargets.Length);
        }

        int assigned = 0;
        int targetSlot = 0;
        foreach (var drone in m_ArmyElements.OfType<Drone>())
        {
            if (assigned >= desiredCount)
            {
                if (drone != null)
                {
                    var existing = drone.GetComponent<RedKamikazeDrone>();
                    if (existing != null)
                    {
                        Destroy(existing);
                    }
                }
                continue;
            }

            if (drone != null)
            {
                var kamikaze = drone.GetComponent<RedKamikazeDrone>();
                if (kamikaze == null)
                {
                    kamikaze = drone.gameObject.AddComponent<RedKamikazeDrone>();
                }

                if (kamikaze != null && m_KamikazeTurretTargets != null && targetSlot < m_KamikazeTurretTargets.Length)
                {
                    var explicitTarget = FindEnemyTurretByIndex(m_KamikazeTurretTargets[targetSlot]);
                    if (explicitTarget != null)
                    {
                        kamikaze.SetExplicitTarget(explicitTarget);
                    }
                    targetSlot++;
                }

                assigned++;
            }
        }

        if (assigned > 0)
        {
            RedBattleLogger.Log($"Kamikaze assigned: {assigned} drone(s)");
        }
    }

    void RemoveKamikazeFromAll()
    {
        foreach (var drone in m_ArmyElements.OfType<Drone>())
        {
            if (drone == null) continue;
            var existing = drone.GetComponent<RedKamikazeDrone>();
            if (existing != null)
            {
                Destroy(existing);
            }
        }
    }

    Transform FindEnemyTurretByIndex(int index)
    {
        foreach (var turret in GetAllEnemiesOfType<Turret>(false))
        {
            if (turret == null) continue;
            var health = turret.GetComponentInChildren<Health>();
            if (health != null && health.Value <= 0f) continue;
            if (TryGetTurretIndex(turret.name, out int turretIndex) && turretIndex == index)
            {
                return turret.transform;
            }
        }
        return null;
    }

    bool TryGetTurretIndex(string turretName, out int index)
    {
        index = -1;
        if (string.IsNullOrEmpty(turretName)) return false;
        int open = turretName.LastIndexOf('(');
        int close = turretName.LastIndexOf(')');
        if (open < 0 || close <= open + 1) return false;
        string inner = turretName.Substring(open + 1, close - open - 1);
        return int.TryParse(inner, out index);
    }

    public int CountAliveEnemies<T>() where T : ArmyElement
    {
        int count = 0;
        foreach (var enemy in GetAllEnemiesOfType<T>(false))
        {
            if (enemy == null) continue;
            var health = enemy.GetComponentInChildren<Health>();
            if (health == null || health.Value > 0f)
            {
                count++;
            }
        }
        return count;
    }

    static string FormatRoles(SquadRole[] roles)
    {
        if (roles == null || roles.Length == 0) return "";
        return string.Join(", ", roles);
    }
}
