using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime-built presentation for the Puppeteer's red-thread skill language.
/// The threads/ghost fragments are still built at runtime, but the marionette bar itself
/// is a prefab (Resources/Puppeteer/PuppeteerControlBar) with 4 child "ThreadAnchor_*"
/// transforms hand-placed in the editor - the thread endpoints just read those transforms'
/// live world position, so they always match the bar art and follow its rotation/scale.
/// </summary>
public class PuppeteerSkillVFX : MonoBehaviour
{
    private static readonly Color ThreadRed = new Color(0.95f, 0.025f, 0.07f, 1f);
    private static readonly Color ThreadHot = new Color(1f, 0.55f, 0.6f, 1f);
    private static readonly string[] TetrominoTags = { "L", "J", "Z", "S", "T", "O", "I" };

    private readonly List<GameObject> liveObjects = new List<GameObject>();
    private Material lineMaterial;
    private GameObject controllerBarPrefab;

    // 매치 재시작 등으로 ActiveRoutine 코루틴이 끝까지 못 돌고 중간에 끊기면(정상적인 페이드아웃/
    // Destroy 없이) 그때 만든 실/막대/조각이 영원히 씬에 남아서, 다음 발동 때 새 연출과 겹쳐
    // "실이 두 겹으로 보이는" 문제가 있었다. 그래서 새 액티브를 시작하기 전에 직전 것을 확실히
    // 취소하고 그때 만든 오브젝트를 전부 치운다.
    private Coroutine activeRoutineHandle;
    private List<GameObject> activeBatch;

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

