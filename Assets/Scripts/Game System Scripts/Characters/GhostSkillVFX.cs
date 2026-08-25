using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ghost-only active-skill presentation. The ghost holds its siphon frame while
/// the caster's attack gauge is drained, carries the loaded frame across the
/// screen, then holds the siphon frame again while filling the opponent's gauge.
/// </summary>
public sealed class GhostSkillVFX : MonoBehaviour
{
    private const int EffectSortingOrder = 32740;
    private const float GhostWorldHeight = 2.9f;
    private const float HeroScale = 3.4f;
    private const float DockScale = 1.45f;
    private const float ScalePerTransferredRow = 0.055f;
    private const float OwnGridDockXOffset = 1.25f;
    private const float OpponentGridDockXOffset = -3.75f;
    private const float GridDockYOffset = 4f;
    private const float AppearDuration = 0.5f;
    private const float ApproachDuration = 0.95f;
    private const float TravelDuration = 1.0f;
    // Total time for the drain/fill phases together, split evenly across however many
    // rows are being transferred, so the whole skill takes the same time whether it
    // moves 1 row or many rows.
    private const float SiphonPhaseDuration = 0.6f;
    private const float SettleFrameDuration = 0.18f;
    private const float TauntSpinDuration = 1.15f;
    private const float DisappearDuration = 0.5f;
    private const string FrameLibraryResourcePath = "SkillVFX/Ghost/GhostSkillVFXFrames";
    private static readonly Color GhostBaseColor = Color.white;
    private static readonly Color GhostImpactColor = new Color(0.55f, 0.95f, 1f, 1f);
    private static readonly Color GhostLoadedColor = new Color(1f, 0.18f, 0.22f, 1f);

    [Header("Ghost siphon animation (0 -> 1 -> 2 -> 3)")]
    [SerializeField] private Sprite[] ghostAnimationFrames = new Sprite[4];

    private readonly Coroutine[] activeRoutines = new Coroutine[3];
    private readonly GameObject[] activeGhosts = new GameObject[3];
    private readonly List<GameObject> liveEffects = new List<GameObject>();
    private Texture2D glowTexture;
    private Sprite glowSprite;
    private bool missingFramesReported;

    private sealed class GhostVisual
    {
        public GameObject root;
        public Transform floatRoot;
        public Transform art;
        public SpriteRenderer renderer;
        public bool mirrorX;
        public int currentFrame = -1;
    }

    private void Awake()
    {
        EnsureFramesAssigned();
        CreateGlowSprite();
    }

    private void OnDestroy()
    {
        for (int player = 1; player <= 2; player++) CancelActive(player);
        for (int i = liveEffects.Count - 1; i >= 0; i--)
            if (liveEffects[i] != null) Destroy(liveEffects[i]);
        liveEffects.Clear();
        if (glowSprite != null) Destroy(glowSprite);
        if (glowTexture != null) Destroy(glowTexture);
    }

    public void PlayActive(int sourcePlayer, int rows, Animator animator, Slider sourceGauge, Slider targetGauge)
    {
        if (sourcePlayer < 1 || sourcePlayer > 2 || rows <= 0) return;
        if (!HasAllFrames())
        {
            if (!missingFramesReported)
            {
                Debug.LogError("[GhostSkillVFX] Four ghost animation sprites must be assigned in frame order.", this);
                missingFramesReported = true;
            }
            return;
        }

        CancelActive(sourcePlayer);
        if (animator != null) animator.SetTrigger("Attack");
        activeRoutines[sourcePlayer] = StartCoroutine(ActiveRoutine(sourcePlayer, rows, sourceGauge, targetGauge));
    }

    private bool HasAllFrames()
    {
        EnsureFramesAssigned();
        return FramesAreAssigned(ghostAnimationFrames);
    }

    private void EnsureFramesAssigned()
    {
        if (FramesAreAssigned(ghostAnimationFrames)) return;

        GameObject libraryPrefab = Resources.Load<GameObject>(FrameLibraryResourcePath);
        GhostSkillVFX library = libraryPrefab != null ? libraryPrefab.GetComponent<GhostSkillVFX>() : null;
        if (library == null || !FramesAreAssigned(library.ghostAnimationFrames)) return;

        ghostAnimationFrames = new Sprite[4];
        for (int i = 0; i < 4; i++) ghostAnimationFrames[i] = library.ghostAnimationFrames[i];
    }

