using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime-built presentation for the Puppeteer's red-thread skill language.
/// It deliberately has no prefab dependencies so both game scenes receive the
/// effect as soon as it is attached by Puppeteer.
/// </summary>
public class PuppeteerSkillVFX : MonoBehaviour
{
    private static readonly Color ThreadRed = new Color(0.95f, 0.025f, 0.07f, 1f);
    private static readonly Color ThreadHot = new Color(1f, 0.55f, 0.6f, 1f);
    private static readonly string[] TetrominoTags = { "L", "J", "Z", "S", "T", "O", "I" };

    private readonly List<GameObject> liveObjects = new List<GameObject>();
    private Material lineMaterial;
    private Sprite controllerBarSprite;

    private sealed class BlockVisual
    {
        public Transform block;
        public SpriteRenderer[] renderers;
        public bool[] rendererEnabled;
        public GameObject ghost;
        public Vector3 source;
        public Vector3 destination;
    }

    private void Awake()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lineMaterial = new Material(shader) { name = "Puppeteer Thread (Runtime)" };
        controllerBarSprite = Resources.Load<Sprite>("Puppeteer/PuppeteerControlBar");
    }

    private void OnDestroy()
    {
        for (int i = liveObjects.Count - 1; i >= 0; i--)
            if (liveObjects[i] != null) Destroy(liveObjects[i]);
        liveObjects.Clear();
        if (lineMaterial != null) Destroy(lineMaterial);
    }

    public void PlayActive(
        int player,
        Animator character,
        Transform[] blocks,
        Vector3[] sources,
        Vector3[] destinations,
        System.Action onComplete = null)
    {
        if (blocks == null || sources == null || destinations == null || blocks.Length < 4)
        {
            onComplete?.Invoke();
            return;
        }
        StartCoroutine(ActiveRoutine(player, character, blocks, sources, destinations, onComplete));
    }

    public void PlayPassive(int player, int row, Animator character)
    {
        StartCoroutine(PassiveRoutine(player, row, character));
    }

    private IEnumerator ActiveRoutine(
        int player,
        Animator character,
        Transform[] blocks,
        Vector3[] sources,
        Vector3[] destinations,
        System.Action onComplete)
    {
        StartCoroutine(EmphasizeCharacter(character, 0.72f, true));

        float boardLeft = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float boardRight = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float boardBottomEdge = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        float boardTopEdge = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        float boardHalfWidth = (boardRight - boardLeft) * 0.5f;

        Vector3 anchor = GetControlBarAnchor(player);
        Vector3 boardCenter = new Vector3((boardLeft + boardRight) * 0.5f, (boardBottomEdge + boardTopEdge) * 0.5f, -1f);
        Vector3 characterCenter = GetCharacterCenter(character);
        SpriteRenderer controllerBar = CreateControllerBar(characterCenter);
        Vector3[] threadOrigins = GetControllerThreadOrigins(anchor);
        float boardBottom = boardBottomEdge - 0.65f;
        List<BlockVisual> visuals = new List<BlockVisual>();
        List<LineRenderer> captureThreads = new List<LineRenderer>();
        List<LineRenderer> targetThreads = new List<LineRenderer>();

        for (int i = 0; i < 4; i++)
        {
            BlockVisual visual = CreateBlockVisual(blocks[i], sources[i], destinations[i]);
            visuals.Add(visual);

            LineRenderer capture = CreateThread("Capture Thread", ThreadRed, 0.085f);
            SetCurvedThread(capture, threadOrigins[i], threadOrigins[i], 0f, i * 0.8f);
            captureThreads.Add(capture);

            LineRenderer target = CreateThread("Target Thread", ThreadHot, 0.06f);
            target.positionCount = 2;
            target.SetPosition(0, new Vector3(destinations[i].x, boardBottom, -1f));
            target.SetPosition(1, new Vector3(destinations[i].x, boardBottom, -1f));
            targetThreads.Add(target);
        }

        yield return FlyControllerBarToAnchor(controllerBar, characterCenter, boardCenter, anchor, boardHalfWidth);

        // The threads snap onto the falling piece one after another.
        float elapsed = 0f;
        const float captureDuration = 0.4f;
        while (elapsed < captureDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / captureDuration));
            for (int i = 0; i < captureThreads.Count; i++)
                SetCurvedThread(captureThreads[i], threadOrigins[i], Vector3.Lerp(threadOrigins[i], sources[i], t), t, elapsed * 24f + i);
            yield return null;
        }

        // The four cells break loose and drift together toward the middle of the grid,
        // bobbing as if held by unseen strings, before they are sewn into place below.
        Vector3[] floatAnchors = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float spread = boardHalfWidth * 0.4f;
            Vector2 offset = new Vector2(Mathf.Cos(i * Mathf.PI * 0.5f), Mathf.Sin(i * Mathf.PI * 0.5f)) * spread;
            floatAnchors[i] = boardCenter + new Vector3(offset.x, offset.y * 0.5f, 0f);
        }

        elapsed = 0f;
        const float convergeDuration = 0.4f;
        while (elapsed < convergeDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / convergeDuration));
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i].ghost == null) continue;
                Vector3 point = Vector3.Lerp(sources[i], floatAnchors[i], t);
                visuals[i].ghost.transform.position = point;
                visuals[i].ghost.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 20f + i) * 6f * (1f - t));
                SetCurvedThread(captureThreads[i], threadOrigins[i], point, 1f, elapsed * 24f + i);
            }
            yield return null;
        }

        elapsed = 0f;
        const float floatDuration = 1.3f;
        while (elapsed < floatDuration)
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i].ghost == null) continue;
                float phase = i * 1.7f;
                Vector3 bob = new Vector3(
                    Mathf.Sin(elapsed * 2.4f + phase) * 0.22f,
                    Mathf.Sin(elapsed * 3.1f + phase * 1.3f) * 0.18f,
                    0f);
                Vector3 point = floatAnchors[i] + bob;
                visuals[i].ghost.transform.position = point;
                visuals[i].ghost.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 2.6f + phase) * 9f);
                SetCurvedThread(captureThreads[i], threadOrigins[i], point, 1f, elapsed * 12f + i);
            }
            yield return null;
        }

        // The empty cells call upward from the floor before the blocks move.
        elapsed = 0f;
        const float callUpwardDuration = 0.35f;
        while (elapsed < callUpwardDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / callUpwardDuration));
            for (int i = 0; i < targetThreads.Count; i++)
            {
                Vector3 floor = new Vector3(destinations[i].x, boardBottom, -1f);
                SetCurvedThread(targetThreads[i], floor, Vector3.Lerp(floor, WithVfxZ(destinations[i]), t), t, elapsed * 18f + i);
            }
            yield return null;
        }

        // Sew the cells into the lowest empty spaces in order.
        for (int i = 0; i < visuals.Count; i++)
        {
            BlockVisual visual = visuals[i];
            Vector3 start = visual.ghost != null ? visual.ghost.transform.position : visual.source;
            Vector3 control = new Vector3((start.x + visual.destination.x) * 0.5f, Mathf.Max(start.y, visual.destination.y) + 2.2f, -1f);
            elapsed = 0f;
            const float sewDuration = 0.45f;
            while (elapsed < sewDuration)
            {
                elapsed += Time.deltaTime;
                float t = EaseInOut(Mathf.Clamp01(elapsed / sewDuration));
                Vector3 point = QuadraticBezier(start, control, WithVfxZ(visual.destination), t);
                if (visual.ghost != null)
                {
                    visual.ghost.transform.position = point;
                    float pulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.18f;
                    visual.ghost.transform.localScale = Vector3.one * pulse;
                }
                SetCurvedThread(captureThreads[i], threadOrigins[i], point, 1f, elapsed * 31f + i);
                yield return null;
            }

            RestoreBlock(visual);
            StartCoroutine(LandingPulse(visual.block));
            CharacterSkillCameraImpact.Play(player, ThreadRed, 0.75f);
            StartCoroutine(RowGlowPulse(Mathf.RoundToInt(visual.destination.y), boardLeft, boardRight));
            if (visual.ghost != null) DestroyTracked(visual.ghost);
            yield return new WaitForSeconds(0.18f);
        }

        // Resolve a completed row the moment the final sewn block becomes visible.
        onComplete?.Invoke();

        // A final knot links all filled cells and tightens once.
        Vector3[] orderedDestinations = (Vector3[])destinations.Clone();
        System.Array.Sort(orderedDestinations, (a, b) => a.x.CompareTo(b.x));
        LineRenderer knot = CreateThread("Closing Knot", ThreadHot, 0.11f);
        knot.positionCount = orderedDestinations.Length;
        for (int i = 0; i < orderedDestinations.Length; i++) knot.SetPosition(i, WithVfxZ(orderedDestinations[i]));
        if (controllerBar != null) StartCoroutine(FadeControllerBar(controllerBar, 0.4f));
        yield return FadeLines(0.4f, captureThreads, targetThreads, knot);
        for (int i = 0; i < visuals.Count; i++) RestoreBlock(visuals[i]);
    }

    private IEnumerator PassiveRoutine(int player, int row, Animator character)
    {
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        if (grid == null || row < 0 || row >= grid.GetLength(1)) yield break;

        StartCoroutine(EmphasizeCharacter(character, 0.48f, false));

        Vector3 center = new Vector3((left + right) * 0.5f, row + 0.15f, -1f);
        List<Vector3> colorSources = new List<Vector3>();
        List<Color> colors = new List<Color>();
        for (int tagIndex = 0; tagIndex < TetrominoTags.Length; tagIndex++)
        {
            for (int x = left; x <= right; x++)
            {
                Transform block = grid[x, row];
                if (block != null && block.CompareTag(TetrominoTags[tagIndex]))
                {
                    colorSources.Add(WithVfxZ(block.position));
                    colors.Add(TagColor(TetrominoTags[tagIndex]));
                    break;
                }
            }
        }
        if (colorSources.Count == 0) yield break;

        List<LineRenderer> colorThreads = new List<LineRenderer>();
        for (int i = 0; i < colorSources.Count; i++)
        {
            LineRenderer line = CreateThread("All Color Thread", colors[i], 0.12f);
            line.positionCount = 2;
            line.SetPosition(0, colorSources[i]);
            line.SetPosition(1, colorSources[i]);
            colorThreads.Add(line);
        }

        float elapsed = 0f;
        while (elapsed < 0.34f)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / 0.34f));
            for (int i = 0; i < colorThreads.Count; i++)
            {
                float stagger = Mathf.Clamp01(t * 1.25f - i * 0.035f);
                colorThreads[i].SetPosition(1, Vector3.Lerp(colorSources[i], center, stagger));
            }
            yield return null;
        }

        LineRenderer knot = CreateCircle("Seven Color Knot", center, 0.72f, ThreadHot, 0.1f, 32);
        Gradient rainbow = new Gradient();
        GradientColorKey[] keys = new GradientColorKey[colors.Count];
        for (int i = 0; i < colors.Count; i++) keys[i] = new GradientColorKey(colors[i], i / Mathf.Max(1f, colors.Count - 1f));
        rainbow.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        knot.colorGradient = rainbow;

        elapsed = 0f;
        while (elapsed < 0.24f)
        {
            elapsed += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(elapsed / 0.24f * Mathf.PI) * 0.42f;
            SetCircle(knot, center, 0.72f * pulse);
            yield return null;
        }

        // Red thread converts the rainbow knot into one clearly separate attack line.
        Vector3 opponent = new Vector3(player == 1
            ? (Player2_TetrisBlock.leftMostXAxis + Player2_TetrisBlock.width) * 0.5f
            : (Player1_TetrisBlock.leftMostXAxis + Player1_TetrisBlock.width) * 0.5f,
            Player1_TetrisBlock.bottomHeight + 1.1f, -1f);
        LineRenderer attack = CreateThread("Bonus Attack Thread", ThreadRed, 0.19f);
        attack.positionCount = 6;
        elapsed = 0f;
        while (elapsed < 0.5f)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / 0.5f));
            Vector3 head = Vector3.Lerp(center, opponent, t);
            for (int i = 0; i < attack.positionCount; i++)
            {
                float p = i / (attack.positionCount - 1f);
                Vector3 point = Vector3.Lerp(center, head, p);
                point.y += Mathf.Sin(p * Mathf.PI * 2f + elapsed * 22f) * 0.22f * (1f - t * 0.45f);
                attack.SetPosition(i, point);
            }
            yield return null;
        }

        yield return new WaitForSeconds(0.18f);
        List<LineRenderer> attackOnly = new List<LineRenderer> { attack };
        yield return FadeLines(0.22f, colorThreads, attackOnly, knot);
    }

    private IEnumerator EmphasizeCharacter(Animator character, float duration, bool strong)
    {
        if (character == null || !character.gameObject.activeInHierarchy) yield break;
        Transform root = character.transform;
        Vector3 originalScale = root.localScale;
        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        Color[] originalColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) originalColors[i] = renderers[i].color;

        Vector3 center = GetRendererCenter(renderers, root.position);
        LineRenderer outerHalo = CreateCircle("Puppeteer Spotlight", center, strong ? 2.25f : 1.7f, ThreadRed, strong ? 0.14f : 0.09f, 42);
        LineRenderer innerHalo = CreateCircle("Puppeteer Spotlight Core", center, strong ? 1.75f : 1.35f, ThreadHot, 0.055f, 42);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / duration);
            float envelope = Mathf.Sin(normalized * Mathf.PI);
            root.localScale = originalScale * (1f + envelope * (strong ? 0.14f : 0.075f));
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].color = Color.Lerp(originalColors[i], new Color(1f, 0.66f, 0.7f, originalColors[i].a), envelope * 0.62f);

            center = GetRendererCenter(renderers, root.position);
            SetCircle(outerHalo, center, (strong ? 2.25f : 1.7f) * (1f + envelope * 0.18f));
            SetCircle(innerHalo, center, (strong ? 1.75f : 1.35f) * (1f - envelope * 0.1f));
            SetLineAlpha(outerHalo, 0.2f + envelope * 0.8f);
            SetLineAlpha(innerHalo, 0.3f + envelope * 0.7f);
            yield return null;
        }

        if (root != null) root.localScale = originalScale;
        for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].color = originalColors[i];
        DestroyTracked(outerHalo.gameObject);
        DestroyTracked(innerHalo.gameObject);
    }

    private BlockVisual CreateBlockVisual(Transform block, Vector3 source, Vector3 destination)
    {
        BlockVisual result = new BlockVisual
        {
            block = block,
            source = WithVfxZ(source),
            destination = destination,
            renderers = block != null ? block.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0]
        };
        result.rendererEnabled = new bool[result.renderers.Length];

        for (int i = 0; i < result.renderers.Length; i++)
        {
            result.rendererEnabled[i] = result.renderers[i].enabled;
            result.renderers[i].enabled = false;
        }

        SpriteRenderer sourceRenderer = result.renderers.Length > 0 ? result.renderers[0] : null;
        result.ghost = new GameObject("Puppeteer Block Fragment");
        Track(result.ghost);
        result.ghost.transform.position = result.source;
        if (sourceRenderer != null)
        {
            SpriteRenderer ghostRenderer = result.ghost.AddComponent<SpriteRenderer>();
            ghostRenderer.sprite = sourceRenderer.sprite;
            ghostRenderer.color = Color.Lerp(sourceRenderer.color, ThreadHot, 0.18f);
            ghostRenderer.flipX = sourceRenderer.flipX;
            ghostRenderer.flipY = sourceRenderer.flipY;
            ghostRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
            ghostRenderer.sortingOrder = sourceRenderer.sortingOrder + 120;
            result.ghost.transform.rotation = sourceRenderer.transform.rotation;
            Vector3 scale = sourceRenderer.transform.lossyScale;
            result.ghost.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        }
        return result;
    }

    private void RestoreBlock(BlockVisual visual)
    {
        if (visual == null) return;
        for (int i = 0; i < visual.renderers.Length; i++)
            if (visual.renderers[i] != null) visual.renderers[i].enabled = visual.rendererEnabled[i];
    }

    private IEnumerator LandingPulse(Transform block)
    {
        if (block == null) yield break;
        Vector3 original = block.localScale;
        float elapsed = 0f;
        while (elapsed < 0.16f && block != null)
        {
            elapsed += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(Mathf.Clamp01(elapsed / 0.16f) * Mathf.PI) * 0.22f;
            block.localScale = original * pulse;
            yield return null;
        }
        if (block != null) block.localScale = original;
    }

    private SpriteRenderer CreateControllerBar(Vector3 position)
    {
        if (controllerBarSprite == null)
        {
            Debug.LogWarning("[PuppeteerSkillVFX] PuppeteerControlBar sprite could not be loaded.");
            return null;
        }

        GameObject go = new GameObject("Puppeteer Control Bar");
        Track(go);
        go.transform.position = position;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = controllerBarSprite;
        renderer.sortingOrder = 225;
        renderer.color = new Color(1f, 1f, 1f, 0f);

        float desiredWidth = 7.4f;
        float scale = desiredWidth / Mathf.Max(0.01f, controllerBarSprite.bounds.size.x);
        go.transform.localScale = Vector3.one * scale * 0.72f;
        return renderer;
    }

    private IEnumerator FlyControllerBarToAnchor(SpriteRenderer controllerBar, Vector3 spawnPoint, Vector3 boardCenter, Vector3 anchor, float boardHalfWidth)
    {
        if (controllerBar == null) yield break;
        Vector3 finalScale = controllerBar.transform.localScale / 0.72f;
        controllerBar.transform.position = spawnPoint;
        controllerBar.transform.localScale = finalScale * 0.35f;
        controllerBar.color = new Color(1f, 1f, 1f, 0f);

        // Pop in next to the character before setting off toward the board.
        const float popDuration = 0.22f;
        float elapsed = 0f;
        while (elapsed < popDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / popDuration));
            controllerBar.transform.localScale = Vector3.Lerp(finalScale * 0.35f, finalScale * 0.62f, t);
            controllerBar.color = new Color(1f, 1f, 1f, t * 0.9f);
            yield return null;
        }
        if (controllerBar == null) yield break;

        // Spiral twice around the caster's own board before collapsing onto the anchor.
        Vector3 startOffset = spawnPoint - boardCenter;
        startOffset.z = 0f;
        Vector3 anchorOffset = anchor - boardCenter;
        anchorOffset.z = 0f;
        float startAngle = Mathf.Atan2(startOffset.y, startOffset.x);
        float anchorAngle = Mathf.Atan2(anchorOffset.y, anchorOffset.x);
        float startRadius = Mathf.Max(startOffset.magnitude, 0.01f);
        float anchorRadius = anchorOffset.magnitude;
        float loopRadius = Mathf.Max(startRadius, boardHalfWidth + 2.2f);
        float sweep = 4f * Mathf.PI + Mathf.DeltaAngle(startAngle * Mathf.Rad2Deg, anchorAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;

        const float flightDuration = 1.5f;
        elapsed = 0f;
        while (elapsed < flightDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightDuration);
            float angle = startAngle + sweep * EaseInOut(t);
            float radiusIn = Mathf.Lerp(startRadius, loopRadius, Mathf.Clamp01(t / 0.15f));
            float radiusOut = Mathf.Clamp01((t - 0.15f) / 0.85f);
            float radius = Mathf.Lerp(radiusIn, anchorRadius, radiusOut * radiusOut);
            Vector3 point = boardCenter + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.55f, 0f);
            point.z = -1f;
            controllerBar.transform.position = point;
            controllerBar.transform.localScale = Vector3.Lerp(finalScale * 0.62f, finalScale, EaseOut(t));
            controllerBar.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.9f, 0.95f, t));
            yield return null;
        }
        if (controllerBar == null) yield break;

        // Settle exactly on the anchor with a small bounce.
        const float settleDuration = 0.3f;
        elapsed = 0f;
        while (elapsed < settleDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / settleDuration);
            float bounce = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f * (1f - t);
            controllerBar.transform.position = anchor;
            controllerBar.transform.localScale = finalScale * bounce;
            controllerBar.color = new Color(1f, 1f, 1f, 1f);
            yield return null;
        }
        if (controllerBar != null)
        {
            controllerBar.transform.position = anchor;
            controllerBar.transform.localScale = finalScale;
            controllerBar.color = new Color(1f, 1f, 1f, 1f);
        }
    }

    private IEnumerator RowGlowPulse(int row, float left, float right)
    {
        const float riseDuration = 0.08f;
        const float fadeDuration = 0.27f;
        Vector3 start = new Vector3(left - 0.6f, row + 0.15f, -1f);
        Vector3 end = new Vector3(right + 0.6f, row + 0.15f, -1f);
        LineRenderer glow = CreateThread("Row Glow", ThreadRed, 0.16f);
        glow.positionCount = 2;
        glow.SetPosition(0, start);
        glow.SetPosition(1, end);
        SetLineAlpha(glow, 0f);

        float elapsed = 0f;
        while (elapsed < riseDuration)
        {
            elapsed += Time.deltaTime;
            SetLineAlpha(glow, Mathf.Clamp01(elapsed / riseDuration));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            SetLineAlpha(glow, 1f - Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }

        if (glow != null) DestroyTracked(glow.gameObject);
    }

    private IEnumerator FadeControllerBar(SpriteRenderer controllerBar, float duration)
    {
        if (controllerBar == null) yield break;
        Color start = controllerBar.color;
        Vector3 startScale = controllerBar.transform.localScale;
        float elapsed = 0f;
        while (elapsed < duration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            controllerBar.color = new Color(start.r, start.g, start.b, Mathf.Lerp(start.a, 0f, t));
            controllerBar.transform.localScale = Vector3.Lerp(startScale, startScale * 0.92f, t);
            yield return null;
        }
        if (controllerBar != null) DestroyTracked(controllerBar.gameObject);
    }

    private LineRenderer CreateThread(string objectName, Color color, float width)
    {
        GameObject go = new GameObject(objectName);
        Track(go);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = false;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 4;
        line.numCornerVertices = 3;
        line.positionCount = 2;
        line.widthMultiplier = width;
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = 240;
        if (lineMaterial != null) line.sharedMaterial = lineMaterial;
        return line;
    }

    private LineRenderer CreateCircle(string objectName, Vector3 center, float radius, Color color, float width, int segments)
    {
        LineRenderer line = CreateThread(objectName, color, width);
        line.loop = true;
        line.positionCount = segments;
        SetCircle(line, center, radius);
        return line;
    }

    private static void SetCircle(LineRenderer line, Vector3 center, float radius)
    {
        if (line == null) return;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i / (float)line.positionCount * Mathf.PI * 2f;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
        }
    }

    private static void SetCurvedThread(LineRenderer line, Vector3 start, Vector3 end, float tension, float phase)
    {
        if (line == null) return;
        const int points = 14;
        line.positionCount = points;
        Vector3 direction = (end - start).normalized;
        Vector3 perpendicular = Vector3.Cross(direction, Vector3.forward);
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f);
            Vector3 p = Vector3.Lerp(WithVfxZ(start), WithVfxZ(end), t);
            float pinnedEnds = Mathf.Sin(t * Mathf.PI);
            float primaryWave = Mathf.Sin(t * Mathf.PI * 2.4f + phase) * 0.16f;
            float secondaryWave = Mathf.Sin(t * Mathf.PI * 5.2f - phase * 0.55f) * 0.045f;
            p += perpendicular * (primaryWave + secondaryWave) * tension * pinnedEnds;
            p += Vector3.down * (0.28f * tension * pinnedEnds);
            line.SetPosition(i, p);
        }
    }

    private IEnumerator FadeLines(float duration, List<LineRenderer> first, List<LineRenderer> second, LineRenderer extra)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / duration);
            for (int i = 0; i < first.Count; i++) SetLineAlpha(first[i], alpha);
            for (int i = 0; i < second.Count; i++) SetLineAlpha(second[i], alpha);
            SetLineAlpha(extra, alpha);
            yield return null;
        }
        for (int i = 0; i < first.Count; i++) if (first[i] != null) DestroyTracked(first[i].gameObject);
        for (int i = 0; i < second.Count; i++) if (second[i] != null) DestroyTracked(second[i].gameObject);
        if (extra != null) DestroyTracked(extra.gameObject);
    }

    private static void SetLineAlpha(LineRenderer line, float alpha)
    {
        if (line == null) return;
        Color start = line.startColor;
        Color end = line.endColor;
        start.a = alpha;
        end.a = alpha;
        line.startColor = start;
        line.endColor = end;
    }

    private static Vector3 GetControlBarAnchor(int player)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        return new Vector3((left + right) * 0.5f, top + 1f, -1f);
    }

    private static Vector3 GetCharacterCenter(Animator character)
    {
        if (character == null) return Vector3.zero;
        SpriteRenderer[] renderers = character.GetComponentsInChildren<SpriteRenderer>(true);
        return GetRendererCenter(renderers, character.transform.position);
    }

    private static Vector3[] GetControllerThreadOrigins(Vector3 anchor)
    {
        return new[]
        {
            anchor + new Vector3(-2.8f, -0.25f, 0f),
            anchor + new Vector3(-2.35f, -1.55f, 0f),
            anchor + new Vector3(2.35f, -1.55f, 0f),
            anchor + new Vector3(2.8f, -0.25f, 0f)
        };
    }

    private static Vector3 GetRendererCenter(SpriteRenderer[] renderers, Vector3 fallback)
    {
        if (renderers == null || renderers.Length == 0) return fallback;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
        return bounds.center;
    }

    private void Track(GameObject go)
    {
        if (go != null) liveObjects.Add(go);
    }

    private void DestroyTracked(GameObject go)
    {
        if (go == null) return;
        liveObjects.Remove(go);
        Destroy(go);
    }

    private static Vector3 WithVfxZ(Vector3 point)
    {
        point.z = -1f;
        return point;
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * a + 2f * inverse * t * b + t * t * c;
    }

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
    private static float EaseInOut(float t) => t * t * (3f - 2f * t);

    private static Color TagColor(string tag)
    {
        switch (tag)
        {
            case "I": return new Color(0.1f, 0.92f, 1f, 1f);
            case "J": return new Color(0.12f, 0.32f, 1f, 1f);
            case "L": return new Color(1f, 0.48f, 0.06f, 1f);
            case "O": return new Color(1f, 0.9f, 0.08f, 1f);
            case "S": return new Color(0.2f, 1f, 0.25f, 1f);
            case "Z": return new Color(1f, 0.08f, 0.12f, 1f);
            case "T": return new Color(0.72f, 0.16f, 1f, 1f);
            default: return Color.white;
        }
    }
}
