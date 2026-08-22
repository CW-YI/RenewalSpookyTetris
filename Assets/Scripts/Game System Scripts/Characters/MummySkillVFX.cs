using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mummy-only active-skill presentation. Four cloth ribbons crawl along direct
/// paths from the target board's edges, snap taut on contact, then dissolve from
/// their remote ends after the cells change to mummy-block sprites.
/// </summary>
public sealed class MummySkillVFX : MonoBehaviour
{
    // Grid backgrounds render at -1, their frame at 0, and tetromino cells at
    // 1. The ribbons share order 0 so they remain vivid above the translucent
    // grid background; their positive Z keeps the frame in front of them.
    private const int RibbonSortingOrder = 0;
    private const int RibbonPointCount = 32;
    private const int ComicIntroSortingOrder = 970;
    private const float ComicIntroDuration = 0.52f;
    private const float ApproachDuration = 1.55f;
    private const float DissolveDuration = 0.62f;
    private const float ComicIntroZ = -0.73f;
    private const float RibbonClothZ = 0.20f;
    private const float RibbonOutlineZ = 0.22f;

    private const string ExpiryWarningName = "Mummy Expiry Warning";

    private static readonly Color OutlineColor = new Color(0.015f, 0.015f, 0.02f, 1f);
    private static readonly Color ClothColor = Color.white;
    private static readonly Color ImpactColor = new Color(1f, 0.73f, 0.32f, 1f);
    private static readonly Color ExpiryWarningColor = new Color(1f, 0.68f, 0.28f, 1f);
    private static readonly int ClipRectProperty = Shader.PropertyToID("_ClipRect");

    private sealed class Ribbon
    {
        public LineRenderer outline;
        public LineRenderer cloth;
        public Vector3 start;
        public Transform target;
        public Vector3 fallbackTarget;
        public Rect clipRect;
        public float phase;
        public float delay;
    }

    private readonly List<GameObject> liveObjects = new List<GameObject>();
    [SerializeField] private Sprite[] emphasisSprites;
    private Material plainMaterial;
    private Material clothMaterial;
    private Texture2D clothTexture;

    private void Awake()
    {
        Shader ribbonShader = Shader.Find("SpookyTetris/MummyRibbonClip");
        if (ribbonShader == null) ribbonShader = Shader.Find("Sprites/Default");
        if (ribbonShader == null) return;

        plainMaterial = new Material(ribbonShader) { name = "Mummy Ribbon Plain (Runtime)" };
        clothTexture = CreateClothTexture();
        clothMaterial = new Material(ribbonShader) { name = "Mummy Ribbon Cloth (Runtime)" };
        clothMaterial.mainTexture = clothTexture;
        clothMaterial.mainTextureScale = new Vector2(0.42f, 1f);
    }

    private void OnDisable()
    {
        ClearLiveObjects();
    }

    private void OnDestroy()
    {
        ClearLiveObjects();
        if (plainMaterial != null) Destroy(plainMaterial);
        if (clothMaterial != null) Destroy(clothMaterial);
        if (clothTexture != null) Destroy(clothTexture);
    }