    private static bool FramesAreAssigned(Sprite[] frames)
    {
        if (frames == null || frames.Length < 4) return false;
        for (int i = 0; i < 4; i++)
            if (frames[i] == null) return false;
        return true;
    }

    private void CancelActive(int player)
    {
        if (activeRoutines[player] != null)
        {
            StopCoroutine(activeRoutines[player]);
            activeRoutines[player] = null;
        }
        if (activeGhosts[player] != null)
        {
            Destroy(activeGhosts[player]);
            activeGhosts[player] = null;
        }
    }

    private IEnumerator ActiveRoutine(int sourcePlayer, int rows, Slider sourceGauge, Slider targetGauge)
    {
        int targetPlayer = sourcePlayer == 1 ? 2 : 1;
        float startSourceValue = sourceGauge != null ? sourceGauge.value : 0f;
        float startTargetValue = targetGauge != null ? targetGauge.value : 0f;
        float finalTargetValue = Mathf.Clamp01(startTargetValue + startSourceValue);

        Vector3 ownBoardCenter = BoardCenter(sourcePlayer, 9f);
        Vector3 screenCenter = ViewportWorldPosition(new Vector2(0.5f, 0.5f), ownBoardCenter);
        Vector3 sourceGaugePosition = GaugeWorldPosition(sourceGauge, ownBoardCenter);
        Vector3 sourceDock = OwnGridDockPosition(sourcePlayer);
        float loadedDockScale = DockScale + rows * ScalePerTransferredRow;

        GhostVisual ghost = CreateGhost(screenCenter, sourcePlayer == 1);
        if (ghost == null)
        {
            activeRoutines[sourcePlayer] = null;
            yield break;
        }
        activeGhosts[sourcePlayer] = ghost.root;
        StartCoroutine(FloatGhost(ghost));
        HoldGaugeVisuals(sourceGauge, targetGauge, startSourceValue, startTargetValue);

        // Pop into existence, large, at the exact center of the screen.
        ghost.root.transform.localScale = Vector3.one * 0.05f;
        SetRendererColor(ghost.renderer, GhostBaseColor, 0f);
        PlayPopEffects(screenCenter, 36f, 1f);
        CharacterSkillCameraImpact.Play(sourcePlayer, GhostImpactColor, 0.55f, showBorder: false, showFlash: false);

        float elapsed = 0f;
        while (elapsed < AppearDuration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / AppearDuration);
            float scale = PopInScale(t) * HeroScale;
            ghost.root.transform.localScale = Vector3.one * scale;
            SetRendererColor(ghost.renderer, GhostBaseColor, EaseOut(t));
            HoldGaugeVisuals(sourceGauge, targetGauge, startSourceValue, startTargetValue);
            yield return null;
        }
        if (ghost.root == null) yield break;
        ghost.root.transform.localScale = Vector3.one * HeroScale;
        SetRendererColor(ghost.renderer, GhostBaseColor, 1f);
        elapsed = 0f;
        while (elapsed < 0.15f)
        {
            elapsed += Time.deltaTime;
            HoldGaugeVisuals(sourceGauge, targetGauge, startSourceValue, startTargetValue);
            yield return null;
        }

