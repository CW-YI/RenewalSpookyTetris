using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Runtime-only presentation layer for character skills. Gameplay state is never changed here.
/// Generated sprites are loaded from Resources so they can be replaced without touching code.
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
    private Material lineMaterial;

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

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lineMaterial = new Material(shader) { name = "CharacterSkillVFX_LineMaterial" };
    }

    private void OnDestroy()
    {
        for (int i = liveEffects.Count - 1; i >= 0; i--)
            if (liveEffects[i] != null) Destroy(liveEffects[i]);
        liveEffects.Clear();
        if (lineMaterial != null) Destroy(lineMaterial);
    }

    public void PlayWitchDefense(int player, int blockedRows, int defenseBefore, Animator animator, GameObject defenseGaugeUi)
    {
        if (blockedRows <= 0) return;
        TriggerCharacter(animator, "WITCH SKILL", new Color(0.72f, 0.24f, 1f));
        if (defenseGaugeUi != null) StartCoroutine(PulseDefenseGaugeUi(defenseGaugeUi.transform));
        StartCoroutine(WitchDefenseRoutine(player, blockedRows, defenseBefore));
    }

    public void PlayMummyPassive(int player, Animator animator)
    {
        TriggerCharacter(animator, "MUMMY PASSIVE", new Color(1f, 0.68f, 0.22f));
        StartCoroutine(MummyPassiveRoutine(player));
    }

    public void PlayMummyWarning(int attacker, int target, int highestY, Animator animator)
    {
        TriggerCharacter(animator, "MUMMY SKILL", new Color(1f, 0.54f, 0.18f));
        StartCoroutine(MummyWarningRoutine(attacker, target, highestY));
    }

    public void PlayMummyInstalled(int target, Vector3 first, Vector3 second)
    {
        StartCoroutine(MummyInstalledRoutine(target, first, second));
    }

    public void DecorateMummyBlock(GameObject block, bool warningPreview)
    {
        if (block == null || mummyBandageBlock == null || block.transform.Find(MummyOverlayName) != null) return;

        GameObject overlay = new GameObject(MummyOverlayName, typeof(SpriteRenderer));
        overlay.transform.SetParent(block.transform, false);
        overlay.transform.localPosition = new Vector3(0f, 0f, -0.12f);
        overlay.transform.localRotation = Quaternion.identity;

        SpriteRenderer renderer = overlay.GetComponent<SpriteRenderer>();
        renderer.sprite = mummyBandageBlock;
        renderer.color = warningPreview ? new Color(1f, 0.58f, 0.48f, 0.78f) : Color.white;
        SpriteRenderer source = block.GetComponentInChildren<SpriteRenderer>();
        if (source != null && source != renderer)
        {
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 12;
        }
        else renderer.sortingOrder = EffectSortingOrder;

        float size = Mathf.Max(0.01f, mummyBandageBlock.bounds.size.y);
        overlay.transform.localScale = Vector3.one * (1.08f / size);
        if (warningPreview) StartCoroutine(PulsePreview(renderer, 2.05f));
    }

    public void PlayGhostReflect(int sourcePlayer, int rows, Animator animator)
    {
        if (rows <= 0) return;
        TriggerCharacter(animator, "GHOST REFLECT", new Color(0.35f, 0.9f, 1f));
        StartCoroutine(GhostCourierRoutine(sourcePlayer, sourcePlayer == 1 ? 2 : 1, rows, false));
    }

    public void PlayGhostPassive(int sourcePlayer, int targetPlayer, Animator animator)
    {
        TriggerCharacter(animator, "GHOST PASSIVE", new Color(0.55f, 0.95f, 1f));
        StartCoroutine(GhostCourierRoutine(sourcePlayer, targetPlayer, 1, true));
    }

    private void TriggerCharacter(Animator animator, string caption, Color color)
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
            StartCoroutine(EmphasizeCharacter(animator.transform, color));
            Vector3 labelPosition = animator.transform.position + Vector3.up * 2.15f;
            StartCoroutine(FloatText(caption, labelPosition, color, 0.85f, 0.75f));
        }
    }

    private IEnumerator EmphasizeCharacter(Transform character, Color color)
    {
        if (character == null) yield break;
        Vector3 originalScale = character.localScale;
        GameObject halo = CreateRing("CharacterSkillHalo", character.position, 1.25f, 0.13f, color, EffectSortingOrder - 1);
        float elapsed = 0f;
        while (character != null && elapsed < characterEmphasisDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / characterEmphasisDuration);
            float envelope = Mathf.Sin(t * Mathf.PI);
            character.localScale = Vector3.LerpUnclamped(originalScale, originalScale * characterEmphasisScale, envelope);
            if (halo != null)
            {
                halo.transform.position = character.position;
                halo.transform.localScale = Vector3.one * (0.75f + t * 0.65f);
                SetLineAlpha(halo.GetComponent<LineRenderer>(), 1f - t);
            }
            yield return null;
        }
        if (character != null) character.localScale = originalScale;
        Release(halo);
    }

    private IEnumerator WitchDefenseRoutine(int player, int blockedRows, int defenseBefore)
    {
        Vector3 own = BoardCenter(player, 8.5f);
        Vector3 opponent = BoardCenter(player == 1 ? 2 : 1, 10.5f);
        Color violet = new Color(0.66f, 0.18f, 1f, 1f);
        Color attack = new Color(1f, 0.12f, 0.25f, 1f);
        Color defense = new Color(0.25f, 0.95f, 1f, 1f);

        StartCoroutine(FloatText("DEFENSE " + defenseBefore + " > " + (defenseBefore - blockedRows),
            own + Vector3.up * 5.3f, defense, 1.45f, 0.95f));

        int tokenCount = Mathf.Clamp(blockedRows, 1, 5);
        List<GameObject> tokens = new List<GameObject>();
        for (int i = 0; i < tokenCount; i++)
        {
            float offset = (i - (tokenCount - 1) * 0.5f) * 0.82f;
            GameObject token = CreateRing("DefenseToken", own + new Vector3(offset, -3.1f, 0f), 0.34f, 0.11f,
                defense, EffectSortingOrder);
            tokens.Add(token);
        }

        GameObject incoming = CreateRibbon("IncomingAttack", opponent, own, attack, 0.2f, 34, 2.1f);
        LineRenderer incomingLine = incoming != null ? incoming.GetComponent<LineRenderer>() : null;
        float elapsed = 0f;
        while (elapsed < 0.46f)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / 0.46f));
            if (incomingLine != null) DrawBezier(incomingLine, opponent, (opponent + own) * 0.5f + Vector3.up * 3.2f, Vector3.Lerp(opponent, own, t), 34, t * 4f);
            yield return null;
        }

        GameObject broom = CreateSprite("WitchBroomSweep", witchBroom, own + new Vector3(player == 1 ? -3.8f : 3.8f, 0.4f, 0f),
            5.1f, EffectSortingOrder + 4, Color.white);
        if (broom != null)
        {
            broom.transform.rotation = Quaternion.Euler(0f, player == 1 ? 0f : 180f, player == 1 ? -18f : 18f);
            broom.transform.localScale *= 0.15f;
        }

        Vector3 broomTarget = own + new Vector3(player == 1 ? 3.6f : -3.6f, 0.4f, 0f);
        elapsed = 0f;
        while (elapsed < 0.56f)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / 0.56f));
            if (broom != null)
            {
                Vector3 targetScale = ScaleForHeight(witchBroom, 5.1f);
                broom.transform.localScale = Vector3.Lerp(targetScale * 0.15f, targetScale, Mathf.Clamp01(t * 2.5f));
                broom.transform.position = Vector3.Lerp(own + new Vector3(player == 1 ? -3.8f : 3.8f, 0.4f, 0f), broomTarget, t)
                                           + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.1f;
            }
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] == null) continue;
                float tokenT = Mathf.Clamp01((t - i * 0.07f) / 0.65f);
                tokens[i].transform.position = Vector3.Lerp(tokens[i].transform.position, own + Vector3.up * 0.5f, tokenT);
                tokens[i].transform.localScale = Vector3.one * (1f - tokenT * 0.85f);
                SetLineAlpha(tokens[i].GetComponent<LineRenderer>(), 1f - tokenT);
            }
            if (incomingLine != null) SetLineAlpha(incomingLine, 1f - Mathf.Clamp01((t - 0.3f) / 0.4f));
            yield return null;
        }

        GameObject burst = CreateRing("WitchBlockBurst", own + Vector3.up * 0.4f, 0.8f, 0.24f, violet, EffectSortingOrder + 5);
        StartCoroutine(ExpandAndFadeRing(burst, 3.4f, 0.45f));
        StartCoroutine(FloatText("BLOCK  -" + blockedRows + " LINE", own + Vector3.up * 2.4f, defense, 1.15f, 1.1f));

        foreach (GameObject token in tokens) Release(token);
        Release(incoming);
        if (broom != null) StartCoroutine(FadeSpriteAndRelease(broom, 0.35f));
    }

    private IEnumerator MummyPassiveRoutine(int player)
    {
        Vector3 center = BoardCenter(player, 7.5f);
        Color bandage = new Color(1f, 0.78f, 0.42f, 1f);
        StartCoroutine(FloatText("PASSIVE  •  SEALED BOARD", center + Vector3.up * 5.7f, bandage, 1.55f, 0.9f));

        float left = player == 1 ? 9f : 32f;
        float right = player == 1 ? 18f : 41f;
        float bottom = 3f;
        float top = player == 1 ? Player1_TetrisBlock.height - 1f : Player2_TetrisBlock.height - 1f;
        GameObject outline = CreatePolyline("MummyPassiveSeal", new[]
        {
            new Vector3(left, top, 0f), new Vector3(left, bottom, 0f), new Vector3(right, bottom, 0f),
            new Vector3(right, top, 0f)
        }, bandage, 0.22f, false, EffectSortingOrder);
        if (outline != null) StartCoroutine(FadeLineAndRelease(outline, 1.45f, 0.55f));
        yield return null;
    }

    private IEnumerator MummyWarningRoutine(int attacker, int target, int highestY)
    {
        Vector3 targetCenter = BoardCenter(target, Mathf.Clamp(highestY + 3f, 7f, 17f));
        Vector3 attackerCenter = BoardCenter(attacker, 11f);
        Color linen = new Color(1f, 0.8f, 0.5f, 0.96f);
        Color warning = new Color(1f, 0.22f, 0.14f, 1f);

        StartCoroutine(FloatText("BANDAGE WARNING  •  x2", targetCenter + Vector3.up * 3f, warning, 2f, 1f));
        List<GameObject> ribbons = new List<GameObject>();
        for (int i = 0; i < 3; i++)
        {
            Vector3 end = targetCenter + new Vector3((i - 1) * 2.1f, (i % 2 == 0 ? 0.55f : -0.45f), 0f);
            GameObject ribbon = CreateRibbon("MummyBandageRibbon", attackerCenter, end, linen, 0.16f + i * 0.025f, 30, i * 1.3f);
            ribbons.Add(ribbon);
        }

        float elapsed = 0f;
        while (elapsed < 1.9f)
        {
            elapsed += Time.deltaTime;
            float pulse = 0.55f + Mathf.Sin(elapsed * 14f) * 0.25f;
            foreach (GameObject ribbon in ribbons)
                if (ribbon != null) SetLineAlpha(ribbon.GetComponent<LineRenderer>(), pulse * (1f - Mathf.Clamp01((elapsed - 1.55f) / 0.35f)));
            yield return null;
        }
        foreach (GameObject ribbon in ribbons) Release(ribbon);
    }

    private IEnumerator MummyInstalledRoutine(int target, Vector3 first, Vector3 second)
    {
        Color linen = new Color(1f, 0.72f, 0.3f, 1f);
        GameObject ring1 = CreateRing("MummyInstallFlash", first, 0.5f, 0.18f, linen, EffectSortingOrder + 3);
        GameObject ring2 = CreateRing("MummyInstallFlash", second, 0.5f, 0.18f, linen, EffectSortingOrder + 3);
        StartCoroutine(ExpandAndFadeRing(ring1, 2.2f, 0.55f));
        StartCoroutine(ExpandAndFadeRing(ring2, 2.2f, 0.55f));
        StartCoroutine(FloatText("OBSTRUCTION INSTALLED", (first + second) * 0.5f + Vector3.up * 1.5f, linen, 1.15f, 0.85f));
        yield return null;
    }

    private IEnumerator GhostCourierRoutine(int sourcePlayer, int targetPlayer, int rows, bool passive)
    {
        Vector3 start = BoardCenter(sourcePlayer, 8f) + new Vector3(sourcePlayer == 1 ? 2.8f : -2.8f, -1.8f, 0f);
        Vector3 end = BoardCenter(targetPlayer, 10.5f);
        Color spectral = new Color(0.35f, 0.95f, 1f, 1f);
        Color attack = new Color(1f, 0.18f, 0.32f, 1f);
        string sourceCaption = passive ? "SAME ATTACK!  +1 LINE" : "INCOMING  x" + rows;
        string targetCaption = passive ? "+1 ATTACK LINE" : "REFLECT  x" + rows;
        StartCoroutine(FloatText(sourceCaption, start + Vector3.up * 3f, passive ? spectral : attack, 1.35f, 0.9f));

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

        GameObject trail = CreateRibbon("GhostTransferTrail", start, end, spectral, 0.12f, 36, 0.6f);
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

        GameObject impact = CreateRing("GhostAttackArrival", end, 0.65f, 0.2f, passive ? spectral : attack, EffectSortingOrder + 5);
        StartCoroutine(ExpandAndFadeRing(impact, 3f, 0.5f));
        StartCoroutine(FloatText(targetCaption, end + Vector3.up * 2.35f, passive ? spectral : attack, 1.25f, 1f));
        Release(trail);
        foreach (GameObject courier in couriers)
            if (courier != null) StartCoroutine(FadeSpriteAndRelease(courier, 0.28f));
    }

    private IEnumerator PulsePreview(SpriteRenderer renderer, float duration)
    {
        float elapsed = 0f;
        while (renderer != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            Color color = renderer.color;
            color.a = 0.42f + Mathf.PingPong(elapsed * 2.8f, 0.5f);
            renderer.color = color;
            yield return null;
        }
    }

    private IEnumerator PulseDefenseGaugeUi(Transform gaugeUi)
    {
        if (gaugeUi == null) yield break;
        Vector3 originalScale = gaugeUi.localScale;
        UnityEngine.UI.Graphic[] graphics = gaugeUi.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
        Color[] originalColors = new Color[graphics.Length];
        for (int i = 0; i < graphics.Length; i++) originalColors[i] = graphics[i].color;

        const float duration = 0.72f;
        float elapsed = 0f;
        while (gaugeUi != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float pulse = Mathf.Sin(t * Mathf.PI);
            gaugeUi.localScale = originalScale * (1f + pulse * 0.28f);
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] == null) continue;
                graphics[i].color = Color.Lerp(originalColors[i], new Color(0.45f, 0.95f, 1f, originalColors[i].a), pulse * 0.78f);
            }
            yield return null;
        }

        if (gaugeUi != null) gaugeUi.localScale = originalScale;
        for (int i = 0; i < graphics.Length; i++)
            if (graphics[i] != null) graphics[i].color = originalColors[i];
    }

    private IEnumerator FloatText(string content, Vector3 position, Color color, float duration, float size)
    {
        GameObject textObject = new GameObject("SkillCaption", typeof(RectTransform), typeof(TextMeshPro));
        Track(textObject);
        textObject.transform.position = position;
        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        text.text = content;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 5.6f;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.outlineColor = new Color32(22, 8, 35, 255);
        text.outlineWidth = 0.28f;
        text.rectTransform.sizeDelta = new Vector2(16f, 2.4f);
        text.rectTransform.localScale = Vector3.one * size;
        text.renderer.sortingOrder = EffectSortingOrder + 15;

        float elapsed = 0f;
        Vector3 start = position;
        while (text != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            text.transform.position = start + Vector3.up * (0.55f * t);
            Color current = color;
            current.a = t < 0.18f ? t / 0.18f : 1f - Mathf.Clamp01((t - 0.72f) / 0.28f);
            text.color = current;
            yield return null;
        }
        Release(textObject);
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

    private GameObject CreateRing(string name, Vector3 position, float radius, float width, Color color, int sortingOrder)
    {
        GameObject ring = new GameObject(name, typeof(LineRenderer));
        Track(ring);
        ring.transform.position = position;
        LineRenderer line = ConfigureLine(ring.GetComponent<LineRenderer>(), color, width, sortingOrder);
        const int points = 40;
        line.positionCount = points;
        line.loop = true;
        line.useWorldSpace = false;
        for (int i = 0; i < points; i++)
        {
            float angle = i / (float)points * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
        }
        return ring;
    }

    private GameObject CreateRibbon(string name, Vector3 start, Vector3 end, Color color, float width, int points, float phase)
    {
        GameObject ribbon = new GameObject(name, typeof(LineRenderer));
        Track(ribbon);
        LineRenderer line = ConfigureLine(ribbon.GetComponent<LineRenderer>(), color, width, EffectSortingOrder);
        Vector3 control = (start + end) * 0.5f + Vector3.up * 3.4f;
        DrawBezier(line, start, control, end, points, phase);
        return ribbon;
    }

    private GameObject CreatePolyline(string name, Vector3[] points, Color color, float width, bool loop, int sortingOrder)
    {
        GameObject polyline = new GameObject(name, typeof(LineRenderer));
        Track(polyline);
        LineRenderer line = ConfigureLine(polyline.GetComponent<LineRenderer>(), color, width, sortingOrder);
        line.positionCount = points.Length;
        line.loop = loop;
        line.SetPositions(points);
        return polyline;
    }

    private LineRenderer ConfigureLine(LineRenderer line, Color color, float width, int sortingOrder)
    {
        if (lineMaterial != null) line.sharedMaterial = lineMaterial;
        line.useWorldSpace = true;
        line.numCapVertices = 5;
        line.numCornerVertices = 4;
        line.startWidth = width;
        line.endWidth = width * 0.62f;
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = sortingOrder;
        return line;
    }

    private static void DrawBezier(LineRenderer line, Vector3 start, Vector3 control, Vector3 end, int points, float phase)
    {
        if (line == null) return;
        line.positionCount = points;
        for (int i = 0; i < points; i++)
        {
            float t = points <= 1 ? 0f : i / (float)(points - 1);
            Vector3 point = Bezier(start, control, end, t);
            point += Vector3.up * Mathf.Sin(t * Mathf.PI * 5f + phase) * Mathf.Sin(t * Mathf.PI) * 0.22f;
            line.SetPosition(i, point);
        }
    }

    private IEnumerator ExpandAndFadeRing(GameObject ring, float targetScale, float duration)
    {
        if (ring == null) yield break;
        float elapsed = 0f;
        while (ring != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, targetScale, EaseOut(t));
            SetLineAlpha(ring.GetComponent<LineRenderer>(), 1f - t);
            yield return null;
        }
        Release(ring);
    }

    private IEnumerator FadeLineAndRelease(GameObject lineObject, float hold, float fade)
    {
        if (lineObject == null) yield break;
        yield return new WaitForSeconds(hold);
        float elapsed = 0f;
        LineRenderer line = lineObject.GetComponent<LineRenderer>();
        while (lineObject != null && elapsed < fade)
        {
            elapsed += Time.deltaTime;
            SetLineAlpha(line, 1f - Mathf.Clamp01(elapsed / fade));
            yield return null;
        }
        Release(lineObject);
    }

    private IEnumerator FadeSpriteAndRelease(GameObject spriteObject, float duration)
    {
        if (spriteObject == null) yield break;
        SpriteRenderer renderer = spriteObject.GetComponent<SpriteRenderer>();
        float elapsed = 0f;
        while (renderer != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            Color color = renderer.color;
            color.a = 1f - Mathf.Clamp01(elapsed / duration);
            renderer.color = color;
            yield return null;
        }
        Release(spriteObject);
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
        float spriteHeight = Mathf.Max(0.01f, sprite.bounds.size.y);
        return Vector3.one * (height / spriteHeight);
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
