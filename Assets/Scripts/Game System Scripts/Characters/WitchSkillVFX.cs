using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Witch-only presentation layer. The broom art is supplied by the
/// Resources/SkillVFX/Witch/WitchBroomVisual prefab so this effect never falls
/// back to the old generated WitchBroom image.
/// </summary>
public sealed class WitchSkillVFX : MonoBehaviour
{
    private const int EffectSortingOrder = 920;
    // The full-screen game background uses order -2 and each board background
    // uses -1. Sharing -2 with the game background while sitting closer to the
    // camera at z -0.35 places the broom between those two backgrounds. The
    // board background, grid, blocks, characters, and UI all remain above it.
    private const int PerspectiveSortingOrder = -2;
    private const float BroomWorldHeight = 7.6f;
    private const float HeroScaleMultiplier = 2.15f;
    private const float PerspectiveEntryScale = 0.2f;
    private const float PerspectiveExitHeroScale = 0.62f;
    private static readonly Color WitchColor = new Color(0.72f, 0.24f, 1f, 1f);

    private readonly List<GameObject> liveObjects = new List<GameObject>();
    private readonly Coroutine[] activeRoutines = new Coroutine[3];
    private readonly GameObject[] activeBrooms = new GameObject[3];
    private readonly Dictionary<Transform, Vector3> emphasisBaseScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> emphasisRoutines = new Dictionary<Transform, Coroutine>();

    private GameObject broomVisualPrefab;
    private Texture2D glowTexture;
    private Sprite glowSprite;

    private void Awake()
    {
        broomVisualPrefab = Resources.Load<GameObject>("SkillVFX/Witch/WitchBroomVisual");
        if (broomVisualPrefab == null)
            Debug.LogError("[WitchSkillVFX] WitchBroomVisual prefab could not be loaded.");
        CreateGlowSprite();
    }

    private void OnDestroy()
    {
        for (int player = 1; player <= 2; player++) CancelActive(player);
        for (int i = liveObjects.Count - 1; i >= 0; i--)
            if (liveObjects[i] != null) Destroy(liveObjects[i]);
        liveObjects.Clear();

        foreach (KeyValuePair<Transform, Vector3> entry in emphasisBaseScales)
            if (entry.Key != null) entry.Key.localScale = entry.Value;
        emphasisBaseScales.Clear();
        emphasisRoutines.Clear();

        if (glowSprite != null) Destroy(glowSprite);
        if (glowTexture != null) Destroy(glowTexture);
    }

    public void PlayActive(int player, int blockedRows, Animator animator, Slider trashGauge, float startingGaugeValue)
    {
        if (player < 1 || player > 2 || blockedRows <= 0) return;
        CancelActive(player);

        if (animator != null)
        {
            animator.SetTrigger("Attack");
            TriggerCharacterEmphasis(animator.transform);
        }

        activeRoutines[player] = StartCoroutine(ActiveRoutine(player, blockedRows, trashGauge, Mathf.Clamp01(startingGaugeValue)));
    }

    private void CancelActive(int player)
    {
        if (activeRoutines[player] != null)
        {
            StopCoroutine(activeRoutines[player]);
            activeRoutines[player] = null;
        }
        if (activeBrooms[player] != null)
        {
            DestroyTracked(activeBrooms[player]);
            activeBrooms[player] = null;
        }
    }