        // Move to the center-facing side of the caster's attack gauge while shrinking.
        Vector3 approachStart = ghost.root.transform.position;
        Vector3 approachControl = Vector3.Lerp(approachStart, sourceDock, 0.55f) + Vector3.up * 0.65f;
        elapsed = 0f;
        while (elapsed < ApproachDuration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / ApproachDuration));
            ghost.root.transform.position = Bezier(approachStart, approachControl, sourceDock, t);
            ghost.root.transform.localScale = Vector3.one * Mathf.Lerp(HeroScale, DockScale, EaseOut(t));
            HoldGaugeVisuals(sourceGauge, targetGauge, startSourceValue, startTargetValue);
            yield return null;
        }
        if (ghost.root == null) yield break;
        ghost.root.transform.position = sourceDock;
        ghost.root.transform.localScale = Vector3.one * DockScale;

        // Drain: hold frame 2 while siphoning, then switch to the loaded frame 3.
        elapsed = 0f;
        int lastDrainedRow = 0;
        SetFrame(ghost, 2);
        // Fixed total regardless of row count: each row simply gets a thinner slice
        // of the same overall drain window, instead of the window growing with rows.
        float drainDuration = SiphonPhaseDuration;
        while (elapsed < drainDuration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / drainDuration);
            float gaugeT = EaseOut(normalized);
            float transferredRows = Mathf.Min(rows, normalized * rows);
            int drainedRows = Mathf.Min(rows, Mathf.FloorToInt(transferredRows));
            ghost.renderer.color = Color.Lerp(GhostBaseColor, GhostLoadedColor, gaugeT);
            if (sourceGauge != null) sourceGauge.value = Mathf.Lerp(startSourceValue, 0f, gaugeT);
            if (targetGauge != null) targetGauge.value = startTargetValue;
            float growingScale = DockScale + transferredRows * ScalePerTransferredRow;
            ghost.root.transform.localScale = Vector3.one * growingScale * (1f + Mathf.Sin(elapsed * 8f) * 0.035f);

            if (drainedRows > lastDrainedRow)
            {
                lastDrainedRow = drainedRows;
                CharacterSkillCameraImpact.Play(sourcePlayer, GhostLoadedColor, 0.68f, showBorder: false, showFlash: false);
                StartCoroutine(GlowBurst(sourceGaugePosition, Color.Lerp(GhostImpactColor, GhostLoadedColor, gaugeT), 2.4f, 0.25f));
            }
            yield return null;
        }
        if (sourceGauge != null) sourceGauge.value = 0f;
        if (targetGauge != null) targetGauge.value = startTargetValue;
        if (ghost.root == null) yield break;
        ghost.root.transform.localScale = Vector3.one * loadedDockScale;
        ghost.renderer.color = GhostLoadedColor;
        SetFrame(ghost, 3);

        // Carry the loaded final frame to the center-facing side of the opponent's gauge.
        Vector3 targetBoardCenter = BoardCenter(targetPlayer, 9f);
        Vector3 targetGaugePosition = GaugeWorldPosition(targetGauge, targetBoardCenter);
        Vector3 targetDock = OpponentGridDockPosition(targetPlayer);
        SetMirror(ghost, targetPlayer == 1);
        Vector3 travelStart = ghost.root.transform.position;
        Vector3 travelControl = (travelStart + targetDock) * 0.5f + Vector3.up * 3.2f;
        elapsed = 0f;
        while (elapsed < TravelDuration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / TravelDuration));
            ghost.root.transform.position = Bezier(travelStart, travelControl, targetDock, t);
            HoldGaugeVisuals(sourceGauge, targetGauge, 0f, startTargetValue);
            yield return null;
        }
        if (ghost.root == null) yield break;
        ghost.root.transform.position = targetDock;
        ghost.root.transform.localScale = Vector3.one * loadedDockScale;
        HoldGaugeVisuals(sourceGauge, targetGauge, 0f, startTargetValue);

        // Eject: hold frame 2 while releasing, then settle through frames 1 -> 0.
        elapsed = 0f;
        int lastEjectedRow = 0;
        SetFrame(ghost, 2);
        float fillDuration = SiphonPhaseDuration;
        while (elapsed < fillDuration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / fillDuration);
            float gaugeT = EaseOut(normalized);
            float transferredRows = Mathf.Min(rows, normalized * rows);
            int ejectedRows = Mathf.Min(rows, Mathf.FloorToInt(transferredRows));
            ghost.renderer.color = Color.Lerp(GhostLoadedColor, GhostBaseColor, gaugeT);
            if (sourceGauge != null) sourceGauge.value = 0f;
            if (targetGauge != null) targetGauge.value = Mathf.Lerp(startTargetValue, finalTargetValue, gaugeT);
            float shrinkingScale = loadedDockScale - transferredRows * ScalePerTransferredRow;
            ghost.root.transform.localScale = Vector3.one * shrinkingScale * (1f + Mathf.Sin(elapsed * 8f) * 0.03f);

            if (ejectedRows > lastEjectedRow)
            {
                lastEjectedRow = ejectedRows;
                Color pulseColor = Color.Lerp(GhostLoadedColor, GhostImpactColor, gaugeT);
                CharacterSkillCameraImpact.Play(targetPlayer, pulseColor, 0.68f, showBorder: false, showFlash: false);
                StartCoroutine(GlowBurst(targetGaugePosition, pulseColor, 2.4f, 0.25f));
            }
            yield return null;
        }
        if (sourceGauge != null) sourceGauge.value = 0f;
        if (targetGauge != null) targetGauge.value = finalTargetValue;
        if (ghost.root == null) yield break;
        ghost.root.transform.localScale = Vector3.one * DockScale;
        ghost.renderer.color = GhostBaseColor;
        SetFrame(ghost, 1);
        yield return HoldFinalGaugeFrame(sourceGauge, targetGauge, finalTargetValue, SettleFrameDuration);
        if (ghost.root == null) yield break;
        SetFrame(ghost, 0);
        yield return HoldFinalGaugeFrame(sourceGauge, targetGauge, finalTargetValue, SettleFrameDuration);
        if (ghost.root == null) yield break;

        // Spin and disappear right where the last gauge finished filling.
        yield return TauntSpin(ghost, sourceGauge, targetGauge, finalTargetValue, TauntSpinDuration);
        if (ghost.root == null) yield break;

        PlayPopEffects(ghost.root.transform.position, 5.4f, 0.58f);
        CharacterSkillCameraImpact.Play(targetPlayer, GhostImpactColor, 0.55f, showBorder: false, showFlash: false);
        yield return PopOutAndDestroy(ghost, DisappearDuration);

        activeGhosts[sourcePlayer] = null;
        activeRoutines[sourcePlayer] = null;
    }

    private GhostVisual CreateGhost(Vector3 position, bool mirrorX)
    {
        GameObject root = new GameObject("GhostSiphon");
        root.transform.position = position;
        SetFrontGameplayLayer(root);

        GameObject floatObject = new GameObject("FloatingPivot");
        floatObject.transform.SetParent(root.transform, false);
        SetFrontGameplayLayer(floatObject);

        GameObject artObject = new GameObject("AnimatedGhost", typeof(SpriteRenderer));
        artObject.transform.SetParent(floatObject.transform, false);
        SetFrontGameplayLayer(artObject);
        SpriteRenderer renderer = artObject.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = EffectSortingOrder;
        renderer.color = Color.white;

        GhostVisual visual = new GhostVisual
        {
            root = root,
            floatRoot = floatObject.transform,
            art = artObject.transform,
            renderer = renderer,
            mirrorX = mirrorX
        };
        SetFrame(visual, 0);
        return visual;
    }

    private IEnumerator FloatGhost(GhostVisual ghost)
    {
        float phase = Random.Range(0f, Mathf.PI * 2f);
        while (ghost != null && ghost.root != null && ghost.floatRoot != null)
        {
            float rootScale = Mathf.Max(0.05f, Mathf.Abs(ghost.root.transform.localScale.y));
            float bob = (Mathf.Sin(Time.time * 3.1f + phase) * 0.14f +
                Mathf.Sin(Time.time * 1.7f + phase * 0.6f) * 0.045f) / rootScale;
            ghost.floatRoot.localPosition = Vector3.up * bob;
            ghost.floatRoot.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Sin(Time.time * 2.25f + phase) * 2.2f);
            yield return null;
        }
    }

    private void SetFrame(GhostVisual ghost, int frameIndex)
    {
        frameIndex = Mathf.Clamp(frameIndex, 0, 3);
        if (ghost == null || ghost.renderer == null || ghost.currentFrame == frameIndex) return;

        Sprite frame = ghostAnimationFrames[frameIndex];
        ghost.renderer.sprite = frame;
        float scale = GhostWorldHeight / Mathf.Max(0.01f, frame.bounds.size.y);
        ghost.art.localScale = new Vector3(ghost.mirrorX ? -scale : scale, scale, 1f);
        ghost.art.localPosition = new Vector3(
            -frame.bounds.center.x * ghost.art.localScale.x,
            -frame.bounds.center.y * scale,
            0f);
        ghost.currentFrame = frameIndex;
    }

    private void SetMirror(GhostVisual ghost, bool mirrorX)
    {
        if (ghost == null || ghost.mirrorX == mirrorX) return;
        int frame = Mathf.Max(0, ghost.currentFrame);
        ghost.mirrorX = mirrorX;
        ghost.currentFrame = -1;
        SetFrame(ghost, frame);
    }

    private IEnumerator TauntSpin(
        GhostVisual ghost,
        Slider sourceGauge,
        Slider targetGauge,
        float finalTargetValue,
        float duration)
    {
        float elapsed = 0f;
        Vector3 startScale = ghost.root.transform.localScale;
        float direction = ghost.mirrorX ? -1f : 1f;
        while (elapsed < duration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float angle = direction * 360f * EaseInOut(t);
            float teaseBounce = 1f + Mathf.Sin(t * Mathf.PI) * 0.1f;
            ghost.root.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            ghost.root.transform.localScale = startScale * teaseBounce;
            HoldGaugeVisuals(sourceGauge, targetGauge, 0f, finalTargetValue);
            yield return null;
        }

        if (ghost.root == null) yield break;
        ghost.root.transform.localRotation = Quaternion.identity;
        ghost.root.transform.localScale = startScale;
    }

    private IEnumerator PopOutAndDestroy(GhostVisual ghost, float duration)
    {
        float elapsed = 0f;
        Vector3 startScale = ghost.root.transform.localScale;
        while (elapsed < duration && ghost.root != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scale = t < 0.34f
                ? Mathf.Lerp(1f, 1.34f, EaseOut(t / 0.34f))
                : Mathf.Lerp(1.34f, 0f, EaseInOut((t - 0.34f) / 0.66f));
            ghost.root.transform.localScale = startScale * scale;
            Color color = ghost.renderer.color;
            color.a = 1f - EaseInOut(Mathf.Clamp01((t - 0.1f) / 0.9f));
            ghost.renderer.color = color;
            yield return null;
        }
        if (ghost.root != null) Destroy(ghost.root);
    }

    private IEnumerator HoldFinalGaugeFrame(
        Slider sourceGauge,
        Slider targetGauge,
        float finalTargetValue,
        float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            HoldGaugeVisuals(sourceGauge, targetGauge, 0f, finalTargetValue);
            yield return null;
        }
    }

    private void PlayPopEffects(Vector3 position, float maximumSize, float duration)
    {
        // Birth and disappearance share the same layered burst, sized to the
        // ghost at that point in the sequence.
        StartCoroutine(PopBurst(position, GhostImpactColor, maximumSize, duration));
        StartCoroutine(GlowBurst(position, GhostImpactColor, maximumSize * 1.14f, duration * 0.9f));
    }

    private IEnumerator PopBurst(Vector3 position, Color color, float maximumSize, float duration)
    {
        GameObject core = CreateGlow("GhostPopCore", position, 0.15f, color, EffectSortingOrder + 7);
        const int moteCount = 10;
        GameObject[] motes = new GameObject[moteCount];
        Vector3[] directions = new Vector3[moteCount];
        Vector3[] moteScales = new Vector3[moteCount];
        for (int i = 0; i < moteCount; i++)
        {
            float angle = i / (float)moteCount * Mathf.PI * 2f + 0.18f;
            directions[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            motes[i] = CreateGlow("GhostPopMote", position, 0.28f + (i % 3) * 0.08f, color, EffectSortingOrder + 9);
            moteScales[i] = motes[i] != null ? motes[i].transform.localScale : Vector3.one;
        }

        SpriteRenderer coreRenderer = core != null ? core.GetComponent<SpriteRenderer>() : null;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOut(t);
            if (core != null)
            {
                core.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, maximumSize, eased);
                SetAlpha(coreRenderer, (1f - t) * color.a * 0.85f);
            }
            for (int i = 0; i < moteCount; i++)
            {
                if (motes[i] == null) continue;
                float distance = maximumSize * (0.28f + (i % 2) * 0.07f) * eased;
                motes[i].transform.position = position + directions[i] * distance;
                motes[i].transform.localScale = moteScales[i] * Mathf.Lerp(1f, 0.35f, t);
                SetAlpha(motes[i].GetComponent<SpriteRenderer>(), Mathf.Sin(t * Mathf.PI) * color.a);
            }
            yield return null;
        }

        DestroyTracked(core);
        for (int i = 0; i < moteCount; i++) DestroyTracked(motes[i]);
    }

    private IEnumerator GlowBurst(Vector3 position, Color color, float maximumSize, float duration)
    {
        GameObject glow = CreateGlow("GhostGaugePulse", position, 0.15f, color, EffectSortingOrder + 6);
        if (glow == null) yield break;
        SpriteRenderer renderer = glow.GetComponent<SpriteRenderer>();
        float elapsed = 0f;
        while (elapsed < duration && glow != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            glow.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, maximumSize, EaseOut(t));
            SetAlpha(renderer, (1f - t) * color.a * 0.7f);
            yield return null;
        }
        DestroyTracked(glow);
    }

    private GameObject CreateGlow(string objectName, Vector3 position, float worldHeight, Color color, int sortingOrder)
    {
        if (glowSprite == null) return null;
        GameObject glow = new GameObject(objectName, typeof(SpriteRenderer));
        SetFrontGameplayLayer(glow);
        liveEffects.Add(glow);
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
        if (glowSprite != null) return;
        const int size = 64;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "GhostRuntimeGlow",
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
        glowSprite.name = "GhostRuntimeGlowSprite";
    }

    private void DestroyTracked(GameObject effect)
    {
        if (effect == null) return;
        liveEffects.Remove(effect);
        Destroy(effect);
    }

    private static void SetRendererColor(SpriteRenderer renderer, Color color, float alpha)
    {
        if (renderer == null) return;
        color.a = alpha;
        renderer.color = color;
    }

    private static void SetAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;
        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }

    private static float PopInScale(float t)
    {
        return Mathf.Lerp(0.025f, 1f, EaseOut(t)) + Mathf.Sin(t * Mathf.PI) * 0.16f;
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

    private static void HoldGaugeVisuals(
        Slider sourceGauge,
        Slider targetGauge,
        float sourceValue,
        float targetValue)
    {
        if (sourceGauge != null) sourceGauge.value = sourceValue;
        if (targetGauge != null) targetGauge.value = targetValue;
    }

    // 두 보드는 하나의 연속된(미러링되지 않은) 월드 좌표계에 나란히 배치되어 있으므로, P2 쪽에서는
    // X 오프셋의 부호를 반전시켜야 P1과 대칭인 위치가 나온다(패시브 연출의 GhostCourierRoutine과 동일한
    // 부호 반전 패턴).
    private static Vector3 OwnGridDockPosition(int player)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        float offset = player == 1 ? OwnGridDockXOffset : -OwnGridDockXOffset;
        return new Vector3(left + offset, bottom + GridDockYOffset, -1f);
    }

    private static Vector3 OpponentGridDockPosition(int player)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        float offset = player == 1 ? OpponentGridDockXOffset : -OpponentGridDockXOffset;
        return new Vector3(left + offset, bottom + GridDockYOffset, -1f);
    }

    private static void SetFrontGameplayLayer(GameObject target)
    {
        if (target == null) return;
        int frontLayer = LayerMask.NameToLayer("No Post Processing");
        if (frontLayer >= 0) target.layer = frontLayer;
    }

    private static Vector3 ViewportWorldPosition(Vector2 viewport, Vector3 fallback)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            Camera[] cameras = Camera.allCameras;
            if (cameras.Length > 0) camera = cameras[0];
        }
        if (camera == null) return fallback;

        float distance = Mathf.Abs(camera.transform.position.z - fallback.z);
        Vector3 world = camera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, distance));
        return new Vector3(world.x, world.y, fallback.z);
    }

    private static Vector3 BoardCenter(int player, float yOffset)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        return new Vector3((left + right) * 0.5f, bottom + yOffset, -1f);
    }

    private static Vector3 Bezier(Vector3 start, Vector3 control, Vector3 end, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }

    private static float EaseOut(float t)
    {
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    private static float EaseInOut(float t)
    {
        return t * t * (3f - 2f * t);
    }
}
