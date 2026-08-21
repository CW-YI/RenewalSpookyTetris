using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Image-only presentation layer for Witch, Mummy, and Ghost skills.
/// Thread/line effects intentionally remain exclusive to PuppeteerSkillVFX.
/// </summary>
public sealed class CharacterSkillPresentation : MonoBehaviour
{
    private const int EffectSortingOrder = 850;
    private const string MummyOverlayName = "MummyBandageOverlay";

    [Header("Replaceable Resources sprites")]
    [SerializeField] private Sprite witchBroom;
    [SerializeField] private Sprite mummyBandageBlock;
    [SerializeField] private Sprite ghostCourier;

    [Header("Timing")]
    [SerializeField, Min(0.4f)] private float characterEmphasisDuration = 0.75f;
    [SerializeField, Range(1.05f, 1.8f)] private float characterEmphasisScale = 1.38f;

    private readonly List<GameObject> liveEffects = new List<GameObject>();
    private Texture2D glowTexture;
    private Sprite glowSprite;

    public static CharacterSkillPresentation GetOrCreate(GameCharacter owner)
    {
        if (owner == null) return null;
        CharacterSkillPresentation presentation = owner.GetComponent<CharacterSkillPresentation>();
        return presentation != null ? presentation : owner.gameObject.AddComponent<CharacterSkillPresentation>();
    }

    private void Awake()
    {
        if (witchBroom == null) witchBroom = Resources.Load<Sprite>("SkillVFX/Witch/WitchBroom");
        if (mummyBandageBlock == null) mummyBandageBlock = Resources.Load<Sprite>("SkillVFX/Mummy/MummyBandageBlock");
        if (ghostCourier == null) ghostCourier = Resources.Load<Sprite>("SkillVFX/Ghost/GhostCourier");
        CreateGlowSprite();
    }

    private void OnDestroy()
    {
        for (int i = liveEffects.Count - 1; i >= 0; i--)
            if (liveEffects[i] != null) Destroy(liveEffects[i]);
        liveEffects.Clear();
        if (glowSprite != null) Destroy(glowSprite);
        if (glowTexture != null) Destroy(glowTexture);
    }

    private static readonly Color WitchColor = new Color(0.72f, 0.24f, 1f);

    public void PlayWitchActiveSweep(int player, int blockedRows, Animator animator, Slider trashGauge)
    {
        if (blockedRows <= 0) return;
        TriggerCharacter(animator, WitchColor);
        StartCoroutine(WitchActiveSweepRoutine(player, trashGauge));
    }

    private static readonly Color MummyColor = new Color(1f, 0.68f, 0.22f);

    public void PlayMummyPassive(int player, Animator animator)
    {
        TriggerCharacter(animator, MummyColor);
        StartCoroutine(MummyPassiveRoutine(player));
    }

    public IEnumerator PlayMummyCapture(int attacker, int target, Transform pieceRoot, Animator attackerAnimator)
    {
        TriggerCharacter(attackerAnimator, MummyColor);
        yield return StartCoroutine(MummyCaptureVisualRoutine(pieceRoot));
    }

    public void PlayMummyLockImpact(int target, Vector3 position)
    {
        CharacterSkillCameraImpact.Play(target, MummyColor, 1.05f);
        StartCoroutine(GlowBurst(position, MummyColor, 3.6f, 0.4f));
    }