    public IEnumerator PlayComicIntro(int targetPlayer)
    {
        if (emphasisSprites == null || emphasisSprites.Length == 0) yield break;

        Sprite reference = null;
        for (int i = 0; i < emphasisSprites.Length; i++)
        {
            if (emphasisSprites[i] == null) continue;
            reference = emphasisSprites[i];
            break;
        }
        if (reference == null || reference.texture == null) yield break;

        List<GameObject> batch = new List<GameObject>();
        GameObject root = new GameObject("Mummy Comic Bandage Rush");
        Track(root, batch);
        int noPostLayer = LayerMask.NameToLayer("No Post Processing");
        if (noPostLayer >= 0) root.layer = noPostLayer;

        Camera effectCamera = FindEffectCamera(noPostLayer);
        Vector3 screenCenter = effectCamera != null
            ? effectCamera.transform.position
            : new Vector3(25.4f, 13.8f, 0f);
        screenCenter.z = ComicIntroZ;
        root.transform.position = screenCenter;

        float pixelsPerUnit = Mathf.Max(1f, reference.pixelsPerUnit);
        Sprite compositeSprite = Sprite.Create(
            reference.texture,
            new Rect(0f, 0f, reference.texture.width, reference.texture.height),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit,
            0,
            SpriteMeshType.FullRect);
        compositeSprite.name = "Mummy Bandage Emphasis (Runtime)";

        GameObject image = new GameObject("Mummy Bandage Emphasis", typeof(SpriteRenderer));
        image.layer = root.layer;
        image.transform.SetParent(root.transform, false);
        SpriteRenderer renderer = image.GetComponent<SpriteRenderer>();
        renderer.sprite = compositeSprite;
        renderer.color = new Color(1f, 1f, 1f, 0f);
        renderer.sortingOrder = ComicIntroSortingOrder;

        float viewportHeight = effectCamera != null && effectCamera.orthographic
            ? effectCamera.orthographicSize * 2f
            : 30f;
        float viewportWidth = effectCamera != null
            ? viewportHeight * effectCamera.aspect
            : viewportHeight * (16f / 9f);
        float imageWorldWidth = reference.texture.width / pixelsPerUnit;
        float imageWorldHeight = reference.texture.height / pixelsPerUnit;
        // Cover the entire camera so the source image's bandages enter from the
        // real screen edges, matching the authored 16:9 comic composition.
        float targetScale = Mathf.Max(viewportWidth / imageWorldWidth, viewportHeight / imageWorldHeight);
        float elapsed = 0f;
        bool impactPlayed = false;
        while (elapsed < ComicIntroDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / ComicIntroDuration);
            float rush = EaseOut(t);
            float scale = Mathf.Lerp(targetScale * 1.42f, targetScale, rush);
            root.transform.localScale = Vector3.one * scale;

            float fadeIn = Smooth(Mathf.Clamp01(t / 0.14f));
            float fadeOut = 1f - Smooth(Mathf.Clamp01((t - 0.66f) / 0.34f));
            float alpha = fadeIn * fadeOut;
            Color color = Color.white;
            color.a = alpha;
            renderer.color = color;

            if (!impactPlayed && t >= 0.56f)
            {
                impactPlayed = true;
                CharacterSkillCameraImpact.Play(
                    targetPlayer,
                    new Color(1f, 0.92f, 0.7f, 1f),
                    0.38f,
                    showBorder: false,
                    showFlash: false);
            }
            yield return null;
        }

