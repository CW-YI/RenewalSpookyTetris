using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 드라큘라 액티브 전용 연출. 제거되는 자신의 쓰레기 줄이 박쥐떼로 흩어져
/// 상대 보드로 날아간 뒤, 그 자리에서 다시 쓰레기 줄로 뭉친다.
/// </summary>
public sealed class DraculaBatSkillVFX : MonoBehaviour
{
    private const int EffectSortingOrder = 32740;
    private const float BatWorldHeight = 1.35f;
    private const float FlapFrameInterval = 0.055f;
    private const float ScatterDuration = 0.4f;
    private const float TravelDuration = 1.3f;
    private const float ConvergeDuration = 0.4f;

    // 패시브(부활, 흡혈 컨셉) 연출 타이밍
    private const float FreezeDuration = 0.55f;
    private const float RowStagger = 0.18f;
    private const float DripDuration = 0.8f;
    private const float DripFallDistance = 2.6f;
    private const int DripSortingOrder = 32738;

    private static readonly Color SourceImpactColor = new Color(0.55f, 0.05f, 0.12f, 1f);
    private static readonly Color TargetImpactColor = new Color(0.68f, 0.08f, 0.16f, 1f);
    private static readonly Color RevivalImpactColor = new Color(0.95f, 0.1f, 0.3f, 1f);
    private static readonly Color BloodColor = new Color(0.62f, 0.02f, 0.05f, 1f);
    private static readonly Color EmphasisGlowColor = new Color(0.78f, 0.06f, 0.18f, 1f);

    // 임팩트 보강 연출 타이밍
    private const float CharacterEmphasisDuration = 0.75f;
    private const float CharacterEmphasisScale = 1.38f;

    // 그리드 중앙 날개 펼치기(unfurl) 연출 타이밍
    private const float UnfurlWorldHeight = 15f;
    private const float UnfurlFrameInterval = 0.14f;
    private const float UnfurlHoldDuration = 0.16f;
    private const float UnfurlFadeDuration = 0.35f;

    [Header("박쥐 기울기/모양 3종 (날갯짓 프레임으로 순환 재생)")]
    [SerializeField] private Sprite[] batSprites = new Sprite[3];

    [Header("박쥐 날개 펼치기 4종 (그리드 중앙 등장 연출, 0=접힘 ~ 3=완전히 펼침)")]
    [SerializeField] private Sprite[] batUnfurlSprites = new Sprite[4];

    private readonly List<GameObject> liveBats = new List<GameObject>();
    private readonly Dictionary<Transform, Vector3> emphasisBaseScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> emphasisRoutines = new Dictionary<Transform, Coroutine>();
    private bool missingSpritesReported;
    private Texture2D bloodDropTexture;
    private Sprite bloodDropSprite;
    private Texture2D glowTexture;
    private Sprite glowSprite;

    private sealed class Bat
    {
        public GameObject root;
        public Transform art;
        public SpriteRenderer spriteRenderer;
        public float flapTimer;
        public int flapIndex;
        public bool mirrored;
        public float bobPhase;
        public float bobSpeed;
    }

    private void Awake()
    {
        CreateGlowSprite();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < liveBats.Count; i++) if (liveBats[i] != null) Destroy(liveBats[i]);
        liveBats.Clear();
        if (bloodDropSprite != null) Destroy(bloodDropSprite);
        if (bloodDropTexture != null) Destroy(bloodDropTexture);

        foreach (KeyValuePair<Transform, Vector3> entry in emphasisBaseScales)
            if (entry.Key != null) entry.Key.localScale = entry.Value;
        emphasisBaseScales.Clear();
        emphasisRoutines.Clear();

