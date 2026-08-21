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

        // "마리오네트 막대" 텍스처는 여러 스프라이트로 슬라이스되어 있고(원본 아트 + 자잘한 부산물
        // 조각들), 실제로 쓸 막대 그림은 그중 가장 큰 스프라이트이므로 면적 기준으로 골라낸다.
        Sprite[] barSprites = Resources.LoadAll<Sprite>("Puppeteer/마리오네트 막대");
        if (barSprites != null && barSprites.Length > 0)
        {
            controllerBarSprite = barSprites[0];
            for (int i = 1; i < barSprites.Length; i++)
            {
                if (barSprites[i].rect.width * barSprites[i].rect.height > controllerBarSprite.rect.width * controllerBarSprite.rect.height)
                    controllerBarSprite = barSprites[i];
            }
        }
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
        System.Func<IEnumerator> onComplete = null,
        System.Action onFinished = null)
    {
        if (blocks == null || sources == null || destinations == null || blocks.Length < 4)
        {
            if (onComplete != null) StartCoroutine(onComplete());
            onFinished?.Invoke();
            return;
        }
        StartCoroutine(ActiveRoutine(player, character, blocks, sources, destinations, onComplete, onFinished));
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
        System.Func<IEnumerator> onComplete,
        System.Action onFinished)
    {
        StartCoroutine(EmphasizeCharacter(character, 0.72f, true));

        // 캐릭터 쪽에서 날아와 보드를 두 바퀴 도는 이전 연출은 액션과 무관하게 늘어지기만 해서,
        // 이동 없이 그리드 위(anchor)에 곧바로 크게 팝인시켜 시선을 확 붙잡는 방식으로 바꿨다.
        Vector3 anchor = GetControlBarAnchor(player);
        Vector3 restScale = GetControllerBarRestScale();
        SpriteRenderer controllerBar = CreateControllerBar(anchor);
        List<BlockVisual> visuals = new List<BlockVisual>();
        for (int i = 0; i < 4; i++) visuals.Add(CreateBlockVisual(blocks[i], sources[i], destinations[i]));

        // 실이 항상 막대의 "현재" 모서리 위치를 따라가도록, 고정된 anchor 대신 막대의 실시간
        // 위치(부유 효과로 계속 움직임)를 기준으로 매번 다시 계산한다.
        Vector3[] CurrentThreadOrigins() => GetControllerThreadOrigins(controllerBar != null ? controllerBar.transform.position : anchor);

        yield return PopControllerBarIn(controllerBar, restScale);

        // 정적으로 멈춰있지 않도록, 막대가 자리를 잡은 뒤부터는 은은하게 둥둥 떠다니는 부유 효과를 준다.
        Coroutine bobRoutine = StartCoroutine(BobControllerBar(controllerBar, anchor));

        // 실은 막대가 실제로 나타난 뒤에 만든다. 미리 만들어두면 막대가 팝인하기 전에도
        // 길이 0짜리 실이 anchor 자리에 점처럼 찍혀 보이는 문제가 있었다.
        List<LineRenderer> captureThreads = new List<LineRenderer>();
        Vector3[] threadOrigins = CurrentThreadOrigins();
        for (int i = 0; i < 4; i++)
        {
            // 빨간 실은 마리오네트 막대와 연결된 것만 존재해야 하므로, 잡고 있는 블록으로 이어지는
            // Capture Thread만 만든다. 테트리스 블록(order 1)과 막대(order 900)보다 뒤에서 그려지도록
            // sortingOrder를 낮게 준다.
            LineRenderer capture = CreateThread("Capture Thread", ThreadRed, 0.11f, 0);
            SetCurvedThread(capture, threadOrigins[i], threadOrigins[i], 0f, i * 0.8f);
            captureThreads.Add(capture);
        }

        // 실이 낚아채듯 짧게 조각에 달라붙는다 (예전보다 훨씬 짧게 스냅). 현재 블록과 연결될 때도
        // 굴곡 없이 직선으로 이어지도록 tension을 낮게 고정한다.
        float elapsed = 0f;
        const float captureDuration = 0.16f;
        while (elapsed < captureDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / captureDuration));
            threadOrigins = CurrentThreadOrigins();
            for (int i = 0; i < captureThreads.Count; i++)
                SetCurvedThread(captureThreads[i], threadOrigins[i], Vector3.Lerp(threadOrigins[i], sources[i], t), 0.12f, elapsed * 24f + i);
            yield return null;
        }

        // 중간에 보드 중앙으로 모여 떠다니는 단계 없이, 원래 있던 자리에서 목표 칸으로 곧장 꽂는다.
        for (int i = 0; i < visuals.Count; i++)
        {
            BlockVisual visual = visuals[i];
            Vector3 start = visual.ghost != null ? visual.ghost.transform.position : visual.source;
            Vector3 control = new Vector3((start.x + visual.destination.x) * 0.5f, Mathf.Max(start.y, visual.destination.y) + 1.6f, -1f);
            elapsed = 0f;
            const float sewDuration = 0.3f;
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
                // 블록을 꽂는 순간에는 실이 살랑거리며 물결치는 대신 팽팽한 직선에 가깝게 보이도록
                // tension을 크게 낮춘다(구불거리는 굴곡이 적어짐).
                Vector3 liveOrigin = controllerBar != null ? GetControllerThreadOrigins(controllerBar.transform.position)[i] : threadOrigins[i];
                SetCurvedThread(captureThreads[i], liveOrigin, point, 0.12f, elapsed * 31f + i);
                yield return null;
            }

            RestoreBlock(visual);
            StartCoroutine(LandingPulse(visual.block));
            // 카메라 흔들림/화면 플래시는 유지하되, 화면 테두리에 빨갛게 뜨는 보더 액센트는 끈다.
            CharacterSkillCameraImpact.Play(player, ThreadRed, 0.75f, showBorder: false);
            if (visual.ghost != null) DestroyTracked(visual.ghost);
            yield return new WaitForSeconds(0.12f);
        }

        // Resolve a completed row the moment the final sewn block becomes visible, animating the
        // cleared cells left-to-right just like a normal line clear instead of popping instantly.
        if (onComplete != null) yield return StartCoroutine(onComplete());

        if (bobRoutine != null) StopCoroutine(bobRoutine);

        // 실이 완전히 사라진 뒤에야 막대가 투명해지기 시작하도록 순서대로 재생한다(동시에 재생하지 않음).
        yield return FadeLines(0.4f, captureThreads, new List<LineRenderer>(), null);
        if (controllerBar != null) yield return FadeControllerBar(controllerBar, 0.4f);
        for (int i = 0; i < visuals.Count; i++) RestoreBlock(visuals[i]);
        onFinished?.Invoke();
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
        go.transform.localScale = Vector3.zero;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = controllerBarSprite;
        // 다른 스킬 이펙트(최대 EffectSortingOrder+8=858)보다도 앞에 나오도록 항상 제일 앞 레이어로 그린다.
        renderer.sortingOrder = 900;
        renderer.color = new Color(1f, 1f, 1f, 0f);
        return renderer;
    }

    private Vector3 GetControllerBarRestScale()
    {
        if (controllerBarSprite == null) return Vector3.one;
        float scale = ControllerBarWidth / Mathf.Max(0.01f, controllerBarSprite.bounds.size.x) * RestScaleBoost;
        return Vector3.one * scale;
    }

    // 이동 없이 그리드 위 자리에서 곧바로 등장한다. 목표 크기를 살짝 넘겼다가 안착하는
    // 오버슈트(EaseOutBack)를 써서, 등장하는 그 순간 시선을 확 붙잡도록 만든다.
    private IEnumerator PopControllerBarIn(SpriteRenderer controllerBar, Vector3 restScale)
    {
        if (controllerBar == null) yield break;
        controllerBar.transform.localScale = Vector3.zero;
        controllerBar.color = new Color(1f, 1f, 1f, 0f);

        const float popDuration = 0.32f;
        float elapsed = 0f;
        while (elapsed < popDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / popDuration);
            controllerBar.transform.localScale = restScale * EaseOutBack(t);
            controllerBar.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 1.8f));
            yield return null;
        }
        if (controllerBar != null)
        {
            controllerBar.transform.localScale = restScale;
            controllerBar.color = Color.white;
        }
    }

    private const float BobAmplitude = 0.16f;
    private const float BobSpeed = 1.8f;
    private const float BobTiltDegrees = 2.2f;

    // 막대가 자리를 잡은 뒤 완전히 멈춰 정적으로 보이지 않도록, 위아래/좌우로 은은하게 둥둥 뜨며
    // 살짝 기울어지는 부유 효과를 계속 재생한다. 실은 이 위치를 실시간으로 따라간다.
    private IEnumerator BobControllerBar(SpriteRenderer controllerBar, Vector3 anchor)
    {
        if (controllerBar == null) yield break;
        float seed = Random.Range(0f, 100f);
        while (controllerBar != null)
        {
            float time = Time.time;
            float bobY = Mathf.Sin(time * BobSpeed + seed) * BobAmplitude;
            float bobX = Mathf.Sin(time * BobSpeed * 0.6f + seed * 1.7f) * BobAmplitude * 0.35f;
            float tilt = Mathf.Sin(time * BobSpeed * 0.8f + seed * 0.5f) * BobTiltDegrees;
            controllerBar.transform.position = anchor + new Vector3(bobX, bobY, 0f);
            controllerBar.transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            yield return null;
        }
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

    private LineRenderer CreateThread(string objectName, Color color, float width, int sortingOrder = 240)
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
        line.sortingOrder = sortingOrder;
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
        // 보드 위쪽(top+1)은 스킬 게이지 UI(Canvas)가 항상 스프라이트보다 앞에 그려져서 막대가
        // 그 뒤로 가려 보였다. UI와 안 겹치도록 앵커를 보드 안쪽으로 내려서 그리드 위에 놓는다.
        return new Vector3((left + right) * 0.5f, top - 2.5f, -1f);
    }

    // 막대 그림은 완만한 X자로 교차된 두 개의 나무 막대라, 실제 그림 상 네 끝(좌상/우상/우하/좌하)은
    // 가로로 넓고 세로로는 상대적으로 좁게 퍼져 있다. 가운데에 몰려 보이지 않도록 실제 끝 쪽에
    // 가깝게 위치시킨다.
    private const float ThreadOriginHalfWidth = 3.4f;
    private const float ThreadOriginHalfHeight = 1.35f;

    private Vector3[] GetControllerThreadOrigins(Vector3 anchor)
    {
        return new[]
        {
            anchor + new Vector3(-ThreadOriginHalfWidth, ThreadOriginHalfHeight, 0f),
            anchor + new Vector3(ThreadOriginHalfWidth, ThreadOriginHalfHeight, 0f),
            anchor + new Vector3(ThreadOriginHalfWidth, -ThreadOriginHalfHeight, 0f),
            anchor + new Vector3(-ThreadOriginHalfWidth, -ThreadOriginHalfHeight, 0f)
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

    // 목표값을 살짝 지나쳤다가 되돌아오는 오버슈트 이징. 막대가 팝인할 때 "확 커지는" 임팩트를 준다.
    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    // 막대가 anchor에 등장한 뒤 평소보다 눈에 띄게 크게 유지해서 스킬 발동 중임을 한눈에 보여준다.
    private const float RestScaleBoost = 1.18f;

    private const float ControllerBarWidth = 10f;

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
