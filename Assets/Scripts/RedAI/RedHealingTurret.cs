using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Turret))]
public class RedHealingTurret : MonoBehaviour
{
    [SerializeField] float m_HealRadius = 4f;
    [SerializeField] float m_HealPerPulse = 50f;
    [SerializeField] float m_PulseCooldown = 1.5f;
    [SerializeField] float m_TargetBonus = 1.5f;
    [SerializeField] AnimationCurve m_DistanceFalloff = AnimationCurve.Linear(0f, 1f, 1f, 0.2f);
    [Header("Aura")]
    [SerializeField] bool m_AutoPulse = true;
    [SerializeField] bool m_ShowAura = true;
    [SerializeField] float m_AuraHeight = 0.05f;
    [SerializeField] Color m_AuraColor = new Color(0f, 1f, 0.6f, 0.45f);
    [SerializeField] float m_AuraPulseDuration = 0.4f;

    readonly Collider[] m_OverlapResults = new Collider[32];
    float m_NextPulseTime = 0f;
    Transform m_Transform;
    string m_TeamTag;
    Transform m_AuraTransform;
    Renderer m_AuraRenderer;
    Color m_AuraBaseColor;
    float m_LastPulseTime = -999f;

    static Material s_AuraMaterial;

    void Awake()
    {
        m_Transform = transform;
        m_TeamTag = gameObject.tag;
        SetupAura();
    }

    void Update()
    {
        if (m_AutoPulse)
        {
            PulseHeal(null);
        }
        UpdateAuraFade();
    }

    void OnEnable() => SetupAura();

    void OnDisable()
    {
        if (m_AuraTransform != null)
        {
            Destroy(m_AuraTransform.gameObject);
            m_AuraTransform = null;
        }
    }

    void OnValidate()
    {
        if (m_AuraTransform != null)
        {
            UpdateAuraScale();
        }
    }

    public bool IsReady => Time.time >= m_NextPulseTime;

    public bool PulseHeal(Transform preferredTarget)
    {
        if (!IsReady)
        {
            return false;
        }

        int count = Physics.OverlapSphereNonAlloc(m_Transform.position, m_HealRadius, m_OverlapResults);
        bool healed = false;
        m_NextPulseTime = Time.time + m_PulseCooldown;

        for (int i = 0; i < count; i++)
        {
            var collider = m_OverlapResults[i];
            if (collider == null) continue;
            if (!collider.gameObject.CompareTag(m_TeamTag)) continue;
            if (collider.transform == m_Transform || collider.transform.IsChildOf(m_Transform)) continue;

            var health = collider.GetComponentInChildren<Health>();
            if (health == null || health.Value >= health.MaxValue) continue;

            float distance = Vector3.Distance(collider.transform.position, m_Transform.position);
            float falloff = Mathf.Clamp01(m_DistanceFalloff.Evaluate(distance / Mathf.Max(0.01f, m_HealRadius)));
            float healAmount = m_HealPerPulse * falloff;
            if (preferredTarget != null && collider.transform.IsChildOf(preferredTarget))
            {
                healAmount *= m_TargetBonus;
            }

            health.Heal(healAmount);
        RedBattleLogger.Log($"Healing turret {name} restored {healAmount:F1} HP to {collider.name}");
            healed = true;
        }
        if (healed)
        {
            PulseAura();
        }

        return healed;
    }

    void SetupAura()
    {
        if (!m_ShowAura) return;
        if (m_AuraTransform != null) return;

        if (s_AuraMaterial == null)
        {
            var tex = Resources.Load<Texture2D>("HealAura");
            if (tex)
            {
                var shader = Shader.Find("Unlit/Transparent");
                if (shader)
                {
                    s_AuraMaterial = new Material(shader);
                    s_AuraMaterial.mainTexture = tex;
                }
            }
        }

        if (s_AuraMaterial == null) return;

        var auraGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(auraGO.GetComponent<Collider>());
        auraGO.name = "HealAura";
        auraGO.transform.SetParent(m_Transform, false);
        auraGO.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
        auraGO.transform.localPosition = new Vector3(0f, m_AuraHeight, 0f);
        m_AuraRenderer = auraGO.GetComponent<MeshRenderer>();
        m_AuraRenderer.material = new Material(s_AuraMaterial);
        m_AuraBaseColor = m_AuraColor;
        m_AuraRenderer.material.color = m_AuraBaseColor;
        m_AuraTransform = auraGO.transform;
        UpdateAuraScale();
    }

    void UpdateAuraScale()
    {
        if (m_AuraTransform == null) return;
        float diameter = m_HealRadius * 2f;
        m_AuraTransform.localScale = new Vector3(diameter, diameter, 1f);
    }

    void PulseAura()
    {
        if (m_AuraRenderer == null) return;
        m_LastPulseTime = Time.time;
        m_AuraRenderer.material.color = m_AuraBaseColor;
    }

    void UpdateAuraFade()
    {
        if (m_AuraRenderer == null || m_AuraPulseDuration <= 0f) return;
        float t = (Time.time - m_LastPulseTime) / m_AuraPulseDuration;
        t = Mathf.Clamp01(t);
        var color = m_AuraBaseColor;
        color.a *= Mathf.Lerp(1f, 0.35f, t);
        m_AuraRenderer.material.color = color;
    }
}
