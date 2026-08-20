using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-only neon pulse used by every character's full skill gauge.
/// It mirrors the assigned gauge sprite, so it works with the 2, 4, and 6 gauge shapes.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkillGaugeReadyVFX : MonoBehaviour
{
    private static readonly Color NeonGreen = new Color(0.42f, 1f, 0.05f, 1f);
    private static readonly Vector2[] SparkleAnchors =
    {
        new Vector2(0.08f, 0.28f),
        new Vector2(0.34f, 0.92f),
        new Vector2(0.72f, 0.12f),
        new Vector2(0.94f, 0.66f)
    };

    private Image gauge;
    private Color baseColor;
    private Image glow;
    private Outline glowOutline;
    private Image[] sparkles;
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

        Color glowColor = Color.Lerp(NeonGreen, Color.white, sharpPulse * 0.34f);
        glowColor.a = 0.13f + sharpPulse * 0.22f;
        glow.color = glowColor;
        glow.rectTransform.localScale = Vector3.one * (1.025f + sharpPulse * 0.045f);

        Color outlineColor = NeonGreen;
        outlineColor.a = 0.38f + sharpPulse * 0.48f;
        glowOutline.effectColor = outlineColor;
        float outlineSize = 2.5f + sharpPulse * 3.5f;
        glowOutline.effectDistance = new Vector2(outlineSize, -outlineSize);

        for (int i = 0; i < sparkles.Length; i++)
        {
            float phase = Mathf.Repeat(time * 1.35f + i * 0.27f, 1f);
            float sparkle = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 7f);
            Color sparkleColor = Color.Lerp(NeonGreen, Color.white, 0.72f);
            sparkleColor.a = sparkle * 0.95f;
            sparkles[i].color = sparkleColor;
            sparkles[i].rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(7f, 19f, sparkle);
            sparkles[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f + time * 75f * (i % 2 == 0 ? 1f : -1f));
        }
    }

    private void Initialize()
    {
        if (initialized) return;
        gauge = GetComponent<Image>();
        if (gauge == null) return;

        baseColor = gauge.color;
        glow = CreateGaugeGlow();
        glowOutline = glow.gameObject.AddComponent<Outline>();
        glowOutline.useGraphicAlpha = true;

        sparkles = new Image[SparkleAnchors.Length];
        for (int i = 0; i < sparkles.Length; i++)
            sparkles[i] = CreateSparkle(i, SparkleAnchors[i]);

        initialized = true;
        ApplyReadyState();
    }

    private Image CreateGaugeGlow()
    {
        GameObject glowObject = new GameObject("Ready Neon Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        glowObject.layer = gameObject.layer;
        glowObject.transform.SetParent(transform, false);

        RectTransform rect = glowObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = glowObject.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = gauge.sprite;
        image.type = gauge.type;
        image.preserveAspect = gauge.preserveAspect;
        image.fillCenter = gauge.fillCenter;
        image.fillMethod = gauge.fillMethod;
        image.fillOrigin = gauge.fillOrigin;
        image.fillClockwise = gauge.fillClockwise;
        image.fillAmount = 1f;
        image.pixelsPerUnitMultiplier = gauge.pixelsPerUnitMultiplier;
        return image;
    }

    private Image CreateSparkle(int index, Vector2 anchor)
    {
        GameObject sparkleObject = new GameObject("Ready Sparkle " + (index + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        sparkleObject.layer = gameObject.layer;
        sparkleObject.transform.SetParent(transform, false);

        RectTransform rect = sparkleObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.one * 12f;

        Image image = sparkleObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private void ApplyReadyState()
    {
        if (!initialized) return;
        if (glow != null) glow.gameObject.SetActive(ready);
        if (sparkles != null)
            for (int i = 0; i < sparkles.Length; i++)
                if (sparkles[i] != null) sparkles[i].gameObject.SetActive(ready);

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