    public void DecorateMummyBlock(GameObject block, bool warningPreview)
    {
        if (block == null || mummyBandageBlock == null) return;
        Transform existingOverlay = block.transform.Find(MummyOverlayName);
        if (existingOverlay != null)
        {
            // 이미 붕대가 감긴 칸이면(예: 프리뷰 -> 확정) 톤만 갱신한다.
            SpriteRenderer existingRenderer = existingOverlay.GetComponent<SpriteRenderer>();
            if (existingRenderer != null) existingRenderer.color = warningPreview ? new Color(1f, 0.64f, 0.48f, 0.88f) : Color.white;
            return;
        }

        GameObject overlay = new GameObject(MummyOverlayName, typeof(SpriteRenderer));
        overlay.transform.SetParent(block.transform, false);
        overlay.transform.localPosition = new Vector3(0f, 0f, -0.12f);
        overlay.transform.localRotation = Quaternion.identity;

        SpriteRenderer renderer = overlay.GetComponent<SpriteRenderer>();
        renderer.sprite = mummyBandageBlock;
        renderer.color = warningPreview ? new Color(1f, 0.64f, 0.48f, 0.88f) : Color.white;
        SpriteRenderer source = block.GetComponentInChildren<SpriteRenderer>();
        if (source != null && source != renderer)
        {
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 12;
        }
        else renderer.sortingOrder = EffectSortingOrder;

        float size = Mathf.Max(0.01f, mummyBandageBlock.bounds.size.y);
        overlay.transform.localScale = Vector3.one * (1.08f / size);
    }

    private static readonly Color GhostColor = new Color(0.55f, 0.95f, 1f);
    private static readonly Color GhostDrainedColor = new Color(1f, 0.25f, 0.28f);

    public void PlayGhostReflect(int sourcePlayer, int rows, Animator animator, Slider sourceGauge, Slider targetGauge)
    {
        if (rows <= 0) return;
        TriggerCharacter(animator, GhostColor);
        StartCoroutine(GhostReflectRoutine(sourcePlayer, sourcePlayer == 1 ? 2 : 1, animator, sourceGauge, targetGauge));
    }

    public void PlayGhostPassive(int sourcePlayer, int targetPlayer, Animator animator)
    {
        TriggerCharacter(animator, GhostColor);
        StartCoroutine(GhostCourierRoutine(sourcePlayer, targetPlayer, 1, true));
    }

    private readonly Dictionary<Transform, Vector3> emphasisBaseScale = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> emphasisCoroutines = new Dictionary<Transform, Coroutine>();

    private void TriggerCharacter(Animator animator, Color color)
    {
        if (animator == null) return;
        animator.SetTrigger("Attack");
        Transform character = animator.transform;

        // 이전 연출이 끝나기 전에 다시 트리거되면(스킬 연타 등), 부풀려진 현재 스케일이 아니라
        // 처음 기록해 둔 진짜 원본 스케일로 즉시 되돌린 뒤 다시 시작한다 (안 그러면 매번 커진 크기가
        // 새 기준점이 되어 스케일이 계속 누적됨).
        if (emphasisCoroutines.TryGetValue(character, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
            if (emphasisBaseScale.TryGetValue(character, out Vector3 resetScale)) character.localScale = resetScale;
        }
        if (!emphasisBaseScale.ContainsKey(character)) emphasisBaseScale[character] = character.localScale;

        emphasisCoroutines[character] = StartCoroutine(EmphasizeCharacter(character, color));
    }

    private IEnumerator EmphasizeCharacter(Transform character, Color color)
    {
        if (character == null) yield break;
        Vector3 originalScale = emphasisBaseScale.TryGetValue(character, out Vector3 storedScale) ? storedScale : character.localScale;
        GameObject glow = CreateGlow("CharacterSkillGlow", character.position, 3.4f, color, EffectSortingOrder - 1);
        SpriteRenderer glowRenderer = glow != null ? glow.GetComponent<SpriteRenderer>() : null;
        float elapsed = 0f;
        while (character != null && elapsed < characterEmphasisDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / characterEmphasisDuration);
            float envelope = Mathf.Sin(t * Mathf.PI);
            character.localScale = Vector3.LerpUnclamped(originalScale, originalScale * characterEmphasisScale, envelope);
            if (glow != null)
            {
                glow.transform.position = character.position;
                glow.transform.localScale = Vector3.one * Mathf.Lerp(2.2f, 4.4f, t);
                SetSpriteAlpha(glowRenderer, envelope * 0.72f);
            }
            yield return null;
        }
        if (character != null) character.localScale = originalScale;
        Release(glow);
        emphasisCoroutines.Remove(character);
    }

