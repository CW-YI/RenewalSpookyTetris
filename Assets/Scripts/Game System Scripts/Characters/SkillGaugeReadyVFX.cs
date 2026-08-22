using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-only color blink used by every character's full skill gauge.
/// It mirrors the assigned gauge sprite, so it works with the 2, 4, and 6 gauge shapes.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkillGaugeReadyVFX : MonoBehaviour
{
    private static readonly Color NeonGreen = new Color(0.42f, 1f, 0.05f, 1f);

    private Image gauge;
    private Color baseColor;
    private bool initialized;
    private bool ready;

    public static SkillGaugeReadyVFX GetOrCreate(Image target)
    {
        if (target == null) return null;
        SkillGaugeReadyVFX effect = target.GetComponent<SkillGaugeReadyVFX>();
        if (effect == null) effect = target.gameObject.AddComponent<SkillGaugeReadyVFX>();
        effect.Initialize();
        return effect;
    }

    private void Awake()
    {
        Initialize();
    }

    public void SetReady(bool value)
    {
        Initialize();
        if (!initialized || ready == value) return;
        ready = value;
        ApplyReadyState();
    }

    private void Update()
    {
        if (!ready || !initialized) return;

        float time = Time.unscaledTime;
        float pulse = 0.5f + Mathf.Sin(time * 6.2f) * 0.5f;
        float sharpPulse = Mathf.Pow(pulse, 1.7f);

        Color gaugeColor = Color.Lerp(baseColor, NeonGreen, 0.52f + sharpPulse * 0.34f);
        gaugeColor.a = baseColor.a;
        gauge.color = gaugeColor;
    }

    private void Initialize()
    {
        if (initialized) return;
        gauge = GetComponent<Image>();
        if (gauge == null) return;

        baseColor = gauge.color;
        initialized = true;
        ApplyReadyState();
    }

    private void ApplyReadyState()
    {
        if (!initialized) return;
        if (!ready && gauge != null) gauge.color = baseColor;
    }

    private void OnDisable()
    {
        if (gauge != null) gauge.color = baseColor;
    }

    private void OnDestroy()
    {
        if (gauge != null) gauge.color = baseColor;
    }
}