        DestroyBatch(batch);
        Destroy(compositeSprite);
    }

    private static Camera FindEffectCamera(int noPostLayer)
    {
        Camera fallback = Camera.main;
        Camera[] cameras = Camera.allCameras;
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera candidate = cameras[i];
            if (candidate == null || !candidate.isActiveAndEnabled) continue;
            if (noPostLayer >= 0 && (candidate.cullingMask & (1 << noPostLayer)) != 0)
                return candidate;
        }
        return fallback;
    }

    public IEnumerator PlayEnsnare(
        int targetPlayer,
        Transform pieceRoot,
        IEnumerator pulseRoutine,
        System.Action onCovered)
    {
        if (pieceRoot == null || pieceRoot.childCount == 0)
        {
            onCovered?.Invoke();
            yield break;
        }

        List<GameObject> batch = new List<GameObject>();
        Transform[] cells = GetCells(pieceRoot);
        Vector3 center = GetCenter(cells, pieceRoot.position);

        float boardLeft = targetPlayer == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float boardRight = targetPlayer == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float boardBottom = targetPlayer == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        float boardTop = targetPlayer == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;

        // The yellow reference region is the exact outer boundary of the 10x20
        // playable cells: half a cell beyond the first/last cell centers.
        const float clipInset = 0f;
        Rect clipRect = Rect.MinMaxRect(
            boardLeft - 0.5f + clipInset,
            boardBottom - 0.5f + clipInset,
            boardRight + 0.5f - clipInset,
            boardTop - 0.5f - clipInset);

        Vector3[] sideSeeds =
        {
            new Vector3(clipRect.xMin, clipRect.yMax, RibbonClothZ),
            new Vector3(clipRect.xMax, clipRect.yMin, RibbonClothZ),
            new Vector3(clipRect.xMax, clipRect.yMax, RibbonClothZ),
            new Vector3(clipRect.xMin, clipRect.yMin, RibbonClothZ)
        };

        bool[] usedTargets = new bool[cells.Length];
        Ribbon[] ribbons = new Ribbon[4];
        for (int i = 0; i < ribbons.Length; i++)
        {
            Transform target = FindClosestUnusedCell(sideSeeds[i], cells, usedTargets);
            Vector3 targetPosition = target != null ? target.position : center;
            Vector3 start = CreateExtendedRibbonStart(i, targetPosition, clipRect);
            ribbons[i] = CreateRibbon(i, start, target, center, clipRect, i * 0.075f, batch);
        }

        float elapsed = 0f;
        while (elapsed < ApproachDuration)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / ApproachDuration);
            for (int i = 0; i < ribbons.Length; i++)
            {
                Ribbon ribbon = ribbons[i];
                float progress = EaseOut(Mathf.Clamp01((normalized - ribbon.delay) / (1f - ribbon.delay)));
                UpdateRibbon(ribbon, progress, elapsed, true);
            }
            yield return null;
        }

        // Contact: remove every wave offset and keep the four strips pulled taut
        // while the captured block performs its scale pulse.
        for (int i = 0; i < ribbons.Length; i++) UpdateRibbon(ribbons[i], 1f, elapsed, false);
        CharacterSkillCameraImpact.Play(targetPlayer, ImpactColor, 0.76f, showBorder: false, showFlash: false);
        if (pulseRoutine != null) yield return pulseRoutine;

        onCovered?.Invoke();
        elapsed = 0f;
        while (elapsed < DissolveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / DissolveDuration);

            for (int i = 0; i < ribbons.Length; i++)
            {
                UpdateRibbon(ribbons[i], 1f, 0f, false);
                SetRibbonTailDissolve(ribbons[i], t);
            }
            yield return null;
        }

        DestroyBatch(batch);
    }

    private Ribbon CreateRibbon(
        int index,
        Vector3 start,
        Transform target,
        Vector3 fallbackTarget,
        Rect clipRect,
        float delay,
        List<GameObject> batch)
    {
        Ribbon ribbon = new Ribbon
        {
            start = start,
            target = target,
            fallbackTarget = fallbackTarget,
            clipRect = clipRect,
            delay = delay,
            phase = index * 1.73f
        };

        ribbon.outline = CreateLine($"Mummy Ribbon {index + 1} Outline", 0.80f, OutlineColor, plainMaterial, RibbonSortingOrder, batch);
        ribbon.cloth = CreateLine($"Mummy Ribbon {index + 1} Cloth", 0.64f, ClothColor, clothMaterial, RibbonSortingOrder, batch);
        ApplyClipRect(ribbon.outline, clipRect);
        ApplyClipRect(ribbon.cloth, clipRect);
        return ribbon;
    }

    private LineRenderer CreateLine(
        string objectName,
        float width,
        Color color,
        Material material,
        int sortingOrder,
        List<GameObject> batch)
    {
        GameObject go = new GameObject(objectName);
        Track(go, batch);
        int defaultLayer = LayerMask.NameToLayer("Default");
        if (defaultLayer >= 0) go.layer = defaultLayer;

        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = false;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Tile;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.positionCount = RibbonPointCount;
        line.widthMultiplier = width;
        line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = sortingOrder;
        if (material != null) line.sharedMaterial = material;
        return line;
    }

    private static void ApplyClipRect(LineRenderer line, Rect clipRect)
    {
        if (line == null) return;
        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        properties.SetVector(ClipRectProperty,
            new Vector4(clipRect.xMin, clipRect.yMin, clipRect.xMax, clipRect.yMax));
        line.SetPropertyBlock(properties);
    }

    private void UpdateRibbon(Ribbon ribbon, float progress, float elapsed, bool wriggle)
    {
        if (ribbon == null) return;
        Vector3 end = ribbon.target != null ? ribbon.target.position : ribbon.fallbackTarget;
        end.z = RibbonClothZ;
        Vector3 start = ribbon.start;
        Vector3 direction = (end - start).normalized;
        Vector3 perpendicular = Vector3.Cross(direction, Vector3.forward);
        float entry = GetClipEntry(start, end, ribbon.clipRect);
        float head = Mathf.Max(0.001f, progress);

        bool visible = head > entry;
        if (ribbon.outline != null) ribbon.outline.enabled = visible;
        if (ribbon.cloth != null) ribbon.cloth.enabled = visible;
        if (!visible) return;

        Vector3[] clothPoints = new Vector3[RibbonPointCount];
        Vector3[] outlinePoints = new Vector3[RibbonPointCount];
        for (int i = 0; i < clothPoints.Length; i++)
        {
            float local = i / (clothPoints.Length - 1f);
            float pathPosition = Mathf.Lerp(entry, head, local);
            Vector3 point = Vector3.Lerp(start, end, pathPosition);
            if (wriggle)
            {
                // The baseline remains one direct (possibly diagonal) path. The
                // temporary perpendicular offset supplies the snake-like motion.
                float pinned = Mathf.Sin(local * Mathf.PI);
                float wave = Mathf.Sin(pathPosition * Mathf.PI * 5f + elapsed * 4.6f + ribbon.phase) * 0.17f;
                point += perpendicular * wave * pinned;
            }
            point.z = RibbonClothZ;
            clothPoints[i] = point;
            point.z = RibbonOutlineZ;
            outlinePoints[i] = point;
        }

        ribbon.outline?.SetPositions(outlinePoints);
        ribbon.cloth?.SetPositions(clothPoints);
    }

    private static float GetClipEntry(Vector3 start, Vector3 end, Rect clipRect)
    {
        Vector3 delta = end - start;
        float entry = 0f;
        if (start.x < clipRect.xMin && Mathf.Abs(delta.x) > 0.001f)
            entry = Mathf.Max(entry, (clipRect.xMin - start.x) / delta.x);
        if (start.x > clipRect.xMax && Mathf.Abs(delta.x) > 0.001f)
            entry = Mathf.Max(entry, (clipRect.xMax - start.x) / delta.x);
        if (start.y < clipRect.yMin && Mathf.Abs(delta.y) > 0.001f)
            entry = Mathf.Max(entry, (clipRect.yMin - start.y) / delta.y);
        if (start.y > clipRect.yMax && Mathf.Abs(delta.y) > 0.001f)
            entry = Mathf.Max(entry, (clipRect.yMax - start.y) / delta.y);
        return Mathf.Clamp01(entry);
    }

    private static Vector3 CreateExtendedRibbonStart(int side, Vector3 target, Rect clipRect)
    {
        const float minimumVisibleLength = 7.25f;
        const float outsideExtension = 3.25f;
        Vector3 anchor;

        if (side <= 1)
        {
            float x = side == 0 ? clipRect.xMin : clipRect.xMax;
            float horizontal = Mathf.Abs(target.x - x);
            float verticalOffset = Mathf.Sqrt(Mathf.Max(0f,
                minimumVisibleLength * minimumVisibleLength - horizontal * horizontal));
            float y = ChooseFartherCoordinate(
                target.y,
                verticalOffset,
                clipRect.yMin,
                clipRect.yMax,
                side == 0);
            anchor = new Vector3(x, y, RibbonClothZ);
        }
        else
        {
            float y = side == 2 ? clipRect.yMax : clipRect.yMin;
            float vertical = Mathf.Abs(target.y - y);
            float horizontalOffset = Mathf.Sqrt(Mathf.Max(0f,
                minimumVisibleLength * minimumVisibleLength - vertical * vertical));
            float x = ChooseFartherCoordinate(
                target.x,
                horizontalOffset,
                clipRect.xMin,
                clipRect.xMax,
                side == 2);
            anchor = new Vector3(x, y, RibbonClothZ);
        }

        Vector3 outward = (anchor - target).normalized;
        if (outward.sqrMagnitude < 0.001f)
            outward = side == 0 ? Vector3.left
                : side == 1 ? Vector3.right
                : side == 2 ? Vector3.up
                : Vector3.down;
        return anchor + outward * outsideExtension;
    }

    private static float ChooseFartherCoordinate(
        float origin,
        float offset,
        float minimum,
        float maximum,
        bool preferPositive)
    {
        float positive = Mathf.Clamp(origin + offset, minimum, maximum);
        float negative = Mathf.Clamp(origin - offset, minimum, maximum);
        float positiveDistance = Mathf.Abs(positive - origin);
        float negativeDistance = Mathf.Abs(negative - origin);
        if (Mathf.Approximately(positiveDistance, negativeDistance))
            return preferPositive ? positive : negative;
        return positiveDistance > negativeDistance ? positive : negative;
    }

    private static Transform FindClosestUnusedCell(Vector3 start, Transform[] cells, bool[] used)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < cells.Length; i++)
        {
            if (used[i] || cells[i] == null) continue;
            float distance = (cells[i].position - start).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = i;
        }

        if (best < 0) return cells.Length > 0 ? cells[0] : null;
        used[best] = true;
        return cells[best];
    }

    private static Transform[] GetCells(Transform pieceRoot)
    {
        int count = Mathf.Min(4, pieceRoot.childCount);
        Transform[] cells = new Transform[count];
        for (int i = 0; i < count; i++) cells[i] = pieceRoot.GetChild(i);
        return cells;
    }

    private static Vector3 GetCenter(Transform[] cells, Vector3 fallback)
    {
        if (cells == null || cells.Length == 0) return fallback;
        Vector3 center = Vector3.zero;
        int count = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == null) continue;
            center += cells[i].position;
            count++;
        }
        return count > 0 ? center / count : fallback;
    }

    private static float EaseOut(float t)
    {
        float inverse = 1f - Mathf.Clamp01(t);
        return 1f - inverse * inverse * inverse;
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static void SetRibbonTailDissolve(Ribbon ribbon, float progress)
    {
        if (ribbon == null) return;
        SetLineTailDissolve(ribbon.outline, OutlineColor, progress);
        SetLineTailDissolve(ribbon.cloth, ClothColor, progress);
    }

    private static void SetLineTailDissolve(LineRenderer line, Color baseColor, float progress)
    {
        if (line == null) return;

        float cutoff = Smooth(progress);
        Gradient gradient = new Gradient();
        GradientColorKey[] colors =
        {
            new GradientColorKey(baseColor, 0f),
            new GradientColorKey(baseColor, 1f)
        };

        if (cutoff >= 1f)
        {
            gradient.SetKeys(colors, new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        }
        else
        {
            const float feather = 0.12f;
            float featherEnd = Mathf.Min(1f, cutoff + feather);
            float endAlpha = baseColor.a * Mathf.Clamp01((1f - cutoff) / feather);
            gradient.SetKeys(colors, new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0f, cutoff),
                new GradientAlphaKey(featherEnd < 1f ? baseColor.a : endAlpha, featherEnd),
                new GradientAlphaKey(featherEnd < 1f ? baseColor.a : endAlpha, 1f)
            });
        }
        line.colorGradient = gradient;
    }

    public void PlayExpiryWarning(Transform[] cells)
    {
        if (cells == null) return;
        for (int i = 0; i < cells.Length; i++)
        {
            Transform cell = cells[i];
            if (cell == null) continue;

            SpriteRenderer source = cell.GetComponent<SpriteRenderer>();
            if (source == null) source = cell.GetComponentInChildren<SpriteRenderer>(true);
            if (source == null || source.sprite == null || source.transform.Find(ExpiryWarningName) != null) continue;

            GameObject warning = new GameObject(ExpiryWarningName, typeof(SpriteRenderer));
            liveObjects.Add(warning);
            warning.layer = source.gameObject.layer;
            warning.transform.SetParent(source.transform, false);

            SpriteRenderer overlay = warning.GetComponent<SpriteRenderer>();
            overlay.sprite = source.sprite;
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
            overlay.drawMode = source.drawMode;
            overlay.size = source.size;
            overlay.maskInteraction = source.maskInteraction;
            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + 1;
            if (source.sharedMaterial != null) overlay.sharedMaterial = source.sharedMaterial;

            StartCoroutine(ExpiryWarningRoutine(cell, warning, overlay));
        }
    }

    private IEnumerator ExpiryWarningRoutine(
        Transform cell,
        GameObject warning,
        SpriteRenderer overlay)
    {
        while (cell != null && warning != null && overlay != null)
        {
            // Every cell uses the same global phase: the whole tetromino gives
            // one calm warning blink instead of a staggered siren chase.
            float pulse = 0.5f + Mathf.Sin(Time.time * Mathf.PI * 3f) * 0.5f;
            Color color = ExpiryWarningColor;
            color.a = Mathf.Lerp(0.02f, 0.42f, pulse);
            overlay.color = color;
            yield return null;
        }

        liveObjects.Remove(warning);
        if (warning != null) Destroy(warning);
    }

    private static Texture2D CreateClothTexture()
    {
        const int width = 64;
        const int height = 16;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Mummy Ribbon Cloth (Runtime)",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float lengthwiseFiber = Mathf.Sin(x * 0.54f + y * 1.18f) * 0.045f;
                float crossFiber = Mathf.Sin(x * 0.19f - y * 0.92f) * 0.028f;
                float diagonalFold = Mathf.Abs(Mathf.Sin((x - y * 2.15f) * 0.19f));
                bool crease = ((x + y * 3) % 18) < 3;
                float shade = 0.99f + lengthwiseFiber + crossFiber
                    - (1f - diagonalFold) * 0.13f
                    - (crease ? 0.12f : 0f);
                shade = Mathf.Clamp(shade, 0.72f, 1f);
                texture.SetPixel(x, y, new Color(shade, shade, shade, 1f));
            }
        }
        texture.Apply(false, true);
        return texture;
    }

    private void Track(GameObject target, List<GameObject> batch)
    {
        if (target == null) return;
        liveObjects.Add(target);
        batch.Add(target);
    }

    private void DestroyBatch(List<GameObject> batch)
    {
        if (batch == null) return;
        for (int i = batch.Count - 1; i >= 0; i--)
        {
            GameObject target = batch[i];
            if (target == null) continue;
            liveObjects.Remove(target);
            Destroy(target);
        }
        batch.Clear();
    }

    private void ClearLiveObjects()
    {
        for (int i = liveObjects.Count - 1; i >= 0; i--)
            if (liveObjects[i] != null) Destroy(liveObjects[i]);
        liveObjects.Clear();
    }
}