        if (glowSprite != null) Destroy(glowSprite);
        if (glowTexture != null) Destroy(glowTexture);
    }

    /// <param name="sourcePositions">제거되는 줄에서 실제 블록이 있던 칸들의 월드 좌표.</param>
    /// <param name="targetPositions">상대 판에 새로 생길 줄의 모든 칸 월드 좌표 (빈 칸 없이 전부).</param>
    /// <param name="onSourceCleared">박쥐가 뜨는 즉시 호출 — 실제로 줄을 제거한다.</param>
    /// <param name="onTargetFilled">박쥐가 도착한 즉시 호출 — 실제로 상대 판에 줄을 채운다.</param>
    public void PlayActive(
        int sourcePlayer,
        int targetPlayer,
        List<Vector3> sourcePositions,
        List<Vector3> targetPositions,
        Action onSourceCleared,
        Action onTargetFilled,
        Transform casterTransform)
    {
        if (!HasAllSprites() || sourcePositions == null || sourcePositions.Count == 0 || targetPositions == null || targetPositions.Count == 0)
        {
            if (!HasAllSprites() && !missingSpritesReported)
            {
                Debug.LogError("[DraculaBatSkillVFX] 박쥐 스프라이트 3종이 모두 필요합니다.", this);
                missingSpritesReported = true;
            }
            onSourceCleared?.Invoke();
            onTargetFilled?.Invoke();
            return;
        }

        StartCoroutine(ActiveRoutine(sourcePlayer, targetPlayer, sourcePositions, targetPositions, onSourceCleared, onTargetFilled, casterTransform));
    }

    private bool HasAllSprites()
    {
        if (batSprites == null || batSprites.Length < 3) return false;
        for (int i = 0; i < 3; i++) if (batSprites[i] == null) return false;
        return true;
    }

    /// <summary>
    /// 드라큘라 패시브(부활) 전용 연출 그룹. 한 그룹(조작 중이던 조각, 또는 한 줄)이 화면에서
    /// 사라지는 순간 <see cref="OnCleared"/>가 호출되어 실제 그리드/조각을 정리한다.
    /// </summary>
    public sealed class MeltGroup
    {
        public List<Vector3> Positions;
        public Action OnCleared;
    }

    /// <summary>
    /// 드라큘라 패시브(부활) 전용 연출 — 박쥐가 아닌 흡혈(피) 컨셉.
    /// 게임오버가 된 순간 그대로 잠깐 정지했다가, 위에서 아래 순서로 블록이 핏방울처럼
    /// 녹아 흘러내리며 사라진다. "확실히 부활했다"는 걸 알 수 있도록 느리고 뚜렷하게 진행된다.
    /// </summary>
    /// <param name="groups">위(조작 중이던 조각)부터 아래(각 줄) 순서로 녹아내릴 그룹들.</param>
    /// <param name="onComplete">연출이 완전히 끝난 뒤 호출 — 새 조각을 스폰하는 등 후속 처리용.</param>
    public void PlayRevivalVfx(int player, List<MeltGroup> groups, Action onComplete)
    {
        if (groups == null || groups.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        StartCoroutine(RevivalRoutine(player, groups, onComplete));
    }

    private IEnumerator RevivalRoutine(int player, List<MeltGroup> groups, Action onComplete)
    {
        // 1단계: 게임오버가 된 그 순간 상태로 잠깐 정지 — 무슨 일이 있었는지 눈에 들어오게 한다.
        CharacterSkillCameraImpact.Play(player, RevivalImpactColor, 0.35f, showBorder: false, showFlash: false);
        yield return new WaitForSeconds(FreezeDuration);

        // 2단계: 위에서 아래로, 줄마다 조금씩 시차를 두고 핏방울처럼 녹아 흘러내린다.
        // 각 그룹의 실제 제거(OnCleared)는 그 그룹의 드립 이펙트가 나타나는 순간 함께 처리된다.
        for (int g = 0; g < groups.Count; g++)
        {
            MeltGroup group = groups[g];
            if (group.Positions == null || group.Positions.Count == 0)
            {
                group.OnCleared?.Invoke();
                continue;
            }

            List<GameObject> drips = new List<GameObject>(group.Positions.Count);
            foreach (Vector3 pos in group.Positions) drips.Add(CreateDrip(pos));

            group.OnCleared?.Invoke();
            StartCoroutine(MeltDripGroup(drips));

            if (g < groups.Count - 1) yield return new WaitForSeconds(RowStagger);
        }

        // 마지막 줄의 드립이 다 흘러내려 사라질 때까지 기다린 뒤 마무리 임팩트.
        yield return new WaitForSeconds(DripDuration);

        CharacterSkillCameraImpact.Play(player, RevivalImpactColor, 0.95f, showBorder: false, showFlash: true);
        onComplete?.Invoke();
    }

    private IEnumerator MeltDripGroup(List<GameObject> drips)
    {
        int count = drips.Count;
        Vector3[] startPositions = new Vector3[count];
        for (int i = 0; i < count; i++) startPositions[i] = drips[i] != null ? drips[i].transform.position : Vector3.zero;

        float elapsed = 0f;
        while (elapsed < DripDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / DripDuration);
            float stretchT = Mathf.Clamp01(t / 0.55f);
            float fadeT = Mathf.Clamp01((t - 0.45f) / 0.55f);
            float fallDistance = Mathf.Lerp(0f, DripFallDistance, EaseIn(t));

            for (int i = 0; i < count; i++)
            {
                GameObject drip = drips[i];
                if (drip == null) continue;

                drip.transform.position = startPositions[i] + Vector3.down * fallDistance;

                float scaleX = Mathf.Lerp(1f, 0.28f, stretchT) * Mathf.Lerp(1f, 0f, fadeT);
                float scaleY = Mathf.Lerp(1f, 1.6f, stretchT) * Mathf.Lerp(1f, 0.2f, fadeT);
                drip.transform.localScale = new Vector3(scaleX, scaleY, 1f);

                SetSpriteAlpha(drip, 1f - fadeT);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++) if (drips[i] != null) Destroy(drips[i]);
    }

    private IEnumerator ActiveRoutine(
        int sourcePlayer,
        int targetPlayer,
        List<Vector3> sourcePositions,
        List<Vector3> targetPositions,
        Action onSourceCleared,
        Action onTargetFilled,
        Transform casterTransform)
    {
        bool flyRight = AverageX(targetPositions) >= AverageX(sourcePositions);
        int batCount = targetPositions.Count;

        Vector3[] spawnPositions = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
            spawnPositions[i] = sourcePositions[i % sourcePositions.Count];

        // 예고: 캐릭터 강조 연출 — 이 시점엔 블록이 그대로 남아 있는다.
        TriggerCharacterEmphasis(casterTransform);
        yield return HeroBatUnfurl(sourcePlayer, spawnPositions[0]);

        // 히어로 박쥐가 화면을 다 가로지른 뒤에야 실제 블록이 사라지고 박쥐떼로 바뀐다.
        onSourceCleared?.Invoke();
        CharacterSkillCameraImpact.Play(sourcePlayer, SourceImpactColor, 0.6f, showBorder: false, showFlash: true);
        Bat[] bats = new Bat[batCount];
        for (int i = 0; i < batCount; i++) bats[i] = CreateBat(spawnPositions[i], flyRight);

        // 1단계: 사방으로 흩어지며 날갯짓 시작
        Vector3[] scatterTargets = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
        {
            Vector2 dir = UnityEngine.Random.insideUnitCircle;
            scatterTargets[i] = spawnPositions[i] + new Vector3(dir.x, Mathf.Abs(dir.y) + 0.25f, 0f) * UnityEngine.Random.Range(0.5f, 1.0f);
        }
        float elapsed = 0f;
        while (elapsed < ScatterDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / ScatterDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                bats[i].root.transform.position = Vector3.Lerp(spawnPositions[i], scatterTargets[i], t);
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        // 2단계: 곡선을 그리며 상대 보드로 비행
        Vector3[] flightStarts = new Vector3[batCount];
        Vector3[] flightControls = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
        {
            flightStarts[i] = bats[i].root != null ? bats[i].root.transform.position : scatterTargets[i];
            Vector3 mid = Vector3.Lerp(flightStarts[i], targetPositions[i], 0.5f) + Vector3.up * UnityEngine.Random.Range(2.2f, 3.8f);
            flightControls[i] = mid;
        }
        elapsed = 0f;
        while (elapsed < TravelDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / TravelDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                Vector3 basePos = Bezier(flightStarts[i], flightControls[i], targetPositions[i], t);
                float bob = Mathf.Sin(Time.time * 7f + bats[i].bobPhase) * bats[i].bobSpeed * (1f - t);
                bats[i].root.transform.position = basePos + Vector3.up * bob;
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        // 3단계: 목표 지점에 모여들며 작아진다
        Vector3[] convergeStarts = new Vector3[batCount];
        for (int i = 0; i < batCount; i++) convergeStarts[i] = bats[i].root != null ? bats[i].root.transform.position : targetPositions[i];
        elapsed = 0f;
        while (elapsed < ConvergeDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / ConvergeDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                bats[i].root.transform.position = Vector3.Lerp(convergeStarts[i], targetPositions[i], t);
                bats[i].root.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, t);
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        onTargetFilled?.Invoke();
        CharacterSkillCameraImpact.Play(targetPlayer, TargetImpactColor, 0.65f, showBorder: false, showFlash: false);

        for (int i = 0; i < batCount; i++) DestroyBat(bats[i]);
    }

    private Bat CreateBat(Vector3 position, bool mirrored)
    {
        GameObject root = new GameObject("DraculaBat");
        root.transform.position = position;
        root.transform.localScale = Vector3.one;
        SetFrontGameplayLayer(root);

        GameObject artObject = new GameObject("BatArt", typeof(SpriteRenderer));
        artObject.transform.SetParent(root.transform, false);
        SetFrontGameplayLayer(artObject);
        SpriteRenderer renderer = artObject.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = EffectSortingOrder;
        renderer.color = Color.white;

        Bat bat = new Bat
        {
            root = root,
            art = artObject.transform,
            spriteRenderer = renderer,
            flapTimer = 0f,
            flapIndex = UnityEngine.Random.Range(0, batSprites.Length),
            mirrored = mirrored,
            bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
            bobSpeed = UnityEngine.Random.Range(0.18f, 0.32f)
        };
        SetFrame(bat, bat.flapIndex);

        liveBats.Add(root);
        return bat;
    }

    private void UpdateFlap(Bat bat)
    {
        bat.flapTimer += Time.deltaTime;
        if (bat.flapTimer < FlapFrameInterval) return;
        bat.flapTimer = 0f;
        SetFrame(bat, (bat.flapIndex + 1) % batSprites.Length);
    }

    private void SetFrame(Bat bat, int frameIndex)
    {
        if (bat.spriteRenderer == null || bat.art == null) return;
        Sprite frame = batSprites[frameIndex];
        bat.spriteRenderer.sprite = frame;
        float scale = BatWorldHeight / Mathf.Max(0.01f, frame.bounds.size.y);
        bat.art.localScale = new Vector3(bat.mirrored ? -scale : scale, scale, 1f);
        bat.flapIndex = frameIndex;
    }

    private void DestroyBat(Bat bat)
    {
        if (bat.root == null) return;
        liveBats.Remove(bat.root);
        Destroy(bat.root);
    }

    private bool HasUnfurlSprites()
    {
        if (batUnfurlSprites == null || batUnfurlSprites.Length < 4) return false;
        for (int i = 0; i < 4; i++) if (batUnfurlSprites[i] == null) return false;
        return true;
    }

    /// <summary>
    /// 그리드 중앙에 날개를 접은 큰 박쥐가 나타나 애니메이션 프레임(0~3)을 따라 날개를
    /// 크게 펼친다. 완전히 펼쳐지는 순간 카메라가 흔들리고, 곧이어 투명하게 페이드아웃되어
    /// 사라진다 — 실제 판정과는 무관한 시선 유도용 연출.
    /// </summary>
    private IEnumerator HeroBatUnfurl(int sourcePlayer, Vector3 fallbackPosition)
    {
        if (!HasUnfurlSprites()) yield break;

        Vector3 center = SceneCenter(fallbackPosition);

        GameObject root = new GameObject("DraculaBatUnfurl");
        root.transform.position = center;
        root.transform.localScale = Vector3.one;
        SetFrontGameplayLayer(root);

        GameObject artObject = new GameObject("BatUnfurlArt", typeof(SpriteRenderer));
        artObject.transform.SetParent(root.transform, false);
        SetFrontGameplayLayer(artObject);
        SpriteRenderer renderer = artObject.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = EffectSortingOrder;
        renderer.color = Color.white;

        // 프레임마다 세로 높이는 동일하게 맞추고 각 스프라이트 고유 비율에 맡겨서, 접힌
        // 상태부터 이미 크게 보이면서 날개가 펼쳐질수록 가로 폭만 넓어지도록 한다.
        for (int frame = 0; frame < batUnfurlSprites.Length; frame++)
        {
            Sprite sprite = batUnfurlSprites[frame];
            if (sprite == null) continue;
            renderer.sprite = sprite;
            float scale = UnfurlWorldHeight / Mathf.Max(0.01f, sprite.bounds.size.y);
            artObject.transform.localScale = new Vector3(scale, scale, 1f);
            yield return new WaitForSeconds(UnfurlFrameInterval);
        }

        // 날개가 완전히 펼쳐진 마지막 프레임 순간 카메라 흔들림.
        CharacterSkillCameraImpact.Play(sourcePlayer, SourceImpactColor, 0.85f, showBorder: false, showFlash: true);
        yield return new WaitForSeconds(UnfurlHoldDuration);

        float elapsed = 0f;
        while (elapsed < UnfurlFadeDuration)
        {
            elapsed += Time.deltaTime;
            Color color = renderer.color;
            color.a = 1f - Mathf.Clamp01(elapsed / UnfurlFadeDuration);
            renderer.color = color;
            yield return null;
        }

        Destroy(root);
    }

    // 시전자가 P1이든 P2든 상관없이, 두 보드 사이 화면 정중앙(달 그래픽이 있는 자리)에
    // 등장하도록 두 보드를 함께 아우르는 가로 범위의 중점을 쓴다.
    private static Vector3 SceneCenter(Vector3 fallback)
    {
        float left = Player1_TetrisBlock.leftMostXAxis;
        float right = Player2_TetrisBlock.width;
        float bottom = Player1_TetrisBlock.bottomHeight;
        float top = Player1_TetrisBlock.height;
        if (right <= left) return fallback;
        return new Vector3((left + right) * 0.5f, (bottom + top) * 0.5f, fallback.z);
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
        Vector3 originalScale = emphasisBaseScales[character];
        GameObject glow = CreateGlow("DraculaCharacterGlow", character.position, 3.4f, EmphasisGlowColor, EffectSortingOrder - 1);
        SpriteRenderer glowRenderer = glow != null ? glow.GetComponent<SpriteRenderer>() : null;
        float elapsed = 0f;
        while (character != null && elapsed < CharacterEmphasisDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / CharacterEmphasisDuration);
            float envelope = Mathf.Sin(t * Mathf.PI);
            character.localScale = Vector3.LerpUnclamped(originalScale, originalScale * CharacterEmphasisScale, envelope);
            if (glow != null)
            {
                glow.transform.position = character.position;
                glow.transform.localScale = Vector3.one * Mathf.Lerp(2.2f, 4.4f, t);
                SetGlowAlpha(glowRenderer, envelope * 0.72f);
            }
            yield return null;
        }
        if (character != null) character.localScale = originalScale;
        if (glow != null) Destroy(glow);
        emphasisRoutines.Remove(character);
    }

    private GameObject CreateGlow(string objectName, Vector3 position, float worldHeight, Color color, int sortingOrder)
    {
        if (glowSprite == null) return null;
        GameObject glow = new GameObject(objectName, typeof(SpriteRenderer));
        SetFrontGameplayLayer(glow);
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
            name = "DraculaRuntimeGlow",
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
        glowSprite.name = "DraculaRuntimeGlowSprite";
    }

    private static void SetGlowAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;
        Color color = renderer.color;
        color.a = Mathf.Clamp01(alpha);
        renderer.color = color;
    }

    private GameObject CreateDrip(Vector3 position)
    {
        CreateBloodDropSprite();
        if (bloodDropSprite == null) return null;

        GameObject drip = new GameObject("DraculaBloodDrip", typeof(SpriteRenderer));
        SetFrontGameplayLayer(drip);
        drip.transform.position = position;
        SpriteRenderer renderer = drip.GetComponent<SpriteRenderer>();
        renderer.sprite = bloodDropSprite;
        renderer.color = BloodColor;
        renderer.sortingOrder = DripSortingOrder;
        drip.transform.localScale = Vector3.one * (BatWorldHeight / Mathf.Max(0.01f, bloodDropSprite.bounds.size.y));
        return drip;
    }

    private void CreateBloodDropSprite()
    {
        if (bloodDropSprite != null) return;
        const int size = 64;
        bloodDropTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "DraculaRuntimeBloodDrop",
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
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 1.4f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        bloodDropTexture.SetPixels(pixels);
        bloodDropTexture.Apply(false, true);
        bloodDropSprite = Sprite.Create(bloodDropTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        bloodDropSprite.name = "DraculaRuntimeBloodDropSprite";
    }

    private static void SetSpriteAlpha(GameObject go, float alpha)
    {
        if (go == null) return;
        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        if (renderer == null) return;
        Color color = renderer.color;
        color.a = alpha;
        renderer.color = color;
    }

    private static float AverageX(List<Vector3> positions)
    {
        if (positions == null || positions.Count == 0) return 0f;
        float sum = 0f;
        for (int i = 0; i < positions.Count; i++) sum += positions[i].x;
        return sum / positions.Count;
    }

    private static Vector3 Bezier(Vector3 start, Vector3 control, Vector3 end, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }

    private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);
    private static float EaseIn(float t) => t * t;
    private static float EaseInOut(float t) => t * t * (3f - 2f * t);

    private static void SetFrontGameplayLayer(GameObject target)
    {
        if (target == null) return;
        int frontLayer = LayerMask.NameToLayer("No Post Processing");
        if (frontLayer >= 0) target.layer = frontLayer;
    }
}
