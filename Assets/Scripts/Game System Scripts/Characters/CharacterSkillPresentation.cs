using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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

    private sealed class PreviewVisual
    {
        public GameObject root;
        public SpriteRenderer[] renderers;
        public Color[] colors;
        public Vector3 scale;
    }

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

    public void PlayWitchDefense(int player, int blockedRows, int defenseBefore, Animator animator, GameObject defenseGaugeUi)
    {
        if (blockedRows <= 0) return;
        CharacterSkillCameraImpact.Play(player, new Color(0.72f, 0.24f, 1f), 0.82f + blockedRows * 0.08f);
        TriggerCharacter(animator, new Color(0.72f, 0.24f, 1f));
        if (defenseGaugeUi != null) StartCoroutine(PulseDefenseGaugeUi(defenseGaugeUi.transform));
        StartCoroutine(WitchDefenseRoutine(player, blockedRows, defenseBefore));
    }

    public void PlayMummyPassive(int player, Animator animator)
    {
        TriggerCharacter(animator, new Color(1f, 0.68f, 0.22f));
        StartCoroutine(MummyPassiveRoutine(player));
    }

    public void PlayMummyWarning(int attacker, int target, int highestY, Animator animator, GameObject firstPreview, GameObject secondPreview)
    {
        CharacterSkillCameraImpact.Play(attacker, new Color(1f, 0.54f, 0.18f), 1.05f);
        TriggerCharacter(animator, new Color(1f, 0.54f, 0.18f));
        Vector3 source = animator != null ? animator.transform.position : BoardCenter(attacker, 9f);
        StartCoroutine(MummyWarningRoutine(source, target, highestY, firstPreview, secondPreview));
    }

    public void PlayMummyInstalled(int target, Vector3 first, Vector3 second)
    {
        StartCoroutine(MummyInstalledRoutine(first, second));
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

    public void PlayGhostReflect(int sourcePlayer, int rows, Animator animator)
    {
        if (rows <= 0) return;
        CharacterSkillCameraImpact.Play(sourcePlayer, new Color(0.35f, 0.9f, 1f), 0.95f + Mathf.Min(rows, 5) * 0.08f);
        TriggerCharacter(animator, new Color(0.35f, 0.9f, 1f));
        StartCoroutine(GhostCourierRoutine(sourcePlayer, sourcePlayer == 1 ? 2 : 1, rows, false));
    }

    public void PlayGhostPassive(int sourcePlayer, int targetPlayer, Animator animator)
    {
        TriggerCharacter(animator, new Color(0.55f, 0.95f, 1f));
        StartCoroutine(GhostCourierRoutine(sourcePlayer, targetPlayer, 1, true));
    }

    private void TriggerCharacter(Animator animator, Color color)
    {
        if (animator == null) return;
        animator.SetTrigger("Attack");
        StartCoroutine(EmphasizeCharacter(animator.transform, color));
    }

    private IEnumerator EmphasizeCharacter(Transform character, Color color)
    {
        if (character == null) yield break;
        Vector3 originalScale = character.localScale;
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
    }

    private IEnumerator WitchDefenseRoutine(int player, int blockedRows, int defenseBefore)
    {
        Vector3 own = BoardCenter(player, 8.5f);
        Vector3 opponent = BoardCenter(player == 1 ? 2 : 1, 10.5f);
        Color attack = new Color(1f, 0.12f, 0.25f, 0.92f);
        Color defense = new Color(0.25f, 0.95f, 1f, 0.92f);

        int tokenCount = Mathf.Clamp(defenseBefore, 1, 5);
        List<GameObject> tokens = new List<GameObject>();
        List<Vector3> tokenStarts = new List<Vector3>();
        for (int i = 0; i < tokenCount; i++)
        {
            float offset = (i - (tokenCount - 1) * 0.5f) * 0.82f;
            Vector3 position = own + new Vector3(offset, -3.1f, 0f);
            tokens.Add(CreateGlow("DefenseCharge", position, 0.72f, defense, EffectSortingOrder));
            tokenStarts.Add(position);
        }

        const int attackMoteCount = 7;
        List<GameObject> attackMotes = new List<GameObject>();
        List<Vector3> attackStarts = new List<Vector3>();
        List<Vector3> attackEnds = new List<Vector3>();
        for (int i = 0; i < attackMoteCount; i++)
        {
            Vector3 start = opponent + new Vector3((i % 3 - 1) * 0.35f, (i - 3) * 0.28f, 0f);
            Vector3 end = own + new Vector3(i % 2 == 0 ? -0.7f : 0.7f, (i - 3) * 0.2f, 0f);
            attackMotes.Add(CreateGlow("IncomingAttackMote", start, 0.62f + (i % 3) * 0.12f, attack, EffectSortingOrder + 1));
            attackStarts.Add(start);
            attackEnds.Add(end);
        }

        float elapsed = 0f;
        while (elapsed < 0.52f)
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < attackMotes.Count; i++)
            {
                if (attackMotes[i] == null) continue;
                float t = EaseInOut(Mathf.Clamp01((elapsed - i * 0.025f) / 0.42f));
                Vector3 control = (attackStarts[i] + attackEnds[i]) * 0.5f + Vector3.up * (2.2f + i * 0.08f);
                attackMotes[i].transform.position = Bezier(attackStarts[i], control, attackEnds[i], t);
            }
            yield return null;
        }

        Vector3 broomStart = own + new Vector3(player == 1 ? -3.8f : 3.8f, 0.4f, 0f);
        Vector3 broomEnd = own + new Vector3(player == 1 ? 3.6f : -3.6f, 0.4f, 0f);
        GameObject broom = CreateSprite("WitchBroomSweep", witchBroom, broomStart, 5.1f, EffectSortingOrder + 4, Color.white);
        Vector3 broomScale = ScaleForHeight(witchBroom, 5.1f);
        if (broom != null)
        {
            broom.transform.rotation = Quaternion.Euler(0f, player == 1 ? 0f : 180f, player == 1 ? -18f : 18f);
            broom.transform.localScale = broomScale * 0.15f;
        }

        elapsed = 0f;
        while (elapsed < 0.58f)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / 0.58f));
            if (broom != null)
            {
                broom.transform.localScale = Vector3.Lerp(broomScale * 0.15f, broomScale, Mathf.Clamp01(t * 2.5f));
                broom.transform.position = Vector3.Lerp(broomStart, broomEnd, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.1f;
            }

            int firstConsumed = Mathf.Max(0, tokenCount - blockedRows);
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] == null) continue;
                SpriteRenderer renderer = tokens[i].GetComponent<SpriteRenderer>();
                if (i >= firstConsumed)
                {
                    float tokenT = Mathf.Clamp01((t - (i - firstConsumed) * 0.07f) / 0.68f);
                    tokens[i].transform.position = Vector3.Lerp(tokenStarts[i], own + Vector3.up * 0.5f, tokenT);
                    tokens[i].transform.localScale = Vector3.one * Mathf.Lerp(0.72f, 0.08f, tokenT);
                    SetSpriteAlpha(renderer, 1f - tokenT);
                }
                else SetSpriteAlpha(renderer, 1f - Mathf.Clamp01((t - 0.7f) / 0.3f));
            }

            for (int i = 0; i < attackMotes.Count; i++)
            {
                if (attackMotes[i] == null) continue;
                float vanish = Mathf.Clamp01((t - 0.22f - i * 0.025f) / 0.45f);
                attackMotes[i].transform.localScale *= 1f - Time.deltaTime * 4.2f;
                SetSpriteAlpha(attackMotes[i].GetComponent<SpriteRenderer>(), 1f - vanish);
            }
            yield return null;
        }

        StartCoroutine(GlowBurst(own + Vector3.up * 0.4f, new Color(0.7f, 0.3f, 1f, 1f), 4.2f, 0.42f));
        foreach (GameObject token in tokens) Release(token);
        foreach (GameObject mote in attackMotes) Release(mote);
        if (broom != null) StartCoroutine(FadeSpriteAndRelease(broom, 0.3f));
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

    private IEnumerator MummyWarningRoutine(Vector3 source, int target, int highestY, GameObject firstPreview, GameObject secondPreview)
    {
        PreviewVisual first = CapturePreview(firstPreview);
        PreviewVisual second = CapturePreview(secondPreview);
        Vector3 fallbackCenter = BoardCenter(target, Mathf.Clamp(highestY + 3f, 7f, 17f));
        Vector3 firstTarget = firstPreview != null ? firstPreview.transform.position : fallbackCenter + Vector3.left * 1.5f;
        Vector3 secondTarget = secondPreview != null ? secondPreview.transform.position : fallbackCenter + Vector3.right * 1.5f;
        Color lightColor = new Color(1f, 0.74f, 0.28f, 0.96f);

        List<GameObject> motes = new List<GameObject>();
        List<Vector3> starts = new List<Vector3>();
        List<Vector3> ends = new List<Vector3>();
        List<float> delays = new List<float>();
        for (int targetIndex = 0; targetIndex < 2; targetIndex++)
        {
            Vector3 destination = targetIndex == 0 ? firstTarget : secondTarget;
            for (int i = 0; i < 8; i++)
            {
                Vector3 start = source + new Vector3(Mathf.Sin(i * 2.1f) * 0.7f, Mathf.Cos(i * 1.7f) * 0.55f, -0.4f);
                motes.Add(CreateGlow("MummyMovingLight", start, 0.34f + (i % 3) * 0.13f, lightColor, EffectSortingOrder + 5));
                starts.Add(start);
                ends.Add(destination);
                delays.Add(targetIndex * 0.035f + i * 0.028f);
            }
        }

        float elapsed = 0f;
        const float travelDuration = 0.88f;
        while (elapsed < travelDuration)
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null) continue;
                float t = EaseInOut(Mathf.Clamp01((elapsed - delays[i]) / 0.64f));
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 control = (starts[i] + ends[i]) * 0.5f + new Vector3(side * (1.1f + (i % 4) * 0.25f), 2.8f + (i % 3) * 0.3f, 0f);
                motes[i].transform.position = Bezier(starts[i], control, ends[i], t);
                motes[i].transform.localScale = Vector3.one * Mathf.Lerp(0.22f, 0.62f, Mathf.Sin(t * Mathf.PI));
            }
            yield return null;
        }

        foreach (GameObject mote in motes) Release(mote);
        if (first != null) StartCoroutine(RevealMummyPreview(first, 1.05f));
        if (second != null) StartCoroutine(RevealMummyPreview(second, 1.05f));
        StartCoroutine(GlowBurst(firstTarget, lightColor, 2.2f, 0.4f));
        StartCoroutine(GlowBurst(secondTarget, lightColor, 2.2f, 0.4f));
    }

    private IEnumerator MummyInstalledRoutine(Vector3 first, Vector3 second)
    {
        Color linenLight = new Color(1f, 0.72f, 0.3f, 0.96f);
        StartCoroutine(GlowBurst(first, linenLight, 2.5f, 0.5f));
        StartCoroutine(GlowBurst(second, linenLight, 2.5f, 0.5f));
        yield return null;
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

    private PreviewVisual CapturePreview(GameObject preview)
    {
        if (preview == null) return null;
        PreviewVisual visual = new PreviewVisual
        {
            root = preview,
            renderers = preview.GetComponentsInChildren<SpriteRenderer>(true),
            scale = preview.transform.localScale
        };
        visual.colors = new Color[visual.renderers.Length];
        for (int i = 0; i < visual.renderers.Length; i++)
        {
            visual.colors[i] = visual.renderers[i].color;
            SetSpriteAlpha(visual.renderers[i], 0f);
        }
        preview.transform.localScale = visual.scale * 0.18f;
        return visual;
    }

    private IEnumerator RevealMummyPreview(PreviewVisual visual, float duration)
    {
        if (visual == null || visual.root == null) yield break;
        float elapsed = 0f;
        while (visual.root != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float reveal = Mathf.Clamp01(t / 0.28f);
            float overshoot = 1f + Mathf.Sin(reveal * Mathf.PI) * 0.22f;
            float pulse = 0.72f + Mathf.Sin(t * 15f) * 0.2f;
            visual.root.transform.localScale = visual.scale * Mathf.Lerp(0.18f, overshoot, EaseOut(reveal));
            for (int i = 0; i < visual.renderers.Length; i++)
            {
                if (visual.renderers[i] == null) continue;
                Color color = visual.colors[i];
                color.a *= reveal * pulse;
                visual.renderers[i].color = color;
            }
            yield return null;
        }
        if (visual.root != null) visual.root.transform.localScale = visual.scale;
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