    private IEnumerator WitchActiveSweepRoutine(int player, Slider trashGauge)
    {
        int opponent = player == 1 ? 2 : 1;
        float opponentLeft = opponent == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float opponentRight = opponent == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        Vector3 ownCenter = BoardCenter(player, 9f);
        Vector3 offscreenStart = new Vector3(player == 1 ? opponentRight + 9f : opponentLeft - 9f, ownCenter.y, ownCenter.z);

        GameObject broom = CreateSprite("WitchBroomSweep", witchBroom, offscreenStart, 4.4f, EffectSortingOrder + 4, Color.white);
        if (broom != null) broom.transform.rotation = Quaternion.Euler(0f, 0f, player == 1 ? 25f : -25f);

        // 1) 상대 쪽 화면 밖에서 본인 그리드 근처까지 날아온다.
        float elapsed = 0f;
        const float approachDuration = 1.1f;
        while (elapsed < approachDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / approachDuration));
            Vector3 control = Vector3.Lerp(offscreenStart, ownCenter, 0.5f) + Vector3.up * 3.2f;
            broom.transform.position = Bezier(offscreenStart, control, ownCenter, t);
            broom.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(player == 1 ? 25f : -25f, 0f, t));
            yield return null;
        }
        if (broom == null) yield break;

        // 2) 본인 그리드를 축으로 한두 바퀴 돈다.
        float loopRadius = (player == 1 ? Player1_TetrisBlock.width - Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.width - Player2_TetrisBlock.leftMostXAxis) * 0.5f + 3.2f;
        float startAngle = Mathf.Atan2((broom.transform.position - ownCenter).y, (broom.transform.position - ownCenter).x);
        float sweepAngle = player == 1 ? Mathf.PI * 3.4f : -Mathf.PI * 3.4f;
        elapsed = 0f;
        const float loopDuration = 1.7f;
        while (elapsed < loopDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / loopDuration);
            float angle = startAngle + sweepAngle * EaseInOut(t);
            Vector3 point = ownCenter + new Vector3(Mathf.Cos(angle) * loopRadius, Mathf.Sin(angle) * loopRadius * 0.62f, 0f);
            broom.transform.position = point;
            broom.transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg * 0.5f);
            yield return null;
        }
        if (broom == null) yield break;

        // 3) 화면 왼쪽의 공격(가비지 대기) 게이지 위치로 도킹한다. Overlay UI 좌표를 월드로 변환.
        Vector3 dockPosition = ownCenter;
        if (trashGauge != null && Camera.main != null)
        {
            Vector3 screenPoint = trashGauge.transform.position;
            float distance = Mathf.Abs(Camera.main.transform.position.z - ownCenter.z);
            Vector3 world = Camera.main.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, distance));
            dockPosition = new Vector3(world.x, world.y, ownCenter.z);
        }

        Vector3 dockStart = broom.transform.position;
        Vector3 dockControl = Vector3.Lerp(dockStart, dockPosition, 0.5f) + Vector3.up * 1.6f;
        elapsed = 0f;
        const float dockDuration = 0.5f;
        while (elapsed < dockDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / dockDuration));
            broom.transform.position = Bezier(dockStart, dockControl, dockPosition, t);
            broom.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(0f, 90f, t));
            yield return null;
        }
        if (broom == null) yield break;
        broom.transform.position = dockPosition;
        broom.transform.rotation = Quaternion.Euler(0f, 0f, 90f);

        // 4) 빗자루가 쓸어내는 동안 공격 게이지가 동적으로 줄어들고, 스윕할 때마다 화면이 흔들린다.
        // UseActive()는 대기 중인 가비지를 항상 전량 제거하므로 목표 비율은 항상 0이다.
        float startValue = trashGauge != null ? trashGauge.value : 0f;
        const float targetFraction = 0f;

        const float sweepDuration = 1.8f;
        const int sweepPasses = 3;
        elapsed = 0f;
        int lastPass = -1;
        while (elapsed < sweepDuration && broom != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / sweepDuration);
            float sway = Mathf.Sin(t * Mathf.PI * sweepPasses) * 0.85f;
            broom.transform.position = dockPosition + new Vector3(sway, 0f, 0f);
            broom.transform.rotation = Quaternion.Euler(0f, 0f, 90f + sway * 14f);

            if (trashGauge != null) trashGauge.value = Mathf.Lerp(startValue, targetFraction, EaseOut(t));

            int currentPass = Mathf.FloorToInt(t * sweepPasses);
            if (currentPass != lastPass && currentPass < sweepPasses)
            {
                lastPass = currentPass;
                CharacterSkillCameraImpact.Play(player, WitchColor, 0.72f);
            }
            yield return null;
        }
        if (trashGauge != null) trashGauge.value = targetFraction;

        StartCoroutine(GlowBurst(dockPosition, new Color(0.7f, 0.3f, 1f, 1f), 3.2f, 0.36f));
        if (broom != null) StartCoroutine(FadeSpriteAndRelease(broom, 0.28f));
    }

    private IEnumerator MummyPassiveRoutine(int player)
    {
        float left = player == 1 ? 9f : 32f;
        float right = player == 1 ? 18f : 41f;
        float bottom = 3f;
        float top = player == 1 ? Player1_TetrisBlock.height - 1f : Player2_TetrisBlock.height - 1f;
        Color linenLight = new Color(1f, 0.72f, 0.3f, 0.92f);
        Vector3[] points =
        {
            new Vector3(left, bottom, -0.4f), new Vector3((left + right) * 0.5f, bottom, -0.4f),
            new Vector3(right, bottom, -0.4f), new Vector3(left, (bottom + top) * 0.5f, -0.4f),
            new Vector3(right, (bottom + top) * 0.5f, -0.4f), new Vector3(left, top, -0.4f),
            new Vector3(right, top, -0.4f)
        };
        for (int i = 0; i < points.Length; i++)
        {
            StartCoroutine(GlowBurst(points[i], linenLight, 1.8f, 0.62f));
            yield return new WaitForSeconds(0.045f);
        }
    }

    private IEnumerator MummyCaptureVisualRoutine(Transform pieceRoot)
    {
        if (pieceRoot == null) yield break;
        int cellCount = Mathf.Min(4, pieceRoot.childCount);
        if (cellCount == 0) yield break;

        Transform[] cells = new Transform[cellCount];
        for (int i = 0; i < cellCount; i++) cells[i] = pieceRoot.GetChild(i);

        Color bandageColor = new Color(0.85f, 0.76f, 0.58f, 0.95f);
        // 칸마다 위/좌하/우하 세 방향에서 붕대 모트가 모여든다.
        Vector3[] directions = { Vector3.up * 3.4f, new Vector3(-2.6f, -2f, 0f), new Vector3(2.6f, -2f, 0f) };

        List<GameObject> motes = new List<GameObject>();
        List<Transform> moteTargets = new List<Transform>();
        List<Vector3> moteStarts = new List<Vector3>();
        List<float> moteDelays = new List<float>();
        for (int c = 0; c < cellCount; c++)
        {
            if (cells[c] == null) continue;
            for (int d = 0; d < directions.Length; d++)
            {
                Vector3 start = cells[c].position + directions[d];
                motes.Add(CreateGlow("MummyBandageMote", start, 0.5f, bandageColor, EffectSortingOrder + 5));
                moteTargets.Add(cells[c]);
                moteStarts.Add(start);
                moteDelays.Add(c * 0.05f + d * 0.03f);
            }
        }

        float elapsed = 0f;
        const float creepDuration = 1.5f;
        while (elapsed < creepDuration)
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null || moteTargets[i] == null) continue;
                float t = EaseInOut(Mathf.Clamp01((elapsed - moteDelays[i]) / (creepDuration - 0.1f)));
                Vector3 end = moteTargets[i].position;
                Vector3 control = (moteStarts[i] + end) * 0.5f + Vector3.up * 0.6f;
                motes[i].transform.position = Bezier(moteStarts[i], control, end, t);
                motes[i].transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 0.18f, t);
            }
            yield return null;
        }
        foreach (GameObject mote in motes) Release(mote);

        // 도착: 각 칸에 붕대를 감고 살짝 조여드는 펄스를 준다.
        Vector3[] originalScales = new Vector3[cellCount];
        for (int c = 0; c < cellCount; c++)
        {
            if (cells[c] == null) continue;
            originalScales[c] = cells[c].localScale;
            DecorateMummyBlock(cells[c].gameObject, true);
        }

        elapsed = 0f;
        const float wrapDuration = 0.7f;
        while (elapsed < wrapDuration)
        {
            elapsed += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(Mathf.Clamp01(elapsed / wrapDuration) * Mathf.PI) * 0.16f;
            for (int c = 0; c < cellCount; c++)
                if (cells[c] != null) cells[c].localScale = originalScales[c] * pulse;
            yield return null;
        }
        for (int c = 0; c < cellCount; c++)
            if (cells[c] != null) cells[c].localScale = originalScales[c];
    }

    private IEnumerator GhostReflectRoutine(int sourcePlayer, int targetPlayer, Animator animator, Slider sourceGauge, Slider targetGauge)
    {
        float startSourceValue = sourceGauge != null ? sourceGauge.value : 0f;
        float startTargetValue = targetGauge != null ? targetGauge.value : 0f;

        Vector3 ownBoardCenter = BoardCenter(sourcePlayer, 9f);
        Vector3 spawnPoint = animator != null ? animator.transform.position : ownBoardCenter;
        spawnPoint.z = ownBoardCenter.z;
        GameObject ghost = CreateSprite("GhostSiphon", ghostCourier, spawnPoint, 2.1f, EffectSortingOrder + 4, GhostColor);
        if (ghost == null) yield break;
        SpriteRenderer ghostRenderer = ghost.GetComponent<SpriteRenderer>();

        // 1) 자기 그리드 주위를 한 바퀴 돈다.
        float ownHalfWidth = (sourcePlayer == 1 ? Player1_TetrisBlock.width - Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.width - Player2_TetrisBlock.leftMostXAxis) * 0.5f;
        Vector3 startOffset = spawnPoint - ownBoardCenter; startOffset.z = 0f;
        float startAngle = Mathf.Atan2(startOffset.y, startOffset.x);
        float startRadius = Mathf.Max(startOffset.magnitude, 0.01f);
        float loopRadius = ownHalfWidth + 2.6f;
        float sweep = Mathf.PI * 2.2f * (sourcePlayer == 1 ? 1f : -1f);

        float elapsed = 0f;
        const float loopDuration = 1.4f;
        while (elapsed < loopDuration && ghost != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / loopDuration);
            float angle = startAngle + sweep * EaseInOut(t);
            float radius = Mathf.Lerp(startRadius, loopRadius, Mathf.Clamp01(t / 0.25f));
            ghost.transform.position = ownBoardCenter + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.6f, 0f);
            yield return null;
        }
        if (ghost == null) yield break;

        // 2) 자기 공격 게이지 옆에 도킹한다 (Overlay UI 좌표를 월드로 변환).
        Vector3 sourceDock = GaugeWorldPosition(sourceGauge, ownBoardCenter);
        yield return MoveSprite(ghost, ghost.transform.position, sourceDock, 0.5f);
        if (ghost == null) yield break;

        // 3) 게이지를 빨아먹는다: 점점 빨갛게 변하고, 게이지가 줄어든다.
        elapsed = 0f;
        const float drainDuration = 1.4f;
        while (elapsed < drainDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / drainDuration));
            if (ghostRenderer != null) ghostRenderer.color = Color.Lerp(GhostColor, GhostDrainedColor, t);
            if (sourceGauge != null) sourceGauge.value = Mathf.Lerp(startSourceValue, 0f, t);
            if (ghost != null) ghost.transform.localScale = Vector3.one * (1f + Mathf.Sin(elapsed * 9f) * 0.1f);
            yield return null;
        }
        if (sourceGauge != null) sourceGauge.value = 0f;
        if (ghost != null) ghost.transform.localScale = Vector3.one;
        if (ghost == null) yield break;

        // 4) 상대 그리드로 날아가 상대 공격 게이지 옆에 안착한다.
        Vector3 targetBoardCenter = BoardCenter(targetPlayer, 9f);
        Vector3 targetDock = GaugeWorldPosition(targetGauge, targetBoardCenter);
        Vector3 travelStart = ghost.transform.position;
        Vector3 travelControl = (travelStart + targetDock) * 0.5f + Vector3.up * 3.2f;
        elapsed = 0f;
        const float travelDuration = 1.2f;
        while (elapsed < travelDuration && ghost != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / travelDuration));
            ghost.transform.position = Bezier(travelStart, travelControl, targetDock, t);
            yield return null;
        }
        if (ghost == null) yield break;
        ghost.transform.position = targetDock;

        // 5) 게이지를 다시 뱉으며 색이 돌아오고, 상대 게이지가 그만큼 채워진다.
        // targetGauge.value는 Ghost.cs가 이미 실제 값으로 갱신해 둔 상태이므로, 그 값을 "최종 목표"로 삼고
        // 연출을 위해 잠깐 이전 값으로 되돌렸다가 다시 채워 올린다.
        float finalTargetValue = targetGauge != null ? targetGauge.value : startTargetValue;
        if (targetGauge != null) targetGauge.value = startTargetValue;
        elapsed = 0f;
        const float fillDuration = 1.1f;
        while (elapsed < fillDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / fillDuration));
            if (ghostRenderer != null) ghostRenderer.color = Color.Lerp(GhostDrainedColor, GhostColor, t);
            if (targetGauge != null) targetGauge.value = Mathf.Lerp(startTargetValue, finalTargetValue, t);
            yield return null;
        }
        if (targetGauge != null) targetGauge.value = finalTargetValue;

        StartCoroutine(GlowBurst(targetDock, GhostColor, 2.4f, 0.32f));
        if (ghost != null) StartCoroutine(FadeSpriteAndRelease(ghost, 0.25f));
    }

    private IEnumerator MoveSprite(GameObject sprite, Vector3 from, Vector3 to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && sprite != null)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / duration));
            sprite.transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        if (sprite != null) sprite.transform.position = to;
    }

    private static Vector3 GaugeWorldPosition(Slider gauge, Vector3 fallback)
    {
        if (gauge == null || Camera.main == null) return fallback;
        Vector3 screenPoint = gauge.transform.position;
        float distance = Mathf.Abs(Camera.main.transform.position.z - fallback.z);
        Vector3 world = Camera.main.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, distance));
        return new Vector3(world.x, world.y, fallback.z);
    }

    private IEnumerator GhostCourierRoutine(int sourcePlayer, int targetPlayer, int rows, bool passive)
    {
        Vector3 start = BoardCenter(sourcePlayer, 8f) + new Vector3(sourcePlayer == 1 ? 2.8f : -2.8f, -1.8f, 0f);
        Vector3 end = BoardCenter(targetPlayer, 10.5f);
        int courierCount = passive ? 3 : Mathf.Clamp(rows, 2, 4);
        List<GameObject> couriers = new List<GameObject>();
        List<Vector3> courierScales = new List<Vector3>();
        for (int i = 0; i < courierCount; i++)
        {
            GameObject courier = CreateSprite("GhostCourier", ghostCourier, start + Vector3.down * i * 0.28f,
                passive ? 2.2f : 2.45f, EffectSortingOrder + i, Color.white);
            if (courier != null && targetPlayer == 1)
            {
                Vector3 scale = courier.transform.localScale;
                scale.x = -Mathf.Abs(scale.x);
                courier.transform.localScale = scale;
            }
            couriers.Add(courier);
            courierScales.Add(courier != null ? courier.transform.localScale : Vector3.one);
        }

        float elapsed = 0f;
        const float duration = 1.15f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < couriers.Count; i++)
            {
                if (couriers[i] == null) continue;
                float localT = Mathf.Clamp01((elapsed - i * 0.1f) / (duration - 0.12f));
                float t = EaseInOut(localT);
                Vector3 control = (start + end) * 0.5f + Vector3.up * (4.3f + i * 0.45f);
                couriers[i].transform.position = Bezier(start + Vector3.down * i * 0.25f, control, end + Vector3.down * i * 0.18f, t);
                float bob = 1f + Mathf.Sin((elapsed + i) * 10f) * 0.04f;
                couriers[i].transform.localScale = courierScales[i] * bob;
            }
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < 0.28f)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / 0.28f);
            for (int i = 0; i < couriers.Count; i++)
            {
                if (couriers[i] == null) continue;
                couriers[i].transform.localScale = courierScales[i] * Mathf.Lerp(1f, 1.28f, Mathf.Sin(t * Mathf.PI));
                SetSpriteAlpha(couriers[i].GetComponent<SpriteRenderer>(), 1f - t);
            }
            yield return null;
        }
        foreach (GameObject courier in couriers) Release(courier);
    }

    private IEnumerator GlowBurst(Vector3 position, Color color, float maximumSize, float duration)
    {
        GameObject burst = CreateGlow("SkillGlowBurst", position, 0.15f, color, EffectSortingOrder + 8);
        if (burst == null) yield break;
        SpriteRenderer renderer = burst.GetComponent<SpriteRenderer>();
        float elapsed = 0f;
        while (burst != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            burst.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, maximumSize, EaseOut(t));
            SetSpriteAlpha(renderer, (1f - t) * color.a);
            yield return null;
        }
        Release(burst);
    }

    private IEnumerator FadeSpriteAndRelease(GameObject spriteObject, float duration)
    {
        if (spriteObject == null) yield break;
        SpriteRenderer renderer = spriteObject.GetComponent<SpriteRenderer>();
        float startAlpha = renderer != null ? renderer.color.a : 1f;
        float elapsed = 0f;
        while (renderer != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            SetSpriteAlpha(renderer, Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        Release(spriteObject);
    }

    private GameObject CreateSprite(string name, Sprite sprite, Vector3 position, float worldHeight, int sortingOrder, Color color)
    {
        if (sprite == null) return null;
        GameObject effect = new GameObject(name, typeof(SpriteRenderer));
        Track(effect);
        effect.transform.position = position;
        effect.transform.localScale = ScaleForHeight(sprite, worldHeight);
        SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
        return effect;
    }

    private GameObject CreateGlow(string name, Vector3 position, float worldHeight, Color color, int sortingOrder)
    {
        return CreateSprite(name, glowSprite, position, worldHeight, sortingOrder, color);
    }

    private void CreateGlowSprite()
    {
        const int size = 64;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RuntimeSkillGlow",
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
        glowSprite.name = "RuntimeSkillGlowSprite";
    }

    private static Vector3 BoardCenter(int player, float yOffset)
    {
        float left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        float right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        float bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        return new Vector3((left + right) * 0.5f, bottom + yOffset, -0.35f);
    }

    private static Vector3 ScaleForHeight(Sprite sprite, float height)
    {
        if (sprite == null) return Vector3.one;
        return Vector3.one * (height / Mathf.Max(0.01f, sprite.bounds.size.y));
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

    private static void SetSpriteAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;
        Color color = renderer.color;
        color.a = Mathf.Clamp01(alpha);
        renderer.color = color;
    }

    private void Track(GameObject effect)
    {
        if (effect != null) liveEffects.Add(effect);
    }

    private void Release(GameObject effect)
    {
        if (effect == null) return;
        liveEffects.Remove(effect);
        Destroy(effect);
    }
}