    private IEnumerator ActiveRoutine(int player, int blockedRows, Slider trashGauge, float startingGaugeValue)
    {
        Vector3 boardCenter = BoardCenter(player, 9f);
        Vector3 screenCenter = ViewportWorldPosition(new Vector2(0.5f, 0.52f), boardCenter);
        Vector3 offscreenStart = ViewportWorldPosition(new Vector2(1.42f, 0.52f), boardCenter);
        Vector3 perspectiveStart = ViewportWorldPosition(new Vector2(-0.3f, 0.86f), boardCenter);
        GameObject broom = CreateBroom(perspectiveStart);
        activeBrooms[player] = broom;
        if (broom == null)
        {
            activeRoutines[player] = null;
            yield break;
        }

        Vector3 restScale = broom.transform.localScale;
        Vector3 heroScale = restScale * HeroScaleMultiplier;
        Vector3 perspectiveStartScale = restScale * PerspectiveEntryScale;
        Vector3 perspectiveEndScale = heroScale * PerspectiveExitHeroScale;

        // A distant broom crosses behind all falling/placed blocks from lower-left to upper-right.
        // Once it is fully outside on the right, it turns around and becomes the
        // foreground hero broom used by the existing entrance.
        SetBroomRenderPriority(broom, false);
        SetBroomFlipX(broom, true);
        broom.transform.localScale = perspectiveStartScale;
        broom.transform.rotation = Quaternion.Euler(0f, 0f, 12f);

        float elapsed = 0f;
        const float perspectiveFlybyDuration = 1.2f;
        while (elapsed < perspectiveFlybyDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / perspectiveFlybyDuration));
            Vector3 control = Vector3.Lerp(perspectiveStart, offscreenStart, 0.48f) + Vector3.up * 0.6f;
            broom.transform.position = QuadraticBezier(perspectiveStart, control, offscreenStart, t);
            broom.transform.localScale = Vector3.Lerp(perspectiveStartScale, perspectiveEndScale, EaseInOut(t));
            broom.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(12f, 24f, t));
            HoldGauge(trashGauge, startingGaugeValue);
            yield return null;
        }
        if (broom == null) yield break;

        broom.transform.position = offscreenStart;
        broom.transform.localScale = perspectiveEndScale;
        broom.transform.rotation = Quaternion.Euler(0f, 0f, -14f);
        SetBroomFlipX(broom, false);
        SetBroomRenderPriority(broom, true);

        // Enter from beyond the right edge and arrive large at the screen center.
        elapsed = 0f;
        const float approachDuration = 0.85f;
        while (elapsed < approachDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / approachDuration));
            Vector3 control = Vector3.Lerp(offscreenStart, screenCenter, 0.5f) + Vector3.up * 2.3f;
            broom.transform.position = QuadraticBezier(offscreenStart, control, screenCenter, t);
            broom.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(-14f, 0f, t));
            broom.transform.localScale = Vector3.Lerp(perspectiveEndScale, heroScale, EaseOut(t));
            HoldGauge(trashGauge, startingGaugeValue);
            yield return null;
        }
        if (broom == null) yield break;

        broom.transform.position = screenCenter;
        broom.transform.rotation = Quaternion.identity;
        broom.transform.localScale = heroScale;
        StartCoroutine(GlowBurst(screenCenter, WitchColor, 4.8f, 0.3f));

        elapsed = 0f;
        const float arrivalHold = 0.2f;
        while (elapsed < arrivalHold && broom != null)
        {
            elapsed += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(Mathf.Clamp01(elapsed / arrivalHold) * Mathf.PI) * 0.08f;
            broom.transform.localScale = heroScale * pulse;
            HoldGauge(trashGauge, startingGaugeValue);
            yield return null;
        }
        if (broom == null) yield break;
        broom.transform.localScale = heroScale;

        // Dock on the gauge's center-facing side. -90 degrees puts the handle above
        // and the broom head below, which is the requested reverse of the prior pose.
        Vector3 gaugePosition = GaugeWorldPosition(trashGauge, boardCenter);
        Vector3 dockPosition = gaugePosition + (player == 1 ? Vector3.right : Vector3.left) * 1.35f;
        Vector3 dockStart = broom.transform.position;
        Vector3 dockControl = Vector3.Lerp(dockStart, dockPosition, 0.5f) + Vector3.up * 1.2f;
        elapsed = 0f;
        const float dockDuration = 0.72f;
        while (elapsed < dockDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / dockDuration));
            broom.transform.position = QuadraticBezier(dockStart, dockControl, dockPosition, t);
            broom.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(0f, -90f, t));
            broom.transform.localScale = Vector3.Lerp(heroScale, restScale, EaseInOut(t));
            HoldGauge(trashGauge, startingGaugeValue);
            yield return null;
        }
        if (broom == null) yield break;

        broom.transform.position = dockPosition;
        broom.transform.rotation = Quaternion.Euler(0f, 0f, -90f);
        broom.transform.localScale = restScale;

        // One stroke (and one camera shake) per row being cleared. Up to the original
        // 4-row reference count, each stroke keeps the original per-row pace (so 1 row
        // is a single quick stroke, not a stretched-out 4-row sweep). Past 4 rows the
        // total is capped at the original 4-row total and split across however many
        // rows there are, so it never grows longer than that regardless of row count.
        const float referenceSweepDuration = 2.2f;
        const int referencePasses = 4;
        int sweepPasses = Mathf.Max(1, blockedRows);
        float sweepDuration = Mathf.Min(sweepPasses, referencePasses) * (referenceSweepDuration / referencePasses);
        elapsed = 0f;
        int lastPass = -1;
        while (elapsed < sweepDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / sweepDuration);
            float passProgress = t * sweepPasses;
            int currentPass = Mathf.Min(sweepPasses - 1, Mathf.FloorToInt(passProgress));
            float passT = passProgress - currentPass;
            float verticalStroke = Mathf.Lerp(1.15f, -1.15f, EaseInOut(passT));
            float sidewaysStroke = Mathf.Sin(passT * Mathf.PI) * (player == 1 ? 0.72f : -0.72f);
            broom.transform.position = dockPosition + Vector3.up * verticalStroke + Vector3.right * sidewaysStroke;
            broom.transform.rotation = Quaternion.Euler(
                0f,
                0f,
                -90f + Mathf.Sin(passT * Mathf.PI) * (player == 1 ? -16f : 16f));

            float gaugePassT = EaseOut(Mathf.Clamp01((passT - 0.12f) / 0.72f));
            float drainProgress = (currentPass + gaugePassT) / sweepPasses;
            if (trashGauge != null) trashGauge.value = Mathf.Lerp(startingGaugeValue, 0f, drainProgress);

            if (currentPass != lastPass)
            {
                lastPass = currentPass;
                CharacterSkillCameraImpact.Play(player, WitchColor, 0.72f, showBorder: false, showFlash: false);
                StartCoroutine(GlowBurst(gaugePosition, WitchColor, 2.6f, 0.24f));
            }
            yield return null;
        }

        if (trashGauge != null) trashGauge.value = 0f;
        if (broom != null)
        {
            broom.transform.position = dockPosition;
            broom.transform.rotation = Quaternion.Euler(0f, 0f, -90f);
        }
        StartCoroutine(GlowBurst(gaugePosition, WitchColor, 3.8f, 0.4f));
        yield return FlyLeftAndDestroy(broom, boardCenter, 0.85f);

        if (activeBrooms[player] == broom) activeBrooms[player] = null;
        activeRoutines[player] = null;
    }

    private GameObject CreateBroom(Vector3 position)
    {
        if (broomVisualPrefab == null) return null;
        GameObject broom = Instantiate(broomVisualPrefab, position, Quaternion.identity);
        broom.name = "WitchBroomSweep";
        Track(broom);

        SpriteRenderer renderer = broom.GetComponent<SpriteRenderer>();
        if (renderer == null || renderer.sprite == null)
        {
            Debug.LogError("[WitchSkillVFX] WitchBroomVisual has no SpriteRenderer sprite.");
            DestroyTracked(broom);
            return null;
        }

        SetBroomRenderPriority(broom, true);
        renderer.color = Color.white;
        broom.transform.localScale = Vector3.one * (BroomWorldHeight / Mathf.Max(0.01f, renderer.sprite.bounds.size.y));
        return broom;
    }

    private void TriggerCharacterEmphasis(Transform character)
    {
        if (character == null) return;
        if (emphasisRoutines.TryGetValue(character, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
            if (emphasisBaseScales.TryGetValue(character, out Vector3 resetScale)) character.localScale = resetScale;
        }
        if (!emphasisBaseScales.ContainsKey(character)) emphasisBaseScales[character] = character.localScale;
        emphasisRoutines[character] = StartCoroutine(EmphasizeCharacter(character));
    }

    private IEnumerator EmphasizeCharacter(Transform character)
    {
        if (character == null) yield break;
        Vector3 originalScale = emphasisBaseScales[character];
        GameObject glow = CreateGlow("WitchCharacterGlow", character.position, 3.4f, WitchColor, EffectSortingOrder - 1);
        SpriteRenderer glowRenderer = glow != null ? glow.GetComponent<SpriteRenderer>() : null;
        float elapsed = 0f;
        const float duration = 0.75f;
        while (character != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float envelope = Mathf.Sin(t * Mathf.PI);
            character.localScale = Vector3.LerpUnclamped(originalScale, originalScale * 1.38f, envelope);
            if (glow != null)
            {
                glow.transform.position = character.position;
                glow.transform.localScale = Vector3.one * Mathf.Lerp(2.2f, 4.4f, t);
                SetAlpha(glowRenderer, envelope * 0.72f);
            }
            yield return null;
        }
        if (character != null) character.localScale = originalScale;
        DestroyTracked(glow);
        emphasisRoutines.Remove(character);
    }

    private IEnumerator GlowBurst(Vector3 position, Color color, float maximumSize, float duration)
    {
        GameObject glow = CreateGlow("WitchSkillGlow", position, 0.15f, color, EffectSortingOrder + 8);
        if (glow == null) yield break;
        SpriteRenderer renderer = glow.GetComponent<SpriteRenderer>();
        float elapsed = 0f;
        while (glow != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            glow.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, maximumSize, EaseOut(t));
            SetAlpha(renderer, (1f - t) * color.a);
            yield return null;
        }
        DestroyTracked(glow);
    }

    private IEnumerator FlyLeftAndDestroy(GameObject target, Vector3 viewportFallback, float duration)
    {
        if (target == null) yield break;
        SpriteRenderer renderer = target.GetComponent<SpriteRenderer>();
        float startAlpha = renderer != null ? renderer.color.a : 1f;
        Vector3 startPosition = target.transform.position;
        Vector3 endPosition = ViewportWorldPosition(new Vector2(-0.35f, 0.36f), viewportFallback);
        Vector3 control = Vector3.Lerp(startPosition, endPosition, 0.5f) + Vector3.up * 1.8f;
        Vector3 startScale = target.transform.localScale;
        Quaternion startRotation = target.transform.rotation;
        Quaternion flightRotation = Quaternion.Euler(0f, 0f, 4f);
        float elapsed = 0f;
        while (target != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / duration));
            target.transform.position = QuadraticBezier(startPosition, control, endPosition, t);
            target.transform.rotation = Quaternion.Slerp(startRotation, flightRotation, EaseOut(t));
            target.transform.localScale = Vector3.Lerp(startScale, startScale * 0.72f, t);
            float fadeT = EaseOut(Mathf.Clamp01((t - 0.28f) / 0.72f));
            SetAlpha(renderer, Mathf.Lerp(startAlpha, 0f, fadeT));
            yield return null;
        }
        DestroyTracked(target);
    }

    private static void SetBroomRenderPriority(GameObject broom, bool foreground)
    {
        if (broom == null) return;
        int noPostLayer = LayerMask.NameToLayer("No Post Processing");
        int targetLayer = foreground && noPostLayer >= 0 ? noPostLayer : 0;
        SetLayerRecursively(broom.transform, targetLayer);
        SpriteRenderer[] renderers = broom.GetComponentsInChildren<SpriteRenderer>(true);
        int sortingOrder = foreground ? EffectSortingOrder : PerspectiveSortingOrder;
        for (int i = 0; i < renderers.Length; i++) renderers[i].sortingOrder = sortingOrder;
    }

    private static void SetBroomFlipX(GameObject broom, bool flipped)
    {
        if (broom == null) return;
        SpriteRenderer[] renderers = broom.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++) renderers[i].flipX = flipped;
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null) return;
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++) SetLayerRecursively(root.GetChild(i), layer);
    }

    private GameObject CreateGlow(string objectName, Vector3 position, float worldHeight, Color color, int sortingOrder)
    {
        if (glowSprite == null) return null;
        GameObject glow = new GameObject(objectName, typeof(SpriteRenderer));
        Track(glow);
        glow.transform.position = position;
        glow.transform.localScale = Vector3.one * (worldHeight / Mathf.Max(0.01f, glowSprite.bounds.size.y));
        SpriteRenderer renderer = glow.GetComponent<SpriteRenderer>();
        renderer.sprite = glowSprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return glow;
    }

    private void CreateGlowSprite()
    {
        const int size = 64;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "WitchRuntimeGlow",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center) / radius;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        glowTexture.SetPixels(pixels);
        glowTexture.Apply(false, true);
        glowSprite = Sprite.Create(glowTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        glowSprite.name = "WitchRuntimeGlowSprite";
    }

    private static Vector3 BoardCenter(int player, float yOffset)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        return new Vector3((left + right) * 0.5f, bottom + yOffset, -0.35f);
    }

    private static Vector3 GaugeWorldPosition(Slider gauge, Vector3 fallback)
    {
        if (gauge == null || Camera.main == null) return fallback;
        Canvas canvas = gauge.GetComponentInParent<Canvas>();
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, gauge.transform.position);
        float distance = Mathf.Abs(Camera.main.transform.position.z - fallback.z);
        Vector3 world = Camera.main.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, distance));
        return new Vector3(world.x, world.y, fallback.z);
    }

    private static Vector3 ViewportWorldPosition(Vector2 viewportPoint, Vector3 fallback)
    {
        if (Camera.main == null) return fallback;
        float distance = Mathf.Abs(Camera.main.transform.position.z - fallback.z);
        Vector3 world = Camera.main.ViewportToWorldPoint(new Vector3(viewportPoint.x, viewportPoint.y, distance));
        return new Vector3(world.x, world.y, fallback.z);
    }

    private static Vector3 QuadraticBezier(Vector3 start, Vector3 control, Vector3 end, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }

    private static void HoldGauge(Slider gauge, float value)
    {
        if (gauge != null) gauge.value = value;
    }

    private static void SetAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;
        Color color = renderer.color;
        color.a = Mathf.Clamp01(alpha);
        renderer.color = color;
    }

    private void Track(GameObject target)
    {
        if (target != null) liveObjects.Add(target);
    }

    private void DestroyTracked(GameObject target)
    {
        if (target == null) return;
        liveObjects.Remove(target);
        Destroy(target);
    }

    private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);
    private static float EaseInOut(float t) => t * t * (3f - 2f * t);
}