        controllerBarPrefab = Resources.Load<GameObject>("Puppeteer/PuppeteerControlBar");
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
        System.Action onFinished = null,
        System.Action<int> onBlockRevealed = null)
    {
        CancelActiveRoutine();

        if (blocks == null || sources == null || destinations == null || blocks.Length < 4)
        {
            if (onComplete != null) StartCoroutine(onComplete());
            onFinished?.Invoke();
            return;
        }
        activeBatch = new List<GameObject>();
        activeRoutineHandle = StartCoroutine(ActiveRoutine(player, character, blocks, sources, destinations, onComplete, onFinished, onBlockRevealed, activeBatch));
    }

    // 이전 액티브 연출이 아직 안 끝났으면(코루틴이 중간에 끊긴 채로 남아있으면) 강제로 멈추고
    // 그 연출이 만든 실/막대/조각을 전부 파괴한다. 새 연출은 항상 깨끗한 상태에서 시작한다.
    private void CancelActiveRoutine()
    {
        if (activeRoutineHandle != null)
        {
            StopCoroutine(activeRoutineHandle);
            activeRoutineHandle = null;
        }
        if (activeBatch != null)
        {
            for (int i = activeBatch.Count - 1; i >= 0; i--)
                if (activeBatch[i] != null) DestroyTracked(activeBatch[i]);
            activeBatch = null;
        }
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
        System.Action onFinished,
        System.Action<int> onBlockRevealed,
        List<GameObject> batch)
    {
        StartCoroutine(EmphasizeCharacter(character, 0.72f, true));

        float boardLeft = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float boardRight = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float boardBottomEdge = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        float boardTopEdge = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        Vector3 boardCenter = new Vector3((boardLeft + boardRight) * 0.5f, (boardBottomEdge + boardTopEdge) * 0.5f, -1f);

        // 위쪽에서 실 두 가닥에 매달려 있다가 한쪽이 끊어져 기울고, 마저 끊어지며 반대로
        // 기울어 그리드 중간까지 떨어져 내려온다. 그런 다음 그리드 위 작업 위치(anchor)로
        // 빠르게 축소 이동한다.
        Vector3 anchor = GetControlBarAnchor(player);
        Vector3 restScale = GetControllerBarRestScale();
        SpriteRenderer controllerBar = CreateControllerBar(boardCenter);
        if (controllerBar != null) batch.Add(controllerBar.gameObject);
        // 프리팹 자식으로 미리 배치해 둔 4개의 실 연결 지점. 자식 Transform이라 막대가 부유하며
        // 움직이거나 회전/크기가 바뀌어도 .position을 읽기만 하면 항상 정확히 따라온다.
        Transform[] threadAnchors = GetThreadAnchors(controllerBar);
        List<BlockVisual> visuals = new List<BlockVisual>();
        for (int i = 0; i < 4; i++)
        {
            BlockVisual visual = CreateBlockVisual(blocks[i], sources[i], destinations[i]);
            visuals.Add(visual);
            if (visual.ghost != null) batch.Add(visual.ghost);
        }

        Vector3[] CurrentThreadOrigins() => GetThreadOriginPositions(threadAnchors, anchor);

        yield return IntroControllerBar(controllerBar, boardCenter, restScale, anchor, boardTopEdge);

        // 정적으로 멈춰있지 않도록, 막대가 자리를 잡은 뒤부터는 은은하게 둥둥 떠다니는 부유 효과를 준다.
        Coroutine bobRoutine = StartCoroutine(BobControllerBar(controllerBar, anchor));

        // 실은 막대가 실제로 나타난 뒤에 만든다. 미리 만들어두면 막대가 팝인하기 전에도
        // 길이 0짜리 실이 anchor 자리에 점처럼 찍혀 보이는 문제가 있었다.
        List<LineRenderer> captureThreads = new List<LineRenderer>();
        Vector3[] threadOrigins = CurrentThreadOrigins();
        for (int i = 0; i < 4; i++)
        {
            // 빨간 실은 마리오네트 막대와 연결된 것만 존재해야 하므로, 잡고 있는 블록으로 이어지는
            // Capture Thread만 만든다. 테트리스 블록도 실과 같은 "No Post Processing" 레이어에서
            // 그려지므로(같은 카메라 패스) sortingOrder로 직접 비교된다 - 블록 프리팹의 sortingOrder
            // 가 1이라, 실은 그보다 확실히 낮게(-1) 줘서 블록 뒤로 지나가게 하고, 막대(order 900)
            // 보다는 계속 뒤에 있게 한다.
            LineRenderer capture = CreateThread("Capture Thread", ThreadRed, 0.11f, -1);
            SetCurvedThread(capture, threadOrigins[i], threadOrigins[i], 0f, i * 0.8f);
            captureThreads.Add(capture);
            batch.Add(capture.gameObject);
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

        // 블록들이 실에 붙잡힌 채 서로 떨어져 나와 잠깐 흩어져 떠 있다가(예전 연출을 훨씬 짧게 압축),
        // 그 다음에 하나씩 목표 칸으로 꽂힌다.
        float boardHalfWidth = (boardRight - boardLeft) * 0.5f;
        Vector3[] floatAnchors = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float spread = boardHalfWidth * 0.35f;
            Vector2 offset = new Vector2(Mathf.Cos(i * Mathf.PI * 0.5f), Mathf.Sin(i * Mathf.PI * 0.5f)) * spread;
            floatAnchors[i] = boardCenter + new Vector3(offset.x, offset.y * 0.5f, 0f);
        }

        elapsed = 0f;
        const float detachDuration = 0.22f;
        while (elapsed < detachDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / detachDuration));
            Vector3[] origins = CurrentThreadOrigins();
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i].ghost == null) continue;
                Vector3 point = Vector3.Lerp(sources[i], floatAnchors[i], t);
                visuals[i].ghost.transform.position = point;
                visuals[i].ghost.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 20f + i) * 6f * (1f - t));
                SetCurvedThread(captureThreads[i], origins[i], point, FloatThreadTension * t, elapsed * 24f + i);
            }
            yield return null;
        }

        // 아직 자기 차례가 안 된 블록들은 목표 칸에 꽂히기 전까지 계속 두둥실 떠 있는다.
        // (기존에는 첫 블록이 꽂히기 시작하면 나머지가 멈췄는데, 이 백그라운드 코루틴이 각 블록의
        // "아직 대기 중" 동안 계속 bob을 갱신해서 sew가 끝날 때까지 안 멈추게 한다.)
        bool[] stillFloating = new bool[visuals.Count];
        for (int i = 0; i < stillFloating.Length; i++) stillFloating[i] = true;
        Coroutine waitingBobRoutine = StartCoroutine(BobWaitingBlocks(visuals, floatAnchors, captureThreads, stillFloating, threadAnchors, anchor));

        // 잠깐 다 같이 떠 있는 모습을 보여준 뒤 순서대로 꽂기 시작한다.
        yield return new WaitForSeconds(0.4f);

        // 흩어져 떠 있던 블록들을 목표 칸으로 하나씩 곧장 꽂는다.
        for (int i = 0; i < visuals.Count; i++)
        {
            stillFloating[i] = false; // 이제부터는 이 블록의 위치를 sew 애니메이션이 직접 담당한다.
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
                Vector3 liveOrigin = CurrentThreadOrigins()[i];
                SetCurvedThread(captureThreads[i], liveOrigin, point, 0.12f, elapsed * 31f + i);
                yield return null;
            }

            RestoreBlock(visual);
            onBlockRevealed?.Invoke(i);
            StartCoroutine(LandingPulse(visual.block));
            // 카메라 흔들림/화면 플래시는 유지하되, 화면 테두리에 빨갛게 뜨는 보더 액센트는 끈다.
            CharacterSkillCameraImpact.Play(player, ThreadRed, 0.75f, showBorder: false);
            if (visual.ghost != null) DestroyTracked(visual.ghost);
            yield return new WaitForSeconds(0.12f);
        }

        if (waitingBobRoutine != null) StopCoroutine(waitingBobRoutine);

        // Resolve a completed row the moment the final sewn block becomes visible, animating the
        // cleared cells left-to-right just like a normal line clear instead of popping instantly.
        if (onComplete != null) yield return StartCoroutine(onComplete());

        if (bobRoutine != null) StopCoroutine(bobRoutine);

        // 실이 완전히 사라진 뒤에야 막대가 걷히기 시작하도록 순서대로 재생한다(동시에 재생하지 않음).
        yield return FadeLines(0.4f, captureThreads, new List<LineRenderer>(), null);
        if (controllerBar != null) yield return FlyUpAndDestroy(controllerBar, 0.4f);
        for (int i = 0; i < visuals.Count; i++) RestoreBlock(visuals[i]);

        // 정상적으로 끝까지 다 돌았으니 더 이상 취소 대상이 아니다.
        if (activeBatch == batch) { activeRoutineHandle = null; activeBatch = null; }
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
        // 실(Capture Thread)도 "No Post Processing" 레이어의 별도 카메라 패스로 그려지므로, 조각도
        // 같은 레이어에 있어야 sortingOrder 비교가 실제로 적용된다. 레이어가 다르면(Default에 남으면)
        // 카메라 패스 자체가 나중이라 sortingOrder와 상관없이 실이 조각 앞으로 그려져 버린다.
        int noPostLayer = LayerMask.NameToLayer("No Post Processing");
        if (noPostLayer >= 0) result.ghost.layer = noPostLayer;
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
        if (controllerBarPrefab == null)
        {
            Debug.LogWarning("[PuppeteerSkillVFX] PuppeteerControlBar prefab could not be loaded.");
            return null;
        }

        GameObject go = Instantiate(controllerBarPrefab, position, Quaternion.identity);
        Track(go);
        go.transform.localScale = Vector3.zero;

        // 테트리스 블록(NEXT/HOLD 미리보기 포함)은 전부 "No Post Processing" 레이어라, Main Camera가
        // 먼저 그린 뒤 별도의 "No Post Cam"이 그 레이어만 다시 한 번 위에 덮어 그린다. 막대가 계속
        // Default 레이어에 남아있으면 sortingOrder를 아무리 높여도 이 두 번째 카메라 패스에 밀려서
        // 블록/미리보기 뒤로 가려 보였다. 블록과 같은 레이어에 넣어야 같은 패스에서 sortingOrder(900)
        // 비교가 제대로 이루어진다.
        int noPostLayer = LayerMask.NameToLayer("No Post Processing");
        if (noPostLayer >= 0) go.layer = noPostLayer;

        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        if (renderer != null)
        {
            // 다른 스킬 이펙트(최대 EffectSortingOrder+8=858)보다도 앞에 나오도록 항상 제일 앞 레이어로 그린다.
            renderer.sortingOrder = 900;
            renderer.color = new Color(1f, 1f, 1f, 0f);
        }
        return renderer;
    }

    private Vector3 GetControllerBarRestScale()
    {
        SpriteRenderer prefabRenderer = controllerBarPrefab != null ? controllerBarPrefab.GetComponent<SpriteRenderer>() : null;
        float spriteWidth = prefabRenderer != null && prefabRenderer.sprite != null ? prefabRenderer.sprite.bounds.size.x : ControllerBarWidth;
        float scale = ControllerBarWidth / Mathf.Max(0.01f, spriteWidth) * RestScaleBoost;
        return Vector3.one * scale;
    }

    // 주어진 스케일에서 막대의 중심~좌우 끝까지 거리(피벗 회전에 쓰는 팔 길이)를 계산한다.
    private float GetControllerBarHalfWidth(Vector3 scale)
    {
        SpriteRenderer prefabRenderer = controllerBarPrefab != null ? controllerBarPrefab.GetComponent<SpriteRenderer>() : null;
        float spriteWidth = prefabRenderer != null && prefabRenderer.sprite != null ? prefabRenderer.sprite.bounds.size.x : ControllerBarWidth;
        return spriteWidth * scale.x * 0.5f;
    }

    // 메인 카메라(직교) 기준 화면 맨 위 경계의 월드 Y 좌표. 카메라를 못 찾으면 fallback을 쓴다.
    private static float GetScreenTopWorldY(float fallback)
    {
        Camera camera = Camera.main;
        if (camera == null || !camera.orthographic) return fallback;
        return camera.transform.position.y + camera.orthographicSize;
    }

    // 프리팹 자식으로 미리 배치해 둔 4개의 "ThreadAnchor_*" 오브젝트를 그대로 가져온다.
    // 위치는 에디터에서 직접 눈으로 보면서 배치/조정하면 되고, 자식이라 막대의 회전/크기 변화를
    // 자동으로 따라간다.
    private static Transform[] GetThreadAnchors(SpriteRenderer controllerBar)
    {
        if (controllerBar == null) return null;
        Transform root = controllerBar.transform;
        Transform[] anchors = new Transform[4];
        for (int i = 0; i < 4 && i < root.childCount; i++) anchors[i] = root.GetChild(i);
        return anchors;
    }

    private static Vector3[] GetThreadOriginPositions(Transform[] anchors, Vector3 fallback)
    {
        Vector3[] positions = new Vector3[4];
        for (int i = 0; i < 4; i++)
            positions[i] = anchors != null && anchors[i] != null ? anchors[i].position : fallback;
        return positions;
    }

    // 목표 크기(HeroScaleMultiplier배)로 위쪽에서 떨어져 내려온다.
    private const float HeroScaleMultiplier = 1.9f;
    private const float HeroHoldDuration = 0.16f;
    private const float HeroToAnchorDuration = 0.32f;

    // 실이 양쪽에서 막대를 붙잡고 있다고 가정한다. 화면 밖에서 바로 회전으로 떨어지기 시작한다 -
    // 왼쪽 끝을 pivot 삼아 한 번 크게 기울고(오른쪽이 아래로 처짐), 오른쪽 끝을 pivot 삼아 반대
    // 방향으로 그보다 더 크게 돌아간다(이번엔 왼쪽이 아래로 처지며 계속 떨어진다). 두 회전 모두
    // 같은 방향으로 계속 돌면 회전 중간에 다시 위로 들리므로, 두 번째는 방향을 반대로 뒤집어야
    // 계속 아래로 떨어지는 것처럼 보인다. 위치를 따로 보간하지 않고 pivot을 중심으로 한 호(arc)를
    // 그대로 따라가게 해서, 흔들리는 느낌 없이 "툭, 크게 툭" 두 번만 꺾인다. 수평(0도)으로 맞추는
    // 건 이 두 회전이 끝나고 그리드 위 자리로 옮겨가는 동안에만 한다 - 그리드 위에 있을 때 비로소
    // 자세를 바로잡는다.
    private const float OffScreenBuffer = 2f;
    private const float FirstPivotTiltDegrees = 40f;
    private const float SecondPivotTiltDegrees = 30f;
    private const float SettleDuration = 0.2f;

    // 화면 밖 높은 곳에서 회전 없이 바로 왼쪽 끝을 축으로 크게 기울며 떨어지기 시작하고, 곧이어
    // 오른쪽 끝을 축으로 그보다 훨씬 더 크게 돌아간다. 그리드 위로 옮겨가면서 비로소 수평(0도)으로
    // 자세를 바로잡고, 잠깐 크게 보여준 뒤 그리드 위 작업 위치(anchor)로 축소 이동한다.
    private IEnumerator IntroControllerBar(SpriteRenderer controllerBar, Vector3 heroPosition, Vector3 restScale, Vector3 anchor, float boardTopEdge)
    {
        if (controllerBar == null) yield break;
        Vector3 heroScale = restScale * HeroScaleMultiplier;
        float halfWidth = GetControllerBarHalfWidth(heroScale);

        // 화면 맨 위 경계보다 더 위, 완전히 화면 밖에서 회전 없이 곧바로 시작한다.
        float screenTopY = GetScreenTopWorldY(boardTopEdge);
        Vector3 startPosition = new Vector3(heroPosition.x, screenTopY + OffScreenBuffer, heroPosition.z);

        controllerBar.transform.position = startPosition;
        controllerBar.transform.localScale = heroScale;
        controllerBar.transform.rotation = Quaternion.identity;
        controllerBar.color = new Color(1f, 1f, 1f, 0f);

        // 1번째 툭: 오른쪽 실이 끊어져, 아직 붙어있는 왼쪽 끝을 축으로 크게 기울며 떨어지기 시작한다.
        Vector3 leftPivot = startPosition - Vector3.right * halfWidth;
        yield return PivotSnap(controllerBar, leftPivot, 0f, -FirstPivotTiltDegrees, fadeIn: true);
        if (controllerBar == null) yield break;

        // 2번째 툭: 마저 끊어져, 이번엔 오른쪽 끝을 축으로 반대 방향으로 훨씬 더 많이 돌아간다.
        // (같은 방향으로 더 돌리면 회전 중간에 오히려 위로 들리므로 방향을 반대로 뒤집는다.)
        Vector3 rightPivot = controllerBar.transform.position + controllerBar.transform.rotation * (Vector3.right * halfWidth);
        yield return PivotSnap(controllerBar, rightPivot, -FirstPivotTiltDegrees, SecondPivotTiltDegrees, fadeIn: false);
        if (controllerBar == null) yield break;

        // 그리드 위 자리로 옮겨가면서, 그리드 위에 있을 때 비로소 수평(0도)으로 자세를 바로잡는다.
        Vector3 settleStartPosition = controllerBar.transform.position;
        Quaternion settleStartRotation = controllerBar.transform.rotation;
        float elapsed = 0f;
        while (elapsed < SettleDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / SettleDuration));
            controllerBar.transform.position = Vector3.Lerp(settleStartPosition, heroPosition, t);
            controllerBar.transform.rotation = Quaternion.Slerp(settleStartRotation, Quaternion.identity, t);
            yield return null;
        }
        if (controllerBar == null) yield break;
        controllerBar.transform.position = heroPosition;
        controllerBar.transform.rotation = Quaternion.identity;

        // 크게 보여준 채로 잠깐 정지해서 임팩트를 각인시킨다.
        yield return new WaitForSeconds(HeroHoldDuration);
        if (controllerBar == null) yield break;

        elapsed = 0f;
        while (elapsed < HeroToAnchorDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / HeroToAnchorDuration));
            controllerBar.transform.position = Vector3.Lerp(heroPosition, anchor, t);
            controllerBar.transform.localScale = Vector3.Lerp(heroScale, restScale, t);
            yield return null;
        }
        if (controllerBar != null)
        {
            controllerBar.transform.position = anchor;
            controllerBar.transform.localScale = restScale;
        }
    }

    private const float PivotSnapDuration = 0.24f;

    // 막대를 pivot 지점을 중심으로 fromAngle에서 toAngle까지 회전시킨다. 위치는 별도로 보간하지
    // 않고 pivot 주위의 호를 그대로 따라가므로, 회전과 이동이 항상 물리적으로 일치해 흔들리는
    // 느낌 없이 "툭" 하고 한 번에 꺾이는 스냅으로 보인다.
    private IEnumerator PivotSnap(SpriteRenderer controllerBar, Vector3 pivot, float fromAngle, float toAngle, bool fadeIn)
    {
        if (controllerBar == null) yield break;
        Vector3 worldOffsetAtStart = controllerBar.transform.position - pivot;
        float elapsed = 0f;
        while (elapsed < PivotSnapDuration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / PivotSnapDuration));
            float angle = Mathf.Lerp(fromAngle, toAngle, t);
            Quaternion deltaRotation = Quaternion.Euler(0f, 0f, angle - fromAngle);
            controllerBar.transform.position = pivot + deltaRotation * worldOffsetAtStart;
            controllerBar.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            if (fadeIn) controllerBar.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 2.5f));
            yield return null;
        }
        if (controllerBar == null) yield break;
        Quaternion finalRotation = Quaternion.Euler(0f, 0f, toAngle - fromAngle);
        controllerBar.transform.position = pivot + finalRotation * worldOffsetAtStart;
        controllerBar.transform.rotation = Quaternion.Euler(0f, 0f, toAngle);
        if (fadeIn) controllerBar.color = Color.white;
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

    // 실이 곡선으로 살짝 휘어 보이도록 부유 중에는 tension을 붙잡기/배치 단계보다 높게 준다.
    private const float FloatThreadTension = 0.55f;

    // 아직 자기 차례가 안 된(=꽂히지 않은) 블록들을 순서와 상관없이 계속 두둥실 띄워 둔다.
    // stillFloating[i]가 false로 바뀌면 그 블록은 더 이상 건드리지 않고(= sew 애니메이션이 이어받음) 넘어간다.
    private IEnumerator BobWaitingBlocks(List<BlockVisual> visuals, Vector3[] floatAnchors, List<LineRenderer> captureThreads, bool[] stillFloating, Transform[] threadAnchors, Vector3 fallbackAnchor)
    {
        while (true)
        {
            float time = Time.time;
            Vector3[] origins = GetThreadOriginPositions(threadAnchors, fallbackAnchor);
            for (int i = 0; i < visuals.Count; i++)
            {
                if (!stillFloating[i] || visuals[i].ghost == null) continue;
                float phase = i * 1.7f;
                Vector3 bob = new Vector3(
                    Mathf.Sin(time * 2.4f + phase) * 0.18f,
                    Mathf.Sin(time * 3.1f + phase * 1.3f) * 0.14f,
                    0f);
                Vector3 point = floatAnchors[i] + bob;
                visuals[i].ghost.transform.position = point;
                visuals[i].ghost.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 2.6f + phase) * 8f);
                SetCurvedThread(captureThreads[i], origins[i], point, FloatThreadTension, time * 12f + i);
            }
            yield return null;
        }
    }

    // 등장할 때 위에서 떨어져 내려온 것과 대칭이 되도록, 퇴장할 때는 실이 다시 감기듯 화면
    // 위쪽으로 빨려 올라가며 사라진다. 가속하며 올라가다가 화면 밖으로 빠지기 직전에만
    // 짧게 페이드아웃해서, 사라지는 순간이 갑작스러운 팝(pop)처럼 보이지 않게 한다.
    private IEnumerator FlyUpAndDestroy(SpriteRenderer controllerBar, float duration)
    {
        if (controllerBar == null) yield break;
        Vector3 startPosition = controllerBar.transform.position;
        Color startColor = controllerBar.color;
        float screenTopY = GetScreenTopWorldY(startPosition.y + 6f);
        Vector3 endPosition = new Vector3(startPosition.x, screenTopY + OffScreenBuffer, startPosition.z);

        float elapsed = 0f;
        while (elapsed < duration && controllerBar != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseIn(Mathf.Clamp01(elapsed / duration));
            controllerBar.transform.position = Vector3.Lerp(startPosition, endPosition, t);
            float fadeT = Mathf.Clamp01((t - 0.55f) / 0.45f);
            controllerBar.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, fadeT));
            yield return null;
        }
        if (controllerBar != null) DestroyTracked(controllerBar.gameObject);
    }

    private LineRenderer CreateThread(string objectName, Color color, float width, int sortingOrder = 240)
    {
        GameObject go = new GameObject(objectName);
        Track(go);

        // Bloom post-processing runs on the Main Camera and bleeds onto bright saturated
        // colors, making a thin thread look like it has a thicker, warm-toned duplicate
        // running alongside it. Blocks and the control bar already dodge this by living on
        // the "No Post Processing" layer (drawn afterward by a dedicated unlit camera); the
        // threads need the same treatment.
        int noPostLayer = LayerMask.NameToLayer("No Post Processing");
        if (noPostLayer >= 0) go.layer = noPostLayer;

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
        // 게이지 UI가 이제 월드 스페이스 Canvas(정렬 순서 기반)라 더 이상 막대를 가리지 않으므로,
        // 그리드를 가리지 않게 게이지 바 높이 정도로 보드 위쪽에 띄운다.
        return new Vector3((left + right) * 0.5f, top + 1.4f, -1f);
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
    private static float EaseIn(float t) => t * t;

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
