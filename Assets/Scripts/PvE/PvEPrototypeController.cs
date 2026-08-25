using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 이미지 없이 플레이 규칙을 검증하는 PvE 프로토타입입니다.
/// 1P가 줄을 지우면 데미지를 주고, 몬스터는 시간 주기로 쓰레기 줄과 액티브 패턴을 사용합니다.
/// </summary>
public sealed class PvEPrototypeController : MonoBehaviour
{
    public static PvEPrototypeController Instance { get; private set; }

    private enum MonsterEffect
    {
        ReverseControls,
        RotationLock,
        RandomNext,
        SwapHoldHardDrop,
        GumihoCycle,
        BossCycle
    }

    private enum PlayerDebuff
    {
        None,
        ReverseControls,
        RotationLock,
        SwapHoldHardDrop
    }

    private sealed class MonsterDefinition
    {
        public readonly string Name;
        public readonly string Description;
        public readonly int MaxHp;
        public readonly float AttackInterval;
        public readonly int GarbageRows;
        public readonly MonsterEffect Effect;
        public readonly Color Color;
        public readonly bool IsBoss;

        public MonsterDefinition(
            string name,
            string description,
            int maxHp,
            float attackInterval,
            int garbageRows,
            MonsterEffect effect,
            Color color,
            bool isBoss = false)
        {
            Name = name;
            Description = description;
            MaxHp = maxHp;
            AttackInterval = attackInterval;
            GarbageRows = garbageRows;
            Effect = effect;
            Color = color;
            IsBoss = isBoss;
        }
    }

    private readonly struct MonsterCinematicSettings
    {
        public readonly string FaceSpriteName;
        public readonly Vector2 FaceCorrection;
        public readonly float ZoomSize;

        public MonsterCinematicSettings(string faceSpriteName, Vector2 faceCorrection, float zoomSize)
        {
            FaceSpriteName = faceSpriteName;
            FaceCorrection = faceCorrection;
            ZoomSize = zoomSize;
        }
    }

    private static readonly MonsterDefinition[] Monsters =
    {
        new MonsterDefinition("창귀", "HOLD 봉인 / 다음 3블록 무작위", 400, 20f, 1, MonsterEffect.RandomNext, new Color(0.26f, 0.48f, 0.58f)),
        new MonsterDefinition("도깨비", "다음 1블록 회전 봉인", 500, 18f, 1, MonsterEffect.RotationLock, new Color(0.72f, 0.32f, 0.18f)),
        new MonsterDefinition("구미호", "HOLD·하드드롭 또는 좌우 조작 교환", 600, 18f, 1, MonsterEffect.GumihoCycle, new Color(0.72f, 0.35f, 0.72f)),
        new MonsterDefinition("장산범", "제거 불가 쓰레기 줄 / 중간보스 패턴 모방", 1000, 16f, 1, MonsterEffect.BossCycle, new Color(0.78f, 0.74f, 0.66f), true),
    };

    // 몬스터 패배 연출의 얼굴 레이어 / 위치(X, Y) / 줌 크기.
    // X: 양수=오른쪽, Y: 양수=위, ZoomSize: 작을수록 더 크게 확대.
    private static readonly MonsterCinematicSettings[] MonsterCinematicProfiles =
    {
        new MonsterCinematicSettings("head",          new Vector2(0f, -0.22f), 4.2f), // 창귀 앞쪽 인물 얼굴
        new MonsterCinematicSettings("sclera",        new Vector2(0f, -0.05f), 4.0f), // 도깨비 눈 중심
        new MonsterCinematicSettings("sclera",        new Vector2(0f, -0.08f), 4.2f), // 구미호 눈 중심
        new MonsterCinematicSettings("original_mask", new Vector2(0f, -0.03f), 3.8f), // 장산범 가면 중심
    };

    // 각 PSB 리그의 피벗과 여백이 서로 달라 공통 바운드 정렬 대신 몬스터별로
    // 플레이 화면에서 직접 맞춘 루트 좌표와 크기를 사용한다.
    private static readonly Vector3[] MonsterRigPositions =
    {
        new Vector3(32.7f, -2.4f, 0f), // 창귀
        new Vector3(32.9f, -1.4f, 0f), // 도깨비
        new Vector3(33.8f, -0.8f, 0f), // 구미호
        new Vector3(33.3f, -2.8f, 0f), // 장산범
    };

    private static readonly float[] MonsterRigScales = { 2f, 2f, 1.9f, 2f };

    private static readonly Vector3 ChangguiTailMaskPosition = new Vector3(15.18f, 15f, 0f);
    private static readonly Vector3 ChangguiTailMaskScale = new Vector3(13f, 17f, 1f);

    private static readonly string[] MonsterHpSkinPaths =
    {
        "PvE/HealthBars/ChangguiHpSkin",
        "PvE/HealthBars/DokkaebiHpSkin",
        "PvE/HealthBars/GumihoHpSkin",
        "PvE/HealthBars/JangsanbeomHpSkin",
    };

    private static readonly Color[] MonsterHpFillColors =
    {
        new Color(0.12f, 0.94f, 0.83f, 1f),
        new Color(1f, 0.46f, 0.08f, 1f),
        new Color(0.95f, 0.2f, 0.64f, 1f),
        new Color(0.88f, 0.055f, 0.1f, 1f),
    };

    private static readonly Color[] MonsterHpGrooveColors =
    {
        new Color(0.015f, 0.055f, 0.075f, 0.98f),
        new Color(0.09f, 0.035f, 0.012f, 0.98f),
        new Color(0.075f, 0.012f, 0.09f, 0.98f),
        new Color(0.045f, 0.008f, 0.012f, 0.98f),
    };

    // Each illustrated frame has a differently sized painted gauge. The solid
    // groove covers that artwork completely so only the runtime HP color shows.
    private static readonly Vector2[] MonsterHpGrooveSizes =
    {
        new Vector2(58f, 324f),
        new Vector2(58f, 382f),
        new Vector2(58f, 388f),
        new Vector2(58f, 365f),
    };

    private static readonly Vector2[] MonsterHpGrooveOffsets =
    {
        new Vector2(0f, -4f),
        new Vector2(0f, 1f),
        new Vector2(0f, -8f),
        new Vector2(0f, -3f),
    };

    private const float FirstAttackDelay = 3f;
    private const float BaseGarbageInterval = 15f;
    private const float DokkaebiGarbageIntervalMultiplier = 0.8f;
    private const float BossGarbageInterval = 18f;
    private const float EnragedBossGarbageInterval = 17f;
    private const string GhostReflectProjectilePath = "PvE/Effects/GhostReflectProjectile";

    private int stageIndex;
    private int currentHp;
    private int currentBreak;
    private float secondsUntilAttack;
    private float secondsUntilGarbage;
    private int bossPatternIndex;
    private int attackSequence;
    private int pendingGarbageRows;
    private int pendingUnremoveableGarbageRows;
    private int lastMonsterAttackPower;
    private int sealPlacementsRemaining;
    private PlayerDebuff activeDebuff;
    private PlayerDebuff pendingDebuff;
    private int activeDebuffPlacementsRemaining;
    private int activeDebuffMaxPlacements;
    private int pendingDebuffPlacements;
    private int randomizedSpawnsRemaining;
    private int queuedBonusDamage;
    private int queuedBonusBreak;
    private bool attackPending;
    private bool sealCasting;
    private bool stageTransitioning;
    private bool battleEnded;
    private bool attackWarningVisual;
    private float combatUnlockTime;
    private GameObject unremoveableGarbagePrefab;
    private Image holdUiImage;
    private Image nextUiImage;
    private Color holdUiDefaultColor = Color.white;
    private Color nextUiDefaultColor = Color.white;
    private readonly Dictionary<SpriteRenderer, Color> effectRendererColors = new Dictionary<SpriteRenderer, Color>();
    private Sprite dokkaebiPadlockSprite;
    private Sprite changguiHoldSealSprite;
    private Sprite changguiNextFogSprite;
    private GameObject rotationLockWorldVisual;
    private GameObject rotationLockVisualPiece;
    private SpriteRenderer rotationLockPadlockRenderer;
    private Vector3 rotationLockPadlockBaseScale;
    private AudioSource rotationLockAudioSource;
    private AudioClip rotationLockRattleClip;
    private AudioClip holdBlockedErrorClip;
    private Coroutine rotationLockShakeCoroutine;
    private GameObject rotationLockShakePiece;
    private Vector3 rotationLockShakeOffset;
    private float rotationLockFlashUntil;
    private float nextRotationLockFeedbackTime;
    private float nextHoldBlockedFeedbackTime;

    private GameObject changguiHoldSealRoot;
    private GameObject changguiNextObscurerRoot;
    private Image gumihoScreenTone;
    private GameObject gumihoHoldMagicRoot;
    private GameObject reverseArrowWorldRoot;
    private GameObject reverseArrowVisualPiece;
    private GameObject hardDropMagicWorldRoot;
    private GameObject hardDropMagicGhost;
    private Sprite runtimeWhiteSprite;
    private Sprite ghostReflectProjectileSprite;
    private SpriteRenderer gameBackgroundRenderer;
    private Sprite originalBackgroundSprite;

    private PvPLineController lineController;
    private Player1_TetrominoSpawner playerSpawner;
    private Player2_TetrominoSpawner player2Spawner;
    private StartGameMatch startGameMatch;
    private GameCharacter gameCharacter;
    private PvECharacterSkillController characterSkillController;

    private Canvas overlayCanvas;
    private Image monsterPortrait;
    private Sprite changguiSprite;
    private Sprite changguiVersusSprite;
    private Sprite dokkaebiVersusSprite;
    private Sprite gumihoVersusSprite;
    private Sprite jangsanbeomVersusSprite;
    private GameObject activeMonsterRig;
    private Animator activeMonsterAnimator;
    private Coroutine monsterAnimationCoroutine;
    private string activeJangsanbeomIdleState;
    private GameObject changguiBoardOcclusionMask;
    private Image monsterHpShadow;
    private Image monsterHpFrame;
    private Image monsterHpFill;
    private GameObject monsterSimpleHpRoot;
    private Image monsterSimpleHpGroove;
    private Image monsterSimpleHpFill;
    private readonly Sprite[] monsterHpSkins = new Sprite[4];
    private int appliedMonsterHpSkinIndex = -1;
    private GameObject debuffFxRoot;
    private GameObject debuffPipRoot;
    private Image[] debuffEdges;
    private Image[] debuffPips;
    private bool combatEffectWasActive;
    private MonsterEffect previousCombatEffect;
    private float combatEffectFlashStartedAt = -10f;
    private GameObject resultPanel;
    private TextMeshProUGUI resultText;

    public bool IsBattleActive => !battleEnded && !stageTransitioning && Time.time >= combatUnlockTime;
    public bool IsBossStage => Monsters[stageIndex].IsBoss;
    public bool HasAnimatedMonsterRig => activeMonsterRig != null;
    public int PendingGarbageRows => pendingGarbageRows;
    public int LastMonsterAttackPower => lastMonsterAttackPower;
    public static bool IsHorizontalInputReversed => IsDebuffActive(PlayerDebuff.ReverseControls);
    public static bool IsRotationLocked => IsDebuffActive(PlayerDebuff.RotationLock);
    public static bool IsHoldHardDropSwapped => IsDebuffActive(PlayerDebuff.SwapHoldHardDrop);
    public static bool IsHoldLocked => PvEMode.IsActive
        && Instance != null
        && Instance.IsBattleActive
        && Instance.stageIndex == 0;

    private static bool IsDebuffActive(PlayerDebuff debuff)
    {
        return PvEMode.IsActive
            && Instance != null
            && Instance.IsBattleActive
            && Instance.activeDebuff == debuff
            && Instance.activeDebuffPlacementsRemaining > 0;
    }

    public void NotifySkillGaugeChanged()
    {
        RefreshUi();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallForCurrentScene()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!PvEMode.IsActive || scene.name != PvEMode.GameScene) return;
        if (FindAnyObjectByType<PvEPrototypeController>() != null) return;

        // PvP 공격/승패 처리는 PvE 규칙과 충돌하므로 이 모드에서만 끄는다.
        foreach (PvPLineController controller in FindObjectsByType<PvPLineController>())
            controller.enabled = false;

        GameObject root = new GameObject("PvEPrototypeController");
        root.AddComponent<PvEPrototypeController>();
    }

    private void Awake()
    {
        Instance = this;
        lineController = FindAnyObjectByType<PvPLineController>();
        playerSpawner = FindAnyObjectByType<Player1_TetrominoSpawner>(FindObjectsInactive.Include);
        player2Spawner = FindAnyObjectByType<Player2_TetrominoSpawner>(FindObjectsInactive.Include);
        startGameMatch = FindAnyObjectByType<StartGameMatch>();
        gameCharacter = FindAnyObjectByType<GameCharacter>();
        characterSkillController = gameObject.AddComponent<PvECharacterSkillController>();
        unremoveableGarbagePrefab = Resources.Load<GameObject>("Unremoveable Block");
        dokkaebiPadlockSprite = Resources.Load<Sprite>("PvE/Effects/DokkaebiPadlock");
        changguiHoldSealSprite = LoadUiEffectSprite("PvE/Effects/Concepts/ChangguiHoldSeal");
        changguiNextFogSprite = LoadUiEffectSprite("PvE/Effects/Concepts/ChangguiNextFog-v3");
        BuildRotationLockFeedbackAudio();
        ConfigurePvEBattleLayout();
        FindHoldUi();
        BuildPrototypeUi();
        ApplyPvEBackground();
        StartStage(0);
        StartCoroutine(HideBattleUiDuringInitialVersus());
    }

    private void OnEnable()
    {
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += HandleLineClear;
        Player1_TetrisBlock.OnAddToGridFunctionCalled += HandlePieceLocked;
        Player1_TetrisBlock.OnGameOver += HandleGameOver;
    }

    private void OnDisable()
    {
        ClearRotationLockWorldVisual();
        ClearGumihoWorldVisuals();
        RestoreEffectRendererColors();
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= HandleLineClear;
        Player1_TetrisBlock.OnAddToGridFunctionCalled -= HandlePieceLocked;
        Player1_TetrisBlock.OnGameOver -= HandleGameOver;
        ClearAnimatedMonster();
        if (gameBackgroundRenderer != null && originalBackgroundSprite != null)
            gameBackgroundRenderer.sprite = originalBackgroundSprite;
        if (Instance == this) Instance = null;
    }

    // LocalTetris 씬은 PvP에서도 재사용되므로, SelectCharacter에서 넘겨받은 PvE 전용 배경으로
    // 교체하고 원래 스프라이트를 기억해 뒀다가 OnDisable에서 되돌린다.
    private void ApplyPvEBackground()
    {
        if (PvEMode.BackgroundSprite == null) return;

        GameObject backgroundObject = GameObject.Find("gameBackground");
        if (backgroundObject == null) return;

        gameBackgroundRenderer = backgroundObject.GetComponent<SpriteRenderer>();
        if (gameBackgroundRenderer == null) return;

        originalBackgroundSprite = gameBackgroundRenderer.sprite;
        gameBackgroundRenderer.sprite = PvEMode.BackgroundSprite;
    }

    private void LateUpdate()
    {
        // StartGameMatch가 카운트다운 중 2P 보드를 다시 켜므로 PvE에서는 계속 숨긴다.
        if (startGameMatch != null && startGameMatch.GamePlayer2 != null && startGameMatch.GamePlayer2.activeSelf)
            startGameMatch.GamePlayer2.SetActive(false);

        if (stageTransitioning && playerSpawner != null)
            playerSpawner.SetPvERoundPaused(true);

        UpdateChangguiBoardOcclusionMask();
    }

    private void Update()
    {
        UpdateCombatVisuals();
        if (Input.GetKeyDown(KeyCode.F8))
            TryAdvanceDemoStage();
        if (!IsBattleActive || startGameMatch == null || !startGameMatch.gameStarted) return;
        if (sealPlacementsRemaining > 0) return;

        secondsUntilGarbage -= Time.deltaTime;

        // A new control debuff does not cool down while the previous effect is
        // still consuming pieces. This keeps longer battles from stacking skills.
        if (!HasOngoingMonsterSkillEffect)
            secondsUntilAttack -= Time.deltaTime;

        if (secondsUntilGarbage <= 0f)
        {
            if (Monsters[stageIndex].IsBoss) pendingUnremoveableGarbageRows++;
            else QueueGarbageRows(1);
            secondsUntilGarbage = CurrentGarbageInterval;
        }

        if (secondsUntilAttack <= 0f && !attackPending && !HasOngoingMonsterSkillEffect)
        {
            attackPending = true;
            int expectedStage = stageIndex;
            int expectedSequence = attackSequence;
            StartCoroutine(MonsterAttackAfterWarning(expectedStage, expectedSequence));
        }

        RefreshUi();
    }

    private void TryAdvanceDemoStage()
    {
        if (!IsBattleActive || battleEnded || stageTransitioning) return;
        if (startGameMatch == null || !startGameMatch.gameStarted) return;

        // 시연용 키도 실제 처치 흐름을 사용해 VS 연출, 보드 초기화,
        // 상태이상 정리와 다음 라운드 시작을 함께 검증한다.
        ApplyDamage(Mathf.Max(1, currentHp), 0, "시연용 다음 라운드");
    }

    private void ConfigurePvEBattleLayout()
    {
        if (player2Spawner != null)
        {
            player2Spawner.ClearAllVisuals();
            player2Spawner.enabled = false;
        }

        string[] p2OnlyObjects = { "P2Background", "P2UI", "P2Select", "P2Ready" };
        foreach (string objectName in p2OnlyObjects)
        {
            GameObject target = GameObject.Find(objectName);
            if (target != null) target.SetActive(false);
        }

        if (startGameMatch != null && startGameMatch.GamePlayer2 != null)
            startGameMatch.GamePlayer2.SetActive(false);
    }

    private void FindHoldUi()
    {
        if (startGameMatch == null || startGameMatch.GamePlayer1 == null) return;

        foreach (Image image in startGameMatch.GamePlayer1.GetComponentsInChildren<Image>(true))
        {
            if (image.name.StartsWith("HoldTextImage"))
            {
                holdUiImage = image;
                holdUiDefaultColor = image.color;
            }
            else if (image.name.StartsWith("NextTextImage"))
            {
                nextUiImage = image;
                nextUiDefaultColor = image.color;
            }
        }
    }

    private void RefreshHoldUi()
    {
        if (holdUiImage == null) FindHoldUi();
        if (holdUiImage == null) return;

        holdUiImage.color = stageIndex == 0
            ? new Color(0.18f, 0.2f, 0.24f, 0.38f)
            : holdUiDefaultColor;
        if (changguiHoldSealRoot != null)
            changguiHoldSealRoot.SetActive(stageIndex == 0 && !battleEnded);
    }

    private void StartStage(int index)
    {
        stageIndex = index;
        MonsterDefinition monster = Monsters[stageIndex];
        currentHp = monster.MaxHp;
        currentBreak = MaxBreakGauge;
        secondsUntilAttack = CurrentAttackInterval + FirstAttackDelay;
        secondsUntilGarbage = CurrentGarbageInterval;
        bossPatternIndex = 0;
        pendingGarbageRows = 0;
        pendingUnremoveableGarbageRows = 0;
        randomizedSpawnsRemaining = 0;
        lastMonsterAttackPower = 0;
        sealPlacementsRemaining = 0;
        ClearPlayerDebuffs();
        queuedBonusDamage = 0;
        queuedBonusBreak = 0;
        sealCasting = false;
        attackPending = false;
        attackWarningVisual = false;
        combatEffectWasActive = false;
        combatEffectFlashStartedAt = -10f;
        attackSequence++;
        RefreshHoldUi();
        combatUnlockTime = stageTransitioning ? float.PositiveInfinity : Time.time;

        ApplyMonsterPortrait();
        RefreshUi();
    }

    private void ApplyMonsterPortrait()
    {
        ClearAnimatedMonster();

        if (monsterPortrait == null) return;

        monsterPortrait.sprite = null;
        monsterPortrait.color = Color.clear;
        if (TrySpawnAnimatedMonster(stageIndex)) return;

        // 리그 임포트에 문제가 생겼을 때만 기존 창귀 정적 이미지를 대체재로 사용한다.
        Sprite portraitSprite = stageIndex == 0 ? LoadChangguiSprite() : null;
        monsterPortrait.sprite = portraitSprite;
        monsterPortrait.color = portraitSprite != null ? Color.white : Color.clear;
    }

    private Sprite LoadChangguiSprite()
    {
        if (changguiSprite != null) return changguiSprite;

        Sprite[] sprites = Resources.LoadAll<Sprite>("PvE/Monsters/Changgui");
        if (sprites.Length == 0)
        {
            Debug.LogWarning("[PvE] 창귀 이미지를 로드하지 못했습니다: Resources/PvE/Monsters/Changgui.png");
            return null;
        }

        changguiSprite = sprites[0];
        return changguiSprite;
    }

    private bool TrySpawnAnimatedMonster(int index)
    {
        string resourcePath;
        string controllerPath;
        string idleState;

        if (index == 0)
        {
            resourcePath = "PvE/MonsterRigs/Changgui/changgui_rig_unity";
            controllerPath = "PvE/MonsterRigs/Changgui/changgui_animator";
            idleState = "changgui_idle";
        }
        else if (index == 1)
        {
            resourcePath = "PvE/MonsterRigs/Dokkaebi/dokkaebi_rig_unity";
            controllerPath = "PvE/MonsterRigs/Dokkaebi/dokkaebi_animator";
            idleState = "dokkaebi_idle";
        }
        else if (index == 2)
        {
            resourcePath = "PvE/MonsterRigs/Gumiho/gumiho_rig_unity";
            controllerPath = "PvE/MonsterRigs/Gumiho/gumiho_animator";
            idleState = "gumiho_idle";
        }
        else if (index == 3)
        {
            resourcePath = "PvE/MonsterRigs/Jangsanbeom/jangsanbeom_rig_unity";
            controllerPath = "PvE/MonsterRigs/Jangsanbeom/jangsanbeom_rig_unity";
            idleState = "jangsanbeom_idle";
            activeJangsanbeomIdleState = idleState;
        }
        else
        {
            return false;
        }

        GameObject rigPrefab = Resources.Load<GameObject>(resourcePath);
        RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>(controllerPath);
        if (rigPrefab == null)
        {
            Debug.LogWarning($"[PvE] 몬스터 리그를 로드하지 못했습니다: Resources/{resourcePath}");
            return false;
        }

        activeMonsterRig = Instantiate(rigPrefab);
        activeMonsterRig.name = $"PvE {Monsters[index].Name} Rig";

        SpriteRenderer[] renderers = activeMonsterRig.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer spriteRenderer in renderers)
            spriteRenderer.sortingOrder += 200;

        if (index == 0)
            ConfigureChangguiTailOcclusion(renderers);

        FitAnimatedMonsterToRightSide(renderers);

        activeMonsterAnimator = activeMonsterRig.GetComponentInChildren<Animator>(true);
        if (activeMonsterAnimator == null)
            activeMonsterAnimator = activeMonsterRig.AddComponent<Animator>();
        if (controller != null)
            activeMonsterAnimator.runtimeAnimatorController = controller;
        activeMonsterAnimator.Play(idleState, 0, 0f);
        StartCoroutine(RefitAnimatedMonsterAfterIdleFrame(activeMonsterRig));
        return true;
    }

    private IEnumerator RefitAnimatedMonsterAfterIdleFrame(GameObject expectedRig)
    {
        yield return null;
        if (expectedRig == null || expectedRig != activeMonsterRig) yield break;
        FitAnimatedMonsterToRightSide(expectedRig.GetComponentsInChildren<SpriteRenderer>(true));
    }

    private void FitAnimatedMonsterToRightSide(SpriteRenderer[] renderers)
    {
        if (activeMonsterRig == null || renderers.Length == 0) return;

        if (stageIndex >= 0 && stageIndex < MonsterRigPositions.Length)
        {
            float rigScale = MonsterRigScales[stageIndex];
            activeMonsterRig.transform.SetPositionAndRotation(MonsterRigPositions[stageIndex], Quaternion.identity);
            activeMonsterRig.transform.localScale = new Vector3(rigScale, rigScale, rigScale);
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        // 원본 피벗이 아니라 실제 렌더링 바운드를 기준으로 모든 몬스터를
        // 오른쪽 전투 영역의 동일한 중심선과 발 위치에 배치한다.
        Camera camera = Camera.main;
        float targetWorldHeight = camera != null
            ? camera.orthographicSize * 2f * 0.64f
            : 15f;
        float scale = bounds.size.y > 0.01f ? targetWorldHeight / bounds.size.y : 1f;
        activeMonsterRig.transform.localScale *= scale;

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        Vector3 targetAnchor;
        if (camera != null)
        {
            // 창귀 리그는 뒤의 호랑이까지 포함되어 가로 폭이 넓으므로
            // 다른 몬스터보다 조금 왼쪽에 배치해 세로 HP UI와 겹치지 않게 한다.
            float viewportX = stageIndex == 0 ? 0.66f : 0.72f;
            Vector3 viewportAnchor = camera.ViewportToWorldPoint(new Vector3(viewportX, 0.22f, Mathf.Abs(camera.transform.position.z)));
            targetAnchor = new Vector3(viewportAnchor.x, viewportAnchor.y, 0f);
        }
        else
        {
            targetAnchor = new Vector3(36.1f, 8.8f, 0f);
        }
        Vector3 currentAnchor = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Vector3 offset = targetAnchor - currentAnchor;
        activeMonsterRig.transform.position += offset;
    }

    private void ClearAnimatedMonster()
    {
        if (monsterAnimationCoroutine != null)
        {
            StopCoroutine(monsterAnimationCoroutine);
            monsterAnimationCoroutine = null;
        }
        if (changguiBoardOcclusionMask != null) Destroy(changguiBoardOcclusionMask);
        changguiBoardOcclusionMask = null;
        if (activeMonsterRig != null) Destroy(activeMonsterRig);
        activeMonsterRig = null;
        activeMonsterAnimator = null;
        activeJangsanbeomIdleState = null;
    }

    private void ConfigureChangguiTailOcclusion(SpriteRenderer[] renderers)
    {
        SpriteRenderer tailRenderer = null;
        foreach (SpriteRenderer renderer in renderers)
        {
            string objectName = renderer.gameObject.name.ToLowerInvariant();
            string spriteName = renderer.sprite != null ? renderer.sprite.name.ToLowerInvariant() : string.Empty;
            if (!objectName.Contains("tig_tail") && !spriteName.Contains("tig_tail")) continue;

            tailRenderer = renderer;
            break;
        }

        if (tailRenderer == null)
        {
            Debug.LogWarning("[PvE] 창귀의 tig_tail 렌더러를 찾지 못해 보드 가림 처리를 생략합니다.");
            return;
        }

        if (runtimeWhiteSprite == null)
            runtimeWhiteSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f);

        changguiBoardOcclusionMask = new GameObject("Changgui Tail Board Occlusion Mask");
        SpriteMask boardMask = changguiBoardOcclusionMask.AddComponent<SpriteMask>();
        boardMask.sprite = runtimeWhiteSprite;
        boardMask.alphaCutoff = 0.01f;
        boardMask.isCustomRangeActive = true;
        boardMask.frontSortingLayerID = tailRenderer.sortingLayerID;
        boardMask.backSortingLayerID = tailRenderer.sortingLayerID;
        boardMask.frontSortingOrder = tailRenderer.sortingOrder + 1;
        boardMask.backSortingOrder = tailRenderer.sortingOrder - 1;
        tailRenderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;

        // VS 화면에는 보드가 없으므로 전투 보드가 켜질 때만 마스크도 활성화한다.
        changguiBoardOcclusionMask.SetActive(false);
        UpdateChangguiBoardOcclusionMask();
    }

    private void UpdateChangguiBoardOcclusionMask()
    {
        if (changguiBoardOcclusionMask == null) return;

        bool boardVisible = stageIndex == 0
            && !battleEnded
            && startGameMatch != null
            && startGameMatch.GamePlayer1 != null
            && startGameMatch.GamePlayer1.activeInHierarchy;
        changguiBoardOcclusionMask.SetActive(boardVisible);
        if (!boardVisible) return;

        // 플레이 화면에서 꼬리와 NEXT 패널의 경계를 직접 맞춘 고정 마스크 영역이다.
        // 자동 보드 계산을 사용하면 Inspector에서 조정한 위치가 매 프레임 덮어써진다.
        changguiBoardOcclusionMask.transform.position = ChangguiTailMaskPosition;
        changguiBoardOcclusionMask.transform.localScale = ChangguiTailMaskScale;
    }

    private float CurrentAttackInterval
    {
        get
        {
            MonsterDefinition monster = Monsters[stageIndex];
            if (monster.IsBoss && currentHp <= monster.MaxHp / 2)
                return Mathf.Max(5f, monster.AttackInterval - 3f);
            return monster.AttackInterval;
        }
    }

    private float CurrentGarbageInterval
    {
        get
        {
            if (Monsters[stageIndex].IsBoss)
                return currentHp <= Monsters[stageIndex].MaxHp / 2
                    ? EnragedBossGarbageInterval
                    : BossGarbageInterval;
            return stageIndex == 1
                ? BaseGarbageInterval * DokkaebiGarbageIntervalMultiplier
                : BaseGarbageInterval;
        }
    }

    private bool HasOngoingMonsterSkillEffect =>
        randomizedSpawnsRemaining > 0
        || activeDebuff != PlayerDebuff.None
        || pendingDebuff != PlayerDebuff.None;

    private int MaxBreakGauge => Monsters[stageIndex].IsBoss ? 6 : 3;

    private void HandlePieceLocked()
    {
        if (battleEnded || stageTransitioning) return;

        if (pendingGarbageRows > 0)
        {
            int rowsToApply = pendingGarbageRows;
            pendingGarbageRows = 0;
            AddGarbageRows(rowsToApply);
            ShowMessage($"예약된 쓰레기 줄 {rowsToApply}줄 적용!");
        }

        if (pendingUnremoveableGarbageRows > 0)
        {
            int rowsToApply = pendingUnremoveableGarbageRows;
            pendingUnremoveableGarbageRows = 0;
            AddUnremoveableGarbageRows(rowsToApply);
        }

        AdvancePlayerDebuffAfterPiece();

        if (sealPlacementsRemaining > 0)
        {
            sealPlacementsRemaining--;
            ShowMessage(sealPlacementsRemaining > 0
                ? $"붕대 봉인 중 ({sealPlacementsRemaining}블록)"
                : "붕대 봉인이 풀렸습니다.");
            RefreshUi();
            return;
        }

        RefreshUi();
    }

    private void HandleLineClear(int rows, string player)
    {
        if (battleEnded || stageTransitioning || rows <= 0) return;

        characterSkillController?.AddLineClearGauge(rows);
        int baseDamage = CalculateLineDamage(rows);
        int combo = Mathf.Max(0, Player1_TetrisBlock.comboCounter - 1);
        float comboMultiplier = 1f + Mathf.Min(combo, 5) * 0.1f;
        int damage = Mathf.RoundToInt(baseDamage * comboMultiplier);

        ApplyDamage(damage, rows, $"{rows}줄 공격");

        if (!stageTransitioning && queuedBonusDamage > 0)
        {
            int bonusDamage = queuedBonusDamage;
            int bonusBreak = queuedBonusBreak;
            queuedBonusDamage = 0;
            queuedBonusBreak = 0;
            ApplyCharacterBonusDamage(bonusDamage, bonusBreak, "인형술사 추가 타격!");
        }

        if (!stageTransitioning && OnlineManager.LocalSelectedCharacterName == "Ghost" && lastMonsterAttackPower == rows)
        {
            ApplyCharacterBonusDamage(CalculateLineDamage(1), 1, "유령 반격 성공!");
        }
    }

    private static int CalculateLineDamage(int rows)
    {
        switch (rows)
        {
            case 1: return 20;
            case 2: return 50;
            case 3: return 90;
            default: return 150 + Mathf.Max(0, rows - 4) * 40;
        }
    }

    private void ApplyDamage(int damage, int breakDamage, string label)
    {
        currentHp = Mathf.Max(0, currentHp - damage);

        bool broke = ReduceBreak(breakDamage);
        ShowMessage($"{label}  {damage} DAMAGE{(broke ? "  BREAK!" : string.Empty)}");
        RefreshUi();

        if (currentHp <= 0)
        {
            attackSequence++;
            attackPending = false;
            pendingGarbageRows = 0;
            pendingUnremoveableGarbageRows = 0;
            sealPlacementsRemaining = 0;
            sealCasting = false;
            ClearPlayerDebuffs();
            queuedBonusDamage = 0;
            queuedBonusBreak = 0;
            stageTransitioning = true;
            playerSpawner?.SetPvERoundPaused(true);
            StartCoroutine(AdvanceStage());
        }
    }

    public void ApplyCharacterBonusDamage(int damage, int breakDamage, string label)
    {
        if (!IsBattleActive || damage <= 0) return;
        ApplyDamage(damage, breakDamage, label);
    }

    public void QueueCharacterBonusDamage(int damage, int breakDamage)
    {
        if (!IsBattleActive || damage <= 0) return;
        queuedBonusDamage += damage;
        queuedBonusBreak += Mathf.Max(0, breakDamage);
    }

    private bool ReduceBreak(int amount)
    {
        if (amount <= 0 || currentBreak <= 0) return false;
        currentBreak = Mathf.Max(0, currentBreak - amount);
        if (currentBreak > 0) return false;

        secondsUntilAttack += Monsters[stageIndex].IsBoss ? 2f : 3f;
        currentBreak = MaxBreakGauge;
        return true;
    }

    private IEnumerator MonsterAttackAfterWarning(int expectedStage, int expectedSequence)
    {
        ShowMessage($"주의! {Monsters[stageIndex].Name}의 공격 예고!");
        attackWarningVisual = true;
        RefreshUi();

        float warningTime = 1f;
        while (warningTime > 0f)
        {
            if (battleEnded || stageTransitioning || expectedStage != stageIndex || expectedSequence != attackSequence)
            {
                attackWarningVisual = false;
                RefreshUi();
                yield break;
            }
            if (sealPlacementsRemaining <= 0) warningTime -= Time.deltaTime;
            yield return null;
        }

        if (battleEnded || stageTransitioning || expectedStage != stageIndex || expectedSequence != attackSequence)
        {
            attackWarningVisual = false;
            RefreshUi();
            yield break;
        }

        attackWarningVisual = false;
        ExecuteMonsterAttack();
        attackPending = false;
        secondsUntilAttack = CurrentAttackInterval;
        RefreshUi();
    }

    private void ExecuteMonsterAttack()
    {
        MonsterDefinition monster = Monsters[stageIndex];
        MonsterEffect effect = monster.Effect;

        if (effect == MonsterEffect.BossCycle)
        {
            switch (bossPatternIndex % 4)
            {
                case 0: effect = MonsterEffect.RotationLock; break;
                case 1: effect = MonsterEffect.RandomNext; break;
                case 2: effect = MonsterEffect.SwapHoldHardDrop; break;
                default: effect = MonsterEffect.ReverseControls; break;
            }
            bossPatternIndex++;
        }
        else if (effect == MonsterEffect.GumihoCycle)
        {
            effect = bossPatternIndex % 2 == 0
                ? MonsterEffect.SwapHoldHardDrop
                : MonsterEffect.ReverseControls;
            bossPatternIndex++;
        }

        PlayAnimatedMonsterSkill(effect);

        lastMonsterAttackPower = monster.IsBoss
            ? (currentHp <= monster.MaxHp / 2 ? 4 : 3)
            : 2;

        switch (effect)
        {
            case MonsterEffect.ReverseControls:
                int reversePlacements = monster.IsBoss ? 5 : 3;
                QueuePlayerDebuff(PlayerDebuff.ReverseControls, reversePlacements);
                ShowMessage($"위력 {lastMonsterAttackPower}: 좌우 조작 교환 ({reversePlacements}블록)");
                break;

            case MonsterEffect.RotationLock:
                int rotationPlacements = monster.IsBoss ? 2 : 1;
                QueuePlayerDebuff(PlayerDebuff.RotationLock, rotationPlacements);
                ShowMessage($"위력 {lastMonsterAttackPower}: 회전 봉인 ({rotationPlacements}블록)");
                break;

            case MonsterEffect.RandomNext:
                randomizedSpawnsRemaining = monster.IsBoss ? 5 : 3;
                ShowMessage($"위력 {lastMonsterAttackPower}: NEXT 교란 ({randomizedSpawnsRemaining}블록)");
                break;

            case MonsterEffect.SwapHoldHardDrop:
                int swapPlacements = monster.IsBoss ? 5 : 3;
                QueuePlayerDebuff(PlayerDebuff.SwapHoldHardDrop, swapPlacements);
                ShowMessage($"위력 {lastMonsterAttackPower}: HOLD·하드드롭 교환 ({swapPlacements}블록)");
                break;
        }
    }

    private void PlayAnimatedMonsterSkill(MonsterEffect effect)
    {
        if (activeMonsterAnimator == null) return;

        if (stageIndex == 3)
        {
            PlayJangsanbeomSkill(effect);
            return;
        }

        string skillState;
        string idleState;
        float returnDelay = 2f;
        if (stageIndex == 0)
        {
            skillState = "changgui_atk";
            idleState = "changgui_idle";
            returnDelay = 1f;
        }
        else if (stageIndex == 1)
        {
            skillState = "dokkaebi_atk";
            idleState = "dokkaebi_idle";
        }
        else if (stageIndex == 2)
        {
            skillState = "gumiho_char";
            idleState = "gumiho_idle";
        }
        else
        {
            return;
        }

        if (monsterAnimationCoroutine != null) StopCoroutine(monsterAnimationCoroutine);
        activeMonsterAnimator.Play(skillState, 0, 0f);
        monsterAnimationCoroutine = StartCoroutine(ReturnMonsterToIdle(activeMonsterAnimator, idleState, returnDelay));
    }

    private void PlayJangsanbeomSkill(MonsterEffect effect)
    {
        string changeState;
        string attackState;
        string idleState;
        float changeDuration;

        switch (effect)
        {
            case MonsterEffect.RotationLock:
                changeState = "jangsanbeom_dokkaebi";
                attackState = "jangsanbeom_atk_dokkaebi";
                idleState = "jangsanbeom_idle_dokkaebi";
                changeDuration = 0.77f;
                break;

            case MonsterEffect.RandomNext:
                changeState = "jangsanbeom_changgui";
                attackState = "jangsanbeom_atk_changgui";
                idleState = "jangsanbeom_idle_changgui";
                changeDuration = 0.77f;
                break;

            default:
                changeState = "jangsanbeom_gumiho";
                attackState = "jangsanbeom_atk_gumiho";
                idleState = "jangsanbeom_idle_gumiho";
                changeDuration = 0.84f;
                break;
        }

        bool needsMaskChange = activeJangsanbeomIdleState != idleState;
        if (monsterAnimationCoroutine != null) StopCoroutine(monsterAnimationCoroutine);
        monsterAnimationCoroutine = StartCoroutine(PlayJangsanbeomSkillSequence(
            activeMonsterAnimator,
            needsMaskChange ? changeState : null,
            changeDuration,
            attackState,
            idleState));
        activeJangsanbeomIdleState = idleState;
    }

    private IEnumerator PlayJangsanbeomSkillSequence(
        Animator expectedAnimator,
        string changeState,
        float changeDuration,
        string attackState,
        string idleState)
    {
        if (!string.IsNullOrEmpty(changeState))
        {
            expectedAnimator.Play(changeState, 0, 0f);
            yield return new WaitForSeconds(changeDuration);
        }

        if (expectedAnimator == null || expectedAnimator != activeMonsterAnimator)
        {
            monsterAnimationCoroutine = null;
            yield break;
        }

        expectedAnimator.Play(attackState, 0, 0f);
        yield return new WaitForSeconds(1.07f);
        if (expectedAnimator != null && expectedAnimator == activeMonsterAnimator)
            expectedAnimator.Play(idleState, 0, 0f);
        monsterAnimationCoroutine = null;
    }

    private IEnumerator ReturnMonsterToIdle(Animator expectedAnimator, string idleState, float delay = 2f)
    {
        yield return new WaitForSeconds(delay);
        if (expectedAnimator != null && expectedAnimator == activeMonsterAnimator)
            expectedAnimator.Play(idleState, 0, 0f);
        monsterAnimationCoroutine = null;
    }

    // 도깨비/창귀/구미호 패턴(디버프, NEXT 교란)이 완전히 끝났을 때만 호출된다.
    // AdvancePlayerDebuffAfterPiece / ConsumeRandomizedSpawn에서 지속시간이 0이 되는 시점에 확인한다.
    private void TryReturnJangsanbeomToBaseIdle()
    {
        if (stageIndex != 3 || activeMonsterAnimator == null) return;
        if (HasOngoingMonsterSkillEffect) return;
        if (string.IsNullOrEmpty(activeJangsanbeomIdleState) || activeJangsanbeomIdleState == "jangsanbeom_idle") return;

        GetJangsanbeomReturnState(activeJangsanbeomIdleState, out string returnState, out float returnDuration);
        if (string.IsNullOrEmpty(returnState)) return;

        if (monsterAnimationCoroutine != null) StopCoroutine(monsterAnimationCoroutine);
        monsterAnimationCoroutine = StartCoroutine(PlayJangsanbeomReturnSequence(activeMonsterAnimator, returnState, returnDuration));
        activeJangsanbeomIdleState = "jangsanbeom_idle";
    }

    private static void GetJangsanbeomReturnState(string idleState, out string returnState, out float returnDuration)
    {
        switch (idleState)
        {
            case "jangsanbeom_idle_dokkaebi":
                returnState = "jangsanbeom_dokkaebi_return";
                returnDuration = 0.77f;
                break;

            case "jangsanbeom_idle_changgui":
                returnState = "jangsanbeom_changgui_return";
                returnDuration = 0.77f;
                break;

            case "jangsanbeom_idle_gumiho":
                returnState = "jangsanbeom_gumiho_return";
                returnDuration = 0.84f;
                break;

            default:
                returnState = null;
                returnDuration = 0f;
                break;
        }
    }

    private IEnumerator PlayJangsanbeomReturnSequence(Animator expectedAnimator, string returnState, float returnDuration)
    {
        expectedAnimator.Play(returnState, 0, 0f);
        yield return new WaitForSeconds(returnDuration);
        if (expectedAnimator != null && expectedAnimator == activeMonsterAnimator)
            expectedAnimator.Play("jangsanbeom_idle", 0, 0f);
        monsterAnimationCoroutine = null;
    }

    private void QueuePlayerDebuff(PlayerDebuff debuff, int placements)
    {
        if (!IsBattleActive || debuff == PlayerDebuff.None || placements <= 0) return;
        pendingDebuff = debuff;
        pendingDebuffPlacements = placements;
        RefreshUi();
    }

    private void AdvancePlayerDebuffAfterPiece()
    {
        if (activeDebuff != PlayerDebuff.None && activeDebuffPlacementsRemaining > 0)
        {
            activeDebuffPlacementsRemaining--;
            if (activeDebuffPlacementsRemaining <= 0)
            {
                ShowMessage($"{GetDebuffName(activeDebuff)} 해제!");
                activeDebuff = PlayerDebuff.None;
                activeDebuffMaxPlacements = 0;
            }
        }

        if (activeDebuff == PlayerDebuff.None && pendingDebuff != PlayerDebuff.None)
        {
            activeDebuff = pendingDebuff;
            activeDebuffPlacementsRemaining = pendingDebuffPlacements;
            activeDebuffMaxPlacements = pendingDebuffPlacements;
            pendingDebuff = PlayerDebuff.None;
            pendingDebuffPlacements = 0;
            ShowMessage($"{GetDebuffName(activeDebuff)} 발동! {activeDebuffPlacementsRemaining}블록 지속");
        }

        TryReturnJangsanbeomToBaseIdle();
    }

    private void ClearPlayerDebuffs()
    {
        activeDebuff = PlayerDebuff.None;
        pendingDebuff = PlayerDebuff.None;
        activeDebuffPlacementsRemaining = 0;
        activeDebuffMaxPlacements = 0;
        pendingDebuffPlacements = 0;
        randomizedSpawnsRemaining = 0;
        attackWarningVisual = false;
        RefreshUi();
    }

    private static string GetDebuffName(PlayerDebuff debuff)
    {
        switch (debuff)
        {
            case PlayerDebuff.ReverseControls: return "좌우 조작 교환";
            case PlayerDebuff.RotationLock: return "회전 봉인";
            case PlayerDebuff.SwapHoldHardDrop: return "HOLD·하드드롭 교환";
            default: return "상태이상";
        }
    }

    public void NotifyRotationBlocked()
    {
        if (!IsRotationLocked) return;

        ShowMessage("회전이 봉인되었습니다.");
        rotationLockFlashUntil = Time.unscaledTime + 0.18f;
        if (Time.unscaledTime < nextRotationLockFeedbackTime) return;

        nextRotationLockFeedbackTime = Time.unscaledTime + 0.14f;
        if (rotationLockAudioSource != null && rotationLockRattleClip != null)
            rotationLockAudioSource.PlayOneShot(rotationLockRattleClip, 0.72f);

        StopRotationLockShake();
        GameObject currentPiece = playerSpawner != null ? playerSpawner.CurrentTetromino : null;
        if (currentPiece != null)
            rotationLockShakeCoroutine = StartCoroutine(ShakeRotationLockedPiece(currentPiece));
    }

    private void BuildRotationLockFeedbackAudio()
    {
        rotationLockAudioSource = gameObject.AddComponent<AudioSource>();
        rotationLockAudioSource.playOnAwake = false;
        rotationLockAudioSource.spatialBlend = 0f;
        rotationLockAudioSource.volume = 0.75f;

        const int sampleRate = 22050;
        const float duration = 0.17f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = (float)i / sampleRate;
            float bodyEnvelope = Mathf.Exp(-time * 17f);
            float clickEnvelope = Mathf.Exp(-time * 48f);
            float body = Mathf.Sin(2f * Mathf.PI * 92f * time)
                + 0.38f * Mathf.Sin(2f * Mathf.PI * 147f * time);
            float metal = Mathf.Sin(2f * Mathf.PI * 610f * time)
                * Mathf.Sin(2f * Mathf.PI * 37f * time);
            samples[i] = Mathf.Clamp((body * bodyEnvelope * 0.34f) + (metal * clickEnvelope * 0.18f), -0.72f, 0.72f);
        }

        rotationLockRattleClip = AudioClip.Create("Dokkaebi Lock Rattle", sampleCount, 1, sampleRate, false);
        rotationLockRattleClip.SetData(samples, 0);

        const float errorDuration = 0.15f;
        int errorSampleCount = Mathf.CeilToInt(sampleRate * errorDuration);
        float[] errorSamples = new float[errorSampleCount];
        for (int i = 0; i < errorSampleCount; i++)
        {
            float time = (float)i / sampleRate;
            bool secondBeep = time >= 0.075f;
            float localTime = secondBeep ? time - 0.075f : time;
            float envelope = localTime < 0.055f ? Mathf.Sin(Mathf.PI * localTime / 0.055f) : 0f;
            float frequency = secondBeep ? 510f : 760f;
            errorSamples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * 0.38f;
        }

        holdBlockedErrorClip = AudioClip.Create("Changgui Hold Error", errorSampleCount, 1, sampleRate, false);
        holdBlockedErrorClip.SetData(errorSamples, 0);
    }

    private IEnumerator ShakeRotationLockedPiece(GameObject piece)
    {
        rotationLockShakePiece = piece;
        rotationLockShakeOffset = Vector3.zero;
        const float duration = 0.13f;
        float elapsed = 0f;

        while (elapsed < duration
            && rotationLockShakePiece != null
            && playerSpawner != null
            && playerSpawner.CurrentTetromino == rotationLockShakePiece)
        {
            rotationLockShakePiece.transform.position -= rotationLockShakeOffset;
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float strength = (1f - progress) * 0.11f;
            rotationLockShakeOffset = Vector3.right * (Mathf.Sin(progress * Mathf.PI * 7f) * strength);
            rotationLockShakePiece.transform.position += rotationLockShakeOffset;
            yield return null;
        }

        if (rotationLockShakePiece != null)
            rotationLockShakePiece.transform.position -= rotationLockShakeOffset;
        rotationLockShakeOffset = Vector3.zero;
        rotationLockShakePiece = null;
        rotationLockShakeCoroutine = null;
    }

    private void StopRotationLockShake()
    {
        if (rotationLockShakeCoroutine != null)
            StopCoroutine(rotationLockShakeCoroutine);
        if (rotationLockShakePiece != null)
            rotationLockShakePiece.transform.position -= rotationLockShakeOffset;
        rotationLockShakeOffset = Vector3.zero;
        rotationLockShakePiece = null;
        rotationLockShakeCoroutine = null;
    }

    public void NotifyHoldBlocked()
    {
        if (!IsHoldLocked) return;

        ShowMessage("창귀의 패시브로 HOLD를 사용할 수 없습니다.");
        if (Time.unscaledTime < nextHoldBlockedFeedbackTime) return;

        nextHoldBlockedFeedbackTime = Time.unscaledTime + 0.16f;
        if (rotationLockAudioSource != null && holdBlockedErrorClip != null)
            rotationLockAudioSource.PlayOneShot(holdBlockedErrorClip, 0.72f);
    }

    public bool ConsumeRandomizedSpawn()
    {
        if (!IsBattleActive || randomizedSpawnsRemaining <= 0) return false;
        randomizedSpawnsRemaining--;
        if (randomizedSpawnsRemaining <= 0) TryReturnJangsanbeomToBaseIdle();
        RefreshUi();
        return true;
    }

    private void QueueGarbageRows(int rows)
    {
        pendingGarbageRows += Mathf.Max(0, rows);
    }

    public void AddStartingGarbageRows(int rows)
    {
        if (!PvEMode.IsActive || rows <= 0) return;
        Player1_TetrisBlock.EnsureGridInitialized();
        AddGarbageRows(rows);
    }

    public int CancelPendingGarbageRows(int maximumRows)
    {
        if (!IsBattleActive || maximumRows <= 0) return 0;
        int cancelled = Mathf.Min(pendingGarbageRows, maximumRows);
        pendingGarbageRows -= cancelled;
        if (cancelled > 0)
        {
            ShowMessage($"마녀 정화: 예약 쓰레기 {cancelled}줄 상쇄");
            RefreshUi();
        }
        return cancelled;
    }

    public bool TryBeginMummySeal()
    {
        if (!IsBattleActive || sealPlacementsRemaining > 0 || sealCasting) return false;
        sealCasting = true;
        StartCoroutine(BeginMummySealAfterWarning(stageIndex, attackSequence));
        return true;
    }

    private IEnumerator BeginMummySealAfterWarning(int expectedStage, int expectedSequence)
    {
        ShowMessage("미라: 붕대 표식 2개 생성... 2초 후 봉인!");
        yield return new WaitForSeconds(2f);
        sealCasting = false;
        if (!IsBattleActive || expectedStage != stageIndex || expectedSequence != attackSequence) yield break;

        sealPlacementsRemaining = Monsters[stageIndex].IsBoss ? 3 : 5;
        ShowMessage($"붕대 봉인 성공! {sealPlacementsRemaining}블록 동안 몬스터 정지");
        RefreshUi();
    }

    public bool TryGhostReflect()
    {
        if (!IsBattleActive || lastMonsterAttackPower <= 0) return false;
        int reflectedPower = lastMonsterAttackPower;
        PlayGhostReflectProjectile();
        ApplyDamage(CalculateLineDamage(reflectedPower), 0, $"유령 거울 반격(위력 {reflectedPower})");
        return true;
    }

    private void PlayGhostReflectProjectile()
    {
        if (ghostReflectProjectileSprite == null)
            ghostReflectProjectileSprite = Resources.Load<Sprite>(GhostReflectProjectilePath);
        if (ghostReflectProjectileSprite == null) return;

        StartCoroutine(GhostReflectProjectileRoutine(ghostReflectProjectileSprite));
    }

    private IEnumerator GhostReflectProjectileRoutine(Sprite projectileSprite)
    {
        GameObject projectile = new GameObject("PvE Ghost Reflect Projectile");
        SpriteRenderer renderer = projectile.AddComponent<SpriteRenderer>();
        renderer.sprite = projectileSprite;
        renderer.sortingOrder = 1000;

        Vector3 start = GetGhostReflectStartPoint();
        Vector3 target = activeMonsterRig != null
            ? GetMonsterFaceFocusPoint(activeMonsterRig)
            : new Vector3(34f, 11f, 0f);
        start.z = -1f;
        target.z = -1f;

        float fullScale = 6f / Mathf.Max(0.01f, projectileSprite.bounds.size.y);
        Vector3 control = Vector3.Lerp(start, target, 0.5f) + Vector3.up * 3.2f;
        const float flightDuration = 0.72f;
        float elapsed = 0f;

        projectile.transform.position = start;
        projectile.transform.localScale = Vector3.one * fullScale * 0.55f;

        while (elapsed < flightDuration && projectile != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / flightDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            Vector3 firstLeg = Vector3.Lerp(start, control, eased);
            Vector3 secondLeg = Vector3.Lerp(control, target, eased);

            projectile.transform.position = Vector3.Lerp(firstLeg, secondLeg, eased)
                + Vector3.up * Mathf.Sin(t * Mathf.PI * 4f) * 0.12f;
            projectile.transform.localScale = Vector3.one * fullScale * Mathf.Lerp(0.55f, 1f, eased);
            projectile.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 3f) * 8f);
            renderer.color = Color.Lerp(new Color(0.62f, 0.92f, 1f, 0.82f), Color.white, eased);
            yield return null;
        }

        if (projectile == null) yield break;
        projectile.transform.position = target;

        const float impactDuration = 0.2f;
        elapsed = 0f;
        while (elapsed < impactDuration && projectile != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / impactDuration);
            projectile.transform.localScale = Vector3.one * fullScale * Mathf.Lerp(1f, 1.45f, t);
            Color color = Color.Lerp(Color.white, new Color(0.4f, 1f, 0.95f, 0f), t);
            renderer.color = color;
            yield return null;
        }

        if (projectile != null) Destroy(projectile);
    }

    private Vector3 GetGhostReflectStartPoint()
    {
        if (lineController != null
            && lineController.Player1SDAnim != null
            && lineController.player1Index >= 0
            && lineController.player1Index < lineController.Player1SDAnim.Length)
        {
            Animator playerAnimator = lineController.Player1SDAnim[lineController.player1Index];
            if (playerAnimator != null)
            {
                SpriteRenderer[] renderers = playerAnimator.GetComponentsInChildren<SpriteRenderer>(true);
                bool hasBounds = false;
                Bounds bounds = default;
                foreach (SpriteRenderer spriteRenderer in renderers)
                {
                    if (spriteRenderer == null || spriteRenderer.sprite == null) continue;
                    if (!hasBounds)
                    {
                        bounds = spriteRenderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(spriteRenderer.bounds);
                    }
                }

                if (hasBounds)
                    return new Vector3(bounds.max.x + 0.8f, bounds.center.y + 0.5f, 0f);
            }
        }

        Camera camera = Camera.main;
        if (camera != null)
        {
            float distance = Mathf.Abs(camera.transform.position.z);
            return camera.ViewportToWorldPoint(new Vector3(0.28f, 0.42f, distance));
        }

        return new Vector3(14f, 8f, 0f);
    }

    public bool TriggerWitchGrandPurification()
    {
        if (!IsBattleActive) return false;

        int fixedDamage = Monsters[stageIndex].IsBoss
            ? Mathf.CeilToInt(Monsters[stageIndex].MaxHp * 0.25f)
            : currentHp;
        currentHp = Mathf.Max(0, currentHp - fixedDamage);
        bool broke = ReduceBreak(Monsters[stageIndex].IsBoss ? 2 : MaxBreakGauge);
        ShowMessage(Monsters[stageIndex].IsBoss
            ? $"대정화! 보스 고정 피해 {fixedDamage}{(broke ? "  BREAK!" : string.Empty)}"
            : "대정화! 일반 몬스터 즉시 정화");
        RefreshUi();

        if (currentHp <= 0)
        {
            attackSequence++;
            attackPending = false;
            pendingGarbageRows = 0;
            pendingUnremoveableGarbageRows = 0;
            sealPlacementsRemaining = 0;
            sealCasting = false;
            ClearPlayerDebuffs();
            queuedBonusDamage = 0;
            queuedBonusBreak = 0;
            stageTransitioning = true;
            playerSpawner?.SetPvERoundPaused(true);
            StartCoroutine(AdvanceStage());
        }
        return true;
    }

    private void AddGarbageRows(int rows)
    {
        if (lineController == null)
        {
            ShowMessage("쓰레기 줄 컨트롤러를 찾을 수 없음");
            return;
        }

        for (int i = 0; i < rows; i++)
        {
            int emptyX = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width + 1);
            lineController.ApplyGarbageRow(1, emptyX);
        }
    }

    private void AddUnremoveableGarbageRows(int rows)
    {
        if (unremoveableGarbagePrefab == null)
        {
            unremoveableGarbagePrefab = Resources.Load<GameObject>("Unremoveable Block");
            if (unremoveableGarbagePrefab == null)
            {
                Debug.LogWarning("[PvE] 제거 불가 쓰레기 블록 프리팹을 찾지 못했습니다.");
                return;
            }
        }

        Player1_TetrisBlock.EnsureGridInitialized();
        Transform[,] grid = Player1_TetrisBlock.grid_1;
        int left = Player1_TetrisBlock.leftMostXAxis;
        int right = Player1_TetrisBlock.width;
        int bottom = Player1_TetrisBlock.bottomHeight;
        int top = Player1_TetrisBlock.height;

        for (int row = 0; row < rows; row++)
        {
            for (int y = top - 1; y >= bottom; y--)
            {
                for (int x = left; x <= right; x++)
                {
                    if (grid[x, y] == null) continue;
                    grid[x, y + 1] = grid[x, y];
                    grid[x, y] = null;
                    grid[x, y + 1].position += Vector3.up;
                }
            }

            for (int x = left; x <= right; x++)
            {
                GameObject block = Instantiate(unremoveableGarbagePrefab, new Vector3(x, bottom, 0f), Quaternion.identity);
                grid[x, bottom] = block.transform;
            }
        }

        ShowMessage("장산범의 제거 불가 쓰레기 줄이 올라옵니다!");
    }

    private IEnumerator AdvanceStage()
    {
        MonsterDefinition defeated = Monsters[stageIndex];
        ShowMessage($"{defeated.Name} 처치!");
        yield return new WaitForSeconds(1.5f);

        if (stageIndex >= Monsters.Length - 1)
        {
            EndBattle(true);
            yield break;
        }

        ResetPlayerBoardForNextRound();
        StartStage(stageIndex + 1);
        yield return StartCoroutine(PlayStageVersus());
        // 이전 라운드에서 늦게 도착한 줄 삭제/스킬 이벤트가 새 몹에게 들어가지 않도록
        // VS 연출 종료 후에도 짧은 입력 보호 구간을 둔다.
        combatUnlockTime = Time.time + 0.25f;
        stageTransitioning = false;
        playerSpawner?.SetPvERoundPaused(false);
        ShowMessage(Monsters[stageIndex].IsBoss ? "보스 전투 시작!" : $"{Monsters[stageIndex].Name} 출현!");
        RefreshUi();
    }

    private IEnumerator HideBattleUiDuringInitialVersus()
    {
        if (overlayCanvas == null || startGameMatch == null) yield break;

        overlayCanvas.enabled = false;
        startGameMatch.HideGameBoards();
        while (!startGameMatch.InitialVersusFinished)
        {
            SetPlayerBoardCellsVisible(false);
            ApplyInitialPvEVersusOpponent();
            yield return null;
        }
        SetPlayerBoardCellsVisible(true);

        // VS 연출이 끝나는 시점(게임 시작)에 일러스트를 내리고 애니메이션 리그를 켠다.
        if (startGameMatch.VsPlayer2object != null) startGameMatch.VsPlayer2object.SetActive(false);
        if (activeMonsterRig != null)
        {
            activeMonsterRig.SetActive(true);
            // 비활성 상태였던 동안 Animator가 멈춰 있었으므로, 켜진 뒤 실제 idle
            // 포즈가 적용된 프레임을 기준으로 크기/위치를 다시 맞춘다.
            StartCoroutine(RefitAnimatedMonsterAfterIdleFrame(activeMonsterRig));
        }
        overlayCanvas.enabled = true;
    }

    private void ApplyInitialPvEVersusOpponent()
    {
        if (startGameMatch == null || startGameMatch.VsPlayer2object == null) return;

        Sprite opponentSprite = LoadVersusMonsterSprite(stageIndex);
        bool useStaticOpponentImage = opponentSprite != null;
        startGameMatch.VsPlayer2object.SetActive(useStaticOpponentImage);
        if (activeMonsterRig != null) activeMonsterRig.SetActive(!useStaticOpponentImage);
        if (!useStaticOpponentImage || startGameMatch.VsPlayer2 == null) return;

        startGameMatch.VsPlayer2.sprite = opponentSprite;
        startGameMatch.VsPlayer2.preserveAspect = true;
        startGameMatch.VsPlayer2.color = Color.white;
    }

    private IEnumerator PlayStageVersus()
    {
        if (startGameMatch == null)
            startGameMatch = FindAnyObjectByType<StartGameMatch>(FindObjectsInactive.Include);

        if (startGameMatch == null || startGameMatch.VsStart == null)
        {
            Debug.LogWarning($"[PvE] ROUND {stageIndex + 1} VS 연출 오브젝트를 찾지 못했습니다.");
            yield return new WaitForSeconds(1.5f);
            yield break;
        }

        if (overlayCanvas != null) overlayCanvas.enabled = false;
        startGameMatch.HideGameBoards();
        SetPlayerBoardCellsVisible(false);

        // 첫 라운드에서 끝난 Animator 상태와 end 트리거를 확실하게 제거하기 위해
        // VS 부모를 한 프레임 껐다가 모든 자식을 초기화한 뒤 다시 켠다.
        startGameMatch.VsStart.SetActive(false);
        if (startGameMatch.Vs != null) startGameMatch.Vs.SetActive(true);
        if (startGameMatch.VsPlayer1object != null) startGameMatch.VsPlayer1object.SetActive(true);

        Sprite opponentSprite = LoadVersusMonsterSprite(stageIndex);
        bool useStaticOpponentImage = opponentSprite != null;
        if (startGameMatch.VsPlayer2object != null)
            startGameMatch.VsPlayer2object.SetActive(useStaticOpponentImage);
        if (useStaticOpponentImage && startGameMatch.VsPlayer2 != null)
        {
            startGameMatch.VsPlayer2.sprite = opponentSprite;
            startGameMatch.VsPlayer2.preserveAspect = true;
            startGameMatch.VsPlayer2.color = Color.white;
        }
        if (activeMonsterRig != null) activeMonsterRig.SetActive(!useStaticOpponentImage);

        Animator[] versusAnimators = startGameMatch.VsStart.GetComponentsInChildren<Animator>(true);
        foreach (Animator animator in versusAnimators)
        {
            if (animator == startGameMatch.Vsanimator) animator.ResetTrigger("end");
            animator.Rebind();
            animator.Update(0f);
        }

        yield return null;
        startGameMatch.VsStart.SetActive(true);
        Debug.Log($"[PvE] ROUND {stageIndex + 1} {Monsters[stageIndex].Name} VS 연출 시작");

        yield return new WaitForSeconds(1.8f);
        if (startGameMatch.Vsanimator != null) startGameMatch.Vsanimator.SetTrigger("end");
        yield return new WaitForSeconds(1.4f);

        if (startGameMatch.VsPlayer1object != null) startGameMatch.VsPlayer1object.SetActive(false);
        if (startGameMatch.VsPlayer2object != null) startGameMatch.VsPlayer2object.SetActive(false);
        startGameMatch.VsStart.SetActive(false);
        SetPlayerBoardCellsVisible(true);
        if (activeMonsterRig != null) activeMonsterRig.SetActive(true);
        if (startGameMatch.GamePlayer1 != null) startGameMatch.GamePlayer1.SetActive(true);
        if (startGameMatch.GamePlayer2 != null) startGameMatch.GamePlayer2.SetActive(false);
        if (overlayCanvas != null) overlayCanvas.enabled = true;
    }

    private Sprite LoadVersusMonsterSprite(int index)
    {
        switch (index)
        {
            case 0:
                if (changguiVersusSprite == null)
                    changguiVersusSprite = Resources.Load<Sprite>("PvE/Monsters/ChangguiVS");
                return changguiVersusSprite;
            case 1:
                if (dokkaebiVersusSprite == null)
                    dokkaebiVersusSprite = Resources.Load<Sprite>("PvE/Monsters/DokkaebiVS");
                return dokkaebiVersusSprite;
            case 2:
                if (gumihoVersusSprite == null)
                    gumihoVersusSprite = Resources.Load<Sprite>("PvE/Monsters/GumihoVS");
                return gumihoVersusSprite;
            case 3:
                if (jangsanbeomVersusSprite == null)
                    jangsanbeomVersusSprite = Resources.Load<Sprite>("PvE/Monsters/JangsanbeomVS");
                return jangsanbeomVersusSprite;
            default:
                return null;
        }
    }

    private static void SetPlayerBoardCellsVisible(bool visible)
    {
        Player1_TetrisBlock.EnsureGridInitialized();
        Transform[,] grid = Player1_TetrisBlock.grid_1;
        if (grid == null) return;

        for (int x = 0; x < grid.GetLength(0); x++)
        {
            for (int y = 0; y < grid.GetLength(1); y++)
            {
                Transform cell = grid[x, y];
                if (cell != null && cell.gameObject.activeSelf != visible)
                    cell.gameObject.SetActive(visible);
            }
        }
    }

    private void ResetPlayerBoardForNextRound()
    {
        Player1_TetrisBlock.EnsureGridInitialized();

        Transform[,] grid = Player1_TetrisBlock.grid_1;
        if (grid != null)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                for (int y = 0; y < grid.GetLength(1); y++)
                {
                    if (grid[x, y] != null) Destroy(grid[x, y].gameObject);
                    grid[x, y] = null;
                }
            }
        }

        Player1_TetrisBlock.ResetMatchStatistics();
        characterSkillController?.PrepareBoardForStage();
        playerSpawner?.ResetForPvERound();
    }


    private void HandleGameOver()
    {
        if (!battleEnded) EndBattle(false);
    }

    private void EndBattle(bool victory)
    {
        battleEnded = true;
        attackSequence++;
        attackPending = false;
        pendingGarbageRows = 0;
        pendingUnremoveableGarbageRows = 0;
        sealPlacementsRemaining = 0;
        sealCasting = false;
        ClearPlayerDebuffs();
        queuedBonusDamage = 0;
        queuedBonusBreak = 0;
        stageTransitioning = false;

        if (playerSpawner != null) playerSpawner.enabled = false;
        foreach (Player1_TetrisBlock block in FindObjectsByType<Player1_TetrisBlock>())
            block.enabled = false;

        StartCoroutine(PlayPvEWinnerCinematic(victory));
    }

    private IEnumerator PlayPvEWinnerCinematic(bool victory)
    {
        // Destroy()는 프레임 끝에 처리되므로 먼저 비활성화하지 않으면
        // 카메라가 움직이는 첫 프레임에 현재/고스트/고정 블록이 함께 보인다.
        HidePlayerBlockVisualsForCinematic();
        playerSpawner?.ClearAllVisuals();
        if (lineController != null)
        {
            if (lineController.player1Canvas != null) lineController.player1Canvas.SetActive(false);
            if (lineController.player2Canvas != null) lineController.player2Canvas.SetActive(false);
        }
        if (overlayCanvas != null) overlayCanvas.gameObject.SetActive(false);

        Camera camera = lineController != null && lineController.zoomCamera != null
            ? lineController.zoomCamera
            : Camera.main;
        if (camera == null)
        {
            yield return new WaitForSecondsRealtime(2f);
            ReturnToLobby();
            yield break;
        }

        Vector3 initialCameraPosition = camera.transform.position;
        float initialCameraSize = camera.orthographicSize;
        float cinematicZoomSize = victory ? 5f : GetMonsterCinematicZoomSize();
        Vector3 focusPoint;
        Vector3 targetCameraPosition;

        if (victory)
        {
            Animator winnerAnimator = null;
            if (lineController != null
                && lineController.Player1SDAnim != null
                && lineController.player1Index >= 0
                && lineController.player1Index < lineController.Player1SDAnim.Length)
            {
                winnerAnimator = lineController.Player1SDAnim[lineController.player1Index];
            }

            if (winnerAnimator != null)
            {
                winnerAnimator.gameObject.SetActive(true);
                winnerAnimator.SetTrigger("Win");
            }

            ClearAnimatedMonster();
            targetCameraPosition = new Vector3(9f, 5f, initialCameraPosition.z);
            focusPoint = new Vector3(9f, 13f, 0f);
        }
        else
        {
            if (monsterAnimationCoroutine != null)
            {
                StopCoroutine(monsterAnimationCoroutine);
                monsterAnimationCoroutine = null;
            }

            if (activeMonsterAnimator != null)
            {
                activeMonsterAnimator.Play(GetMonsterFinisherState(), 0, 0f);
                // Play() 직후에는 이전 idle 포즈의 렌더러 좌표가 남아 있을 수 있으므로
                // 종료 모션 첫 포즈를 즉시 평가한 뒤 얼굴 위치를 계산한다.
                activeMonsterAnimator.Update(0f);
            }

            focusPoint = activeMonsterRig != null
                ? GetMonsterFaceFocusPoint(activeMonsterRig)
                : new Vector3(36f, 13f, 0f);
            targetCameraPosition = new Vector3(focusPoint.x, focusPoint.y, initialCameraPosition.z);
        }

        Material maskMaterial = lineController != null ? lineController.circleMaskMaterial : null;
        GameObject circleWipe = lineController != null ? lineController.CircleWipe : null;
        if (circleWipe != null) circleWipe.SetActive(true);
        if (maskMaterial != null)
        {
            maskMaterial.SetFloat("_Cutoff", 1.5f);
            maskMaterial.SetVector("_Center", camera.WorldToViewportPoint(focusPoint));
        }

        const float zoomDuration = 1.8f;
        float elapsed = 0f;
        while (elapsed < zoomDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / zoomDuration));

            // 몬스터별 고정 루트 위치/크기와 종료 공격 모션을 모두 반영한다.
            // 얼굴 본이 움직여도 매 프레임 카메라 목표를 갱신해 얼굴이 중앙에 남는다.
            if (!victory && activeMonsterRig != null)
            {
                focusPoint = GetMonsterFaceFocusPoint(activeMonsterRig);
                targetCameraPosition = new Vector3(focusPoint.x, focusPoint.y, initialCameraPosition.z);
            }

            camera.transform.position = Vector3.Lerp(initialCameraPosition, targetCameraPosition, t);
            camera.orthographicSize = Mathf.Lerp(initialCameraSize, cinematicZoomSize, t);
            if (maskMaterial != null)
            {
                // 카메라가 이동하면 얼굴의 뷰포트 좌표도 달라지므로
                // 원형 마스크 중심을 매 프레임 얼굴 위치에 다시 맞춘다.
                maskMaterial.SetVector("_Center", camera.WorldToViewportPoint(focusPoint));
                maskMaterial.SetFloat("_Cutoff", Mathf.Lerp(1.5f, 0.2f, t));
            }
            yield return null;
        }

        float holdElapsed = 0f;
        while (holdElapsed < 2.5f)
        {
            holdElapsed += Time.unscaledDeltaTime;
            if (!victory && activeMonsterRig != null)
            {
                focusPoint = GetMonsterFaceFocusPoint(activeMonsterRig);
                camera.transform.position = new Vector3(focusPoint.x, focusPoint.y, initialCameraPosition.z);
                if (maskMaterial != null)
                    maskMaterial.SetVector("_Center", camera.WorldToViewportPoint(focusPoint));
            }
            yield return null;
        }

        if (circleWipe != null) circleWipe.SetActive(false);
        if (maskMaterial != null) maskMaterial.SetFloat("_Cutoff", 1.5f);
        ReturnToLobby();
    }

    private void HidePlayerBlockVisualsForCinematic()
    {
        foreach (Player1_TetrisBlock block in FindObjectsByType<Player1_TetrisBlock>(FindObjectsInactive.Include))
        {
            if (block == null) continue;
            if (block.GhostPiece != null) block.GhostPiece.SetActive(false);
            block.gameObject.SetActive(false);
        }

        Transform[,] grid = Player1_TetrisBlock.grid_1;
        if (grid == null) return;

        for (int x = 0; x < grid.GetLength(0); x++)
        {
            for (int y = 0; y < grid.GetLength(1); y++)
            {
                Transform cell = grid[x, y];
                if (cell != null) cell.gameObject.SetActive(false);
            }
        }
    }

    private string GetMonsterFinisherState()
    {
        switch (stageIndex)
        {
            case 0: return "changgui_atk";
            case 1: return "dokkaebi_atk";
            case 2: return "gumiho_char";
            default: return "jangsanbeom_atk";
        }
    }

    private float GetMonsterCinematicZoomSize()
    {
        int profileIndex = Mathf.Clamp(stageIndex, 0, MonsterCinematicProfiles.Length - 1);
        return MonsterCinematicProfiles[profileIndex].ZoomSize;
    }

    private Vector3 GetMonsterFaceFocusPoint(GameObject monsterRig)
    {
        SpriteRenderer[] renderers = monsterRig.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers.Length == 0) return monsterRig.transform.position;

        // 전체 몸의 비율이 아니라 실제 얼굴을 그리는 레이어를 직접 찾는다.
        // 창귀는 head, 도깨비/구미호는 눈 흰자, 장산범은 가면이 얼굴 기준이다.
        int profileIndex = Mathf.Clamp(stageIndex, 0, MonsterCinematicProfiles.Length - 1);
        MonsterCinematicSettings profile = MonsterCinematicProfiles[profileIndex];

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];
            if (renderer == null || renderer.sprite == null) continue;
            if (!string.Equals(renderer.sprite.name, profile.FaceSpriteName, System.StringComparison.OrdinalIgnoreCase)) continue;

            Bounds faceBounds = renderer.bounds;
            return new Vector3(
                faceBounds.center.x + faceBounds.extents.x * profile.FaceCorrection.x,
                faceBounds.center.y + faceBounds.extents.y * profile.FaceCorrection.y,
                faceBounds.center.z);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        // 각 원본 PSB의 전체 실루엣 안에서 실제 얼굴 중심을 측정한 좌표다.
        // 불꽃, 꼬리, 방망이처럼 바운드를 크게 만드는 장식 때문에 공통 head 본은 사용하지 않는다.
        Vector2 normalizedFace;
        switch (stageIndex)
        {
            case 0: // 창귀: 사람 얼굴 기준(뒤쪽 호랑이는 제외)
                normalizedFace = new Vector2(0.50f, 0.69f);
                break;
            case 1: // 도깨비: 오른쪽 방망이 때문에 얼굴이 실루엣 중심보다 왼쪽
                normalizedFace = new Vector2(0.43f, 0.82f);
                break;
            case 2: // 구미호: 위아래 꼬리 사이의 얼굴
                normalizedFace = new Vector2(0.50f, 0.72f);
                break;
            default: // 장산범: 긴 털과 꼬리보다 훨씬 위에 있는 가면
                normalizedFace = new Vector2(0.50f, 0.86f);
                break;
        }

        return new Vector3(
            Mathf.Lerp(bounds.min.x, bounds.max.x, normalizedFace.x),
            Mathf.Lerp(bounds.min.y, bounds.max.y, normalizedFace.y),
            bounds.center.z);
    }

    private static Vector3 GetMonsterVisualCenter(GameObject monsterRig)
    {
        SpriteRenderer[] renderers = monsterRig.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers.Length == 0) return monsterRig.transform.position;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds.center;
    }

    public void Retry()
    {
        Time.timeScale = 1f;
        PvEMode.Begin();
        SceneManager.LoadScene(PvEMode.GameScene);
    }

    public void ReturnToLobby()
    {
        Time.timeScale = 1f;
        PvEMode.End();
        OnlineManager.Instance?.Disconnect();
        SceneManager.LoadScene("OnlineLobby");
    }

    private void RefreshUi()
    {
        ApplyMonsterHpSkin();
        float hpRatio = Monsters[stageIndex].MaxHp > 0
            ? (float)currentHp / Monsters[stageIndex].MaxHp
            : 0f;
        bool useSimpleHpBar = monsterSimpleHpRoot != null;
        if (monsterSimpleHpRoot != null)
        {
            monsterSimpleHpRoot.SetActive(true);
            ApplyMonsterSimpleHpLayout();
            if (monsterSimpleHpGroove != null)
                monsterSimpleHpGroove.color = MonsterHpGrooveColors[stageIndex];
            if (monsterSimpleHpFill != null)
            {
                monsterSimpleHpFill.color = MonsterHpFillColors[stageIndex];
                SetVerticalFill(monsterSimpleHpFill, hpRatio);
            }
        }

        if (monsterHpFill != null)
        {
            monsterHpFill.gameObject.SetActive(!useSimpleHpBar && hpRatio > 0f);
            if (!useSimpleHpBar) SetVerticalFill(monsterHpFill, hpRatio);
        }

        if (monsterHpShadow != null)
            monsterHpShadow.color = new Color(0.01f, 0f, 0.02f, 0.72f);
        if (monsterHpFrame != null)
            monsterHpFrame.color = Color.white;
        if (monsterHpFill != null)
            monsterHpFill.color = Color.white;

        UpdateCombatVisuals();
    }

    private void ApplyMonsterSimpleHpLayout()
    {
        if (monsterSimpleHpGroove == null || monsterSimpleHpFill == null) return;

        Vector2 grooveSize = MonsterHpGrooveSizes[stageIndex];
        RectTransform grooveRect = monsterSimpleHpGroove.rectTransform;
        grooveRect.anchoredPosition = MonsterHpGrooveOffsets[stageIndex];
        grooveRect.sizeDelta = grooveSize;

        RectTransform fillRect = monsterSimpleHpFill.rectTransform;
        fillRect.anchoredPosition = new Vector2(0f, 6f);
        fillRect.sizeDelta = new Vector2(grooveSize.x - 12f, -12f);
    }

    private void ApplyMonsterHpSkin()
    {
        if (monsterHpFrame == null || monsterHpFill == null) return;
        if (appliedMonsterHpSkinIndex == stageIndex && monsterHpFill.sprite != null) return;

        Sprite skin = monsterHpSkins[stageIndex];
        if (skin == null)
        {
            skin = LoadUiEffectSprite(MonsterHpSkinPaths[stageIndex]);
            monsterHpSkins[stageIndex] = skin;
        }
        if (skin == null) return;

        if (monsterHpShadow != null) monsterHpShadow.sprite = skin;
        monsterHpFrame.sprite = skin;
        monsterHpFill.sprite = skin;
        appliedMonsterHpSkinIndex = stageIndex;
    }

    private void ShowMessage(string message)
    {
        // 전투 안내 문구도 클린한 화면을 위해 표시하지 않는다.
    }

    private void BuildPrototypeUi()
    {
        GameObject canvasObject = new GameObject("PvE Prototype UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlayCanvas = canvasObject.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 200;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 전투 HUD는 글자 없이 몬스터, HP, 스킬 상태 효과만 보여준다.
        GameObject monsterHud = new GameObject("Monster HUD", typeof(RectTransform));
        monsterHud.transform.SetParent(overlayCanvas.transform, false);
        RectTransform hudRect = monsterHud.GetComponent<RectTransform>();
        hudRect.anchorMin = Vector2.zero;
        hudRect.anchorMax = Vector2.one;
        hudRect.offsetMin = Vector2.zero;
        hudRect.offsetMax = Vector2.zero;

        GameObject portrait = CreateImage("Monster Portrait", monsterHud.transform, Color.clear);
        RectTransform portraitRect = portrait.GetComponent<RectTransform>();
        portraitRect.anchorMin = new Vector2(0.5f, 1f);
        portraitRect.anchorMax = new Vector2(0.5f, 1f);
        portraitRect.pivot = new Vector2(0.5f, 1f);
        portraitRect.anchoredPosition = new Vector2(420f, -105f);
        portraitRect.sizeDelta = new Vector2(680f, 680f);
        monsterPortrait = portrait.GetComponent<Image>();
        monsterPortrait.preserveAspect = true;

        CreateTextlessMonsterHpBar(monsterHud.transform, new Vector2(790f, -210f));
        BuildCombatEffectUi(overlayCanvas.transform);

        resultPanel = CreateImage("Result Panel", overlayCanvas.transform, new Color(0.02f, 0.01f, 0.04f, 0.96f));
        RectTransform resultRect = resultPanel.GetComponent<RectTransform>();
        resultRect.anchorMin = new Vector2(0.25f, 0.25f);
        resultRect.anchorMax = new Vector2(0.75f, 0.75f);
        resultRect.offsetMin = Vector2.zero;
        resultRect.offsetMax = Vector2.zero;

        resultText = CreateText("Result Text", resultPanel.transform, new Vector2(0f, -100f), new Vector2(800f, 180f), 42f, TextAlignmentOptions.Center, Color.white);
        Button retryButton = CreateButton("Retry", resultPanel.transform, "RETRY", new Vector2(-170f, -320f), new Vector2(280f, 70f), new Color(0.38f, 0.1f, 0.5f));
        retryButton.onClick.AddListener(Retry);
        Button resultLobbyButton = CreateButton("Result Lobby", resultPanel.transform, "LOBBY", new Vector2(170f, -320f), new Vector2(280f, 70f), new Color(0.2f, 0.18f, 0.25f));
        resultLobbyButton.onClick.AddListener(ReturnToLobby);
        resultPanel.SetActive(false);
    }

    private void CreateTextlessMonsterHpBar(Transform parent, Vector2 anchoredPosition)
    {
        Vector2 gaugeSize = new Vector2(300f, 650f);

        monsterHpShadow = CreateAnchoredImage(
            "Monster HP Shadow",
            parent,
            anchoredPosition + new Vector2(8f, -8f),
            gaugeSize,
            new Color(0.01f, 0f, 0.02f, 0.72f));
        monsterHpShadow.preserveAspect = true;

        monsterHpFrame = CreateAnchoredImage(
            "Monster HP Depleted Skin",
            parent,
            anchoredPosition,
            gaugeSize,
            new Color(0.17f, 0.14f, 0.22f, 0.92f));
        monsterHpFrame.preserveAspect = true;

        monsterHpFill = CreateAnchoredImage(
            "Monster HP Active Skin",
            parent,
            anchoredPosition,
            gaugeSize,
            Color.white);
        monsterHpFill.preserveAspect = true;
        monsterHpFill.type = Image.Type.Filled;
        monsterHpFill.fillMethod = Image.FillMethod.Vertical;
        monsterHpFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        monsterHpFill.fillAmount = 1f;

        CreateMonsterSimpleHpBar(parent, anchoredPosition, gaugeSize);

        ApplyMonsterHpSkin();
    }

    private void CreateMonsterSimpleHpBar(Transform parent, Vector2 anchoredPosition, Vector2 gaugeSize)
    {
        monsterSimpleHpRoot = new GameObject("Monster Simple HP Bar", typeof(RectTransform));
        monsterSimpleHpRoot.transform.SetParent(parent, false);
        RectTransform rootRect = monsterSimpleHpRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 1f);
        rootRect.anchorMax = new Vector2(0.5f, 1f);
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = anchoredPosition;
        rootRect.sizeDelta = gaugeSize;

        monsterSimpleHpGroove = CreateCenteredImage(
            "Monster HP Empty Groove",
            monsterSimpleHpRoot.transform,
            new Vector2(0f, -4f),
            new Vector2(58f, 324f),
            MonsterHpGrooveColors[0]);

        monsterSimpleHpFill = CreateCenteredImage(
            "Monster Colored HP Fill",
            monsterSimpleHpGroove.transform,
            Vector2.zero,
            new Vector2(46f, 312f),
            MonsterHpFillColors[0]);
        RectTransform fillRect = monsterSimpleHpFill.rectTransform;
        fillRect.anchorMin = new Vector2(0.5f, 0f);
        fillRect.anchorMax = new Vector2(0.5f, 1f);
        fillRect.pivot = new Vector2(0.5f, 0f);
        fillRect.anchoredPosition = new Vector2(0f, 6f);
        fillRect.sizeDelta = new Vector2(46f, -12f);

        Image shine = CreateCenteredImage(
            "Monster HP Shine",
            monsterSimpleHpFill.transform,
            new Vector2(-13f, 0f),
            new Vector2(5f, 0f),
            new Color(0.78f, 1f, 0.96f, 0.34f));
        RectTransform shineRect = shine.rectTransform;
        shineRect.anchorMin = new Vector2(0.5f, 0f);
        shineRect.anchorMax = new Vector2(0.5f, 1f);
        shineRect.sizeDelta = new Vector2(5f, 0f);

        monsterSimpleHpRoot.transform.SetAsLastSibling();
    }

    private void BuildCombatEffectUi(Transform parent)
    {
        debuffFxRoot = new GameObject("Textless Skill Effects", typeof(RectTransform));
        debuffFxRoot.transform.SetParent(parent, false);
        RectTransform rootRect = debuffFxRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        debuffEdges = new[]
        {
            CreateAnchoredImage("Skill Edge Top", debuffFxRoot.transform, new Vector2(0f, -5f), new Vector2(1920f, 10f), Color.clear),
            CreateAnchoredImage("Skill Edge Bottom", debuffFxRoot.transform, new Vector2(0f, -1070f), new Vector2(1920f, 10f), Color.clear),
            CreateAnchoredImage("Skill Edge Left", debuffFxRoot.transform, new Vector2(-955f, 0f), new Vector2(10f, 1080f), Color.clear),
            CreateAnchoredImage("Skill Edge Right", debuffFxRoot.transform, new Vector2(955f, 0f), new Vector2(10f, 1080f), Color.clear),
        };

        debuffPipRoot = CreateAnchoredEffectRoot(
            "Skill Duration Dots",
            debuffFxRoot.transform,
            new Vector2(0f, -92f),
            new Vector2(140f, 24f));
        Sprite dotSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
        debuffPips = new Image[5];
        for (int i = 0; i < debuffPips.Length; i++)
        {
            Image dot = CreateCenteredImage(
                $"Skill Duration Dot {i + 1}",
                debuffPipRoot.transform,
                new Vector2(-36f + i * 18f, 0f),
                new Vector2(10f, 10f),
                Color.clear);
            dot.sprite = dotSprite;
            dot.preserveAspect = true;
            debuffPips[i] = dot;
        }

        BuildTargetedStatusEffectUi();
        debuffFxRoot.SetActive(false);
    }

    private void BuildTargetedStatusEffectUi()
    {
        gumihoScreenTone = CreateImage(
            "Gumiho Enchantment Screen Tone",
            debuffFxRoot.transform,
            new Color(0.48f, 0.08f, 0.68f, 0f)).GetComponent<Image>();
        RectTransform toneRect = gumihoScreenTone.rectTransform;
        toneRect.anchorMin = Vector2.zero;
        toneRect.anchorMax = Vector2.one;
        toneRect.offsetMin = Vector2.zero;
        toneRect.offsetMax = Vector2.zero;
        gumihoScreenTone.raycastTarget = false;
        gumihoScreenTone.transform.SetAsFirstSibling();
        gumihoScreenTone.gameObject.SetActive(false);

        if (holdUiImage != null)
        {
            RectTransform overlayRect = overlayCanvas.transform as RectTransform;
            changguiHoldSealRoot = CreateUiOverlayRoot("Changgui Hold Seal", overlayRect, new Vector2(190f, 126f), Vector2.zero);
            Image holdSeal = CreateCenteredImage("Hold Seal Artwork", changguiHoldSealRoot.transform, Vector2.zero, new Vector2(190f, 126f), Color.white);
            holdSeal.sprite = changguiHoldSealSprite;
            holdSeal.preserveAspect = true;
            changguiHoldSealRoot.SetActive(stageIndex == 0);

            gumihoHoldMagicRoot = CreateUiOverlayRoot("Gumiho Hold Magic Circle", overlayRect, new Vector2(210f, 146f), Vector2.zero);
            Sprite dotSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI * 2f / 12f;
                Image rune = CreateCenteredImage(
                    $"Hold Magic Rune {i + 1}",
                    gumihoHoldMagicRoot.transform,
                    new Vector2(Mathf.Cos(angle) * 74f, Mathf.Sin(angle) * 48f),
                    new Vector2(i % 3 == 0 ? 11f : 7f, i % 3 == 0 ? 11f : 7f),
                    i % 2 == 0 ? new Color(0.95f, 0.25f, 1f, 0.9f) : new Color(0.48f, 0.18f, 1f, 0.88f));
                rune.sprite = dotSprite;
                rune.preserveAspect = true;
            }
            gumihoHoldMagicRoot.SetActive(false);
        }

        if (nextUiImage != null)
        {
            RectTransform overlayRect = overlayCanvas.transform as RectTransform;
            changguiNextObscurerRoot = CreateUiOverlayRoot(
                "Changgui Next Fog Seal",
                overlayRect,
                new Vector2(176f, 430f),
                Vector2.zero);
            Image nextFog = CreateCenteredImage("Next Fog Artwork", changguiNextObscurerRoot.transform, Vector2.zero, new Vector2(176f, 430f), Color.white);
            nextFog.sprite = changguiNextFogSprite;
            nextFog.preserveAspect = true;
            changguiNextObscurerRoot.SetActive(false);
        }
    }

    private static Sprite LoadUiEffectSprite(string resourcePath)
    {
        // 자동 슬라이스된 Multiple Sprite의 첫 조각이 선택되지 않도록
        // 원본 텍스처 전체 영역으로 UI Sprite를 만든다.
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture != null)
        {
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        Sprite importedSprite = Resources.Load<Sprite>(resourcePath);
        if (importedSprite == null)
        {
            Debug.LogWarning($"[PvE] UI 효과 이미지를 불러오지 못했습니다: Resources/{resourcePath}.png");
            return null;
        }
        return importedSprite;
    }

    private static GameObject CreateUiOverlayRoot(string name, RectTransform parent, Vector2 size, Vector2 position)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return root;
    }

    private static GameObject CreateAnchoredEffectRoot(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return root;
    }

    private void UpdateCombatVisuals()
    {
        if (debuffFxRoot == null) return;

        RestoreEffectRendererColors();
        RestoreTargetUiColors();

        MonsterEffect visualEffect = MonsterEffect.BossCycle;
        int remaining = 0;
        bool hasEffect = false;

        if (randomizedSpawnsRemaining > 0)
        {
            visualEffect = MonsterEffect.RandomNext;
            remaining = randomizedSpawnsRemaining;
            hasEffect = true;
        }
        else if (activeDebuff != PlayerDebuff.None || pendingDebuff != PlayerDebuff.None)
        {
            PlayerDebuff shownDebuff = activeDebuff != PlayerDebuff.None ? activeDebuff : pendingDebuff;
            visualEffect = ToMonsterEffect(shownDebuff);
            remaining = activeDebuff != PlayerDebuff.None
                ? activeDebuffPlacementsRemaining
                : pendingDebuffPlacements;
            hasEffect = remaining > 0;
        }

        UpdateRotationLockWorldVisual(IsRotationLocked);
        UpdateChangguiTargetVisuals(randomizedSpawnsRemaining > 0);
        UpdateGumihoTargetVisuals(IsHorizontalInputReversed, IsHoldHardDropSwapped);

        if (hasEffect && (!combatEffectWasActive || previousCombatEffect != visualEffect))
            combatEffectFlashStartedAt = Time.unscaledTime;

        combatEffectWasActive = hasEffect;
        if (hasEffect) previousCombatEffect = visualEffect;

        float flashAge = Time.unscaledTime - combatEffectFlashStartedAt;
        float activationFlash = flashAge < 0.55f
            ? Mathf.Pow(1f - Mathf.Clamp01(flashAge / 0.55f), 2f)
            : 0f;
        bool visible = hasEffect || attackWarningVisual || activationFlash > 0f;
        debuffFxRoot.SetActive(visible);
        if (!visible) return;

        Color effectColor = attackWarningVisual
            ? new Color(1f, 0.34f, 0.08f, 1f)
            : GetEffectColor(visualEffect);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (attackWarningVisual ? 12f : 5f));
        float warningAlpha = attackWarningVisual ? Mathf.Lerp(0.12f, 0.62f, pulse) : 0f;
        float edgeAlpha = Mathf.Max(warningAlpha, activationFlash * 0.72f);
        foreach (Image edge in debuffEdges)
            edge.color = new Color(effectColor.r, effectColor.g, effectColor.b, edgeAlpha);

        debuffPipRoot.SetActive(hasEffect);
        for (int i = 0; i < debuffPips.Length; i++)
        {
            bool isRemaining = hasEffect && i < remaining;
            debuffPips[i].gameObject.SetActive(isRemaining);
            if (!isRemaining) continue;

            debuffPips[i].color = new Color(effectColor.r, effectColor.g, effectColor.b, 0.82f);
            float dotPulse = 0.9f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f + i * 0.7f);
            debuffPips[i].rectTransform.localScale = new Vector3(dotPulse, dotPulse, 1f);
        }

        if (hasEffect)
            ApplyTargetEffect(visualEffect, effectColor, pulse);
    }

    private void UpdateChangguiTargetVisuals(bool randomNextActive)
    {
        bool holdLocked = IsHoldLocked;
        SyncHoldOverlayPosition(changguiHoldSealRoot, Vector2.zero);
        if (changguiHoldSealRoot != null)
            changguiHoldSealRoot.SetActive(holdLocked);
        if (holdLocked && playerSpawner != null)
            TintTetromino(playerSpawner.HoldTetromino, new Color(0.28f, 0.3f, 0.34f, 1f), 0.78f);

        SyncRectOverlayPosition(changguiNextObscurerRoot, nextUiImage != null ? nextUiImage.rectTransform : null, new Vector2(0f, -238f));
        if (changguiNextObscurerRoot != null)
            changguiNextObscurerRoot.SetActive(randomNextActive);
    }

    private void UpdateGumihoTargetVisuals(bool reverseActive, bool swapActive)
    {
        bool enchanted = reverseActive || swapActive;
        if (gumihoScreenTone != null)
        {
            gumihoScreenTone.gameObject.SetActive(enchanted);
            if (enchanted)
            {
                float tonePulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
                Color tone = reverseActive
                    ? new Color(0.46f, 0.06f, 0.62f, Mathf.Lerp(0.055f, 0.1f, tonePulse))
                    : new Color(0.62f, 0.06f, 0.58f, Mathf.Lerp(0.06f, 0.115f, tonePulse));
                gumihoScreenTone.color = tone;
            }
        }

        if (gumihoHoldMagicRoot != null)
        {
            SyncHoldOverlayPosition(gumihoHoldMagicRoot, Vector2.zero);
            gumihoHoldMagicRoot.SetActive(swapActive);
            if (swapActive)
                gumihoHoldMagicRoot.transform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 32f);
        }

        UpdateReverseArrowWorldVisual(reverseActive);
        UpdateHardDropMagicWorldVisual(swapActive);
    }

    private void SyncHoldOverlayPosition(GameObject overlay, Vector2 offset)
    {
        if (overlay == null) return;

        if (playerSpawner != null && playerSpawner.holdTetrominoLocation != null && Camera.main != null)
        {
            Vector2 screenPoint = Camera.main.WorldToScreenPoint(playerSpawner.holdTetrominoLocation.transform.position);
            SetOverlayScreenPosition(overlay, screenPoint, offset);
            return;
        }

        SyncRectOverlayPosition(overlay, holdUiImage != null ? holdUiImage.rectTransform : null, offset);
    }

    private void SyncRectOverlayPosition(GameObject overlay, RectTransform target, Vector2 offset)
    {
        if (overlay == null || target == null) return;

        Canvas targetCanvas = target.GetComponentInParent<Canvas>();
        Camera targetCamera = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? targetCanvas.worldCamera
            : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(targetCamera, target.TransformPoint(target.rect.center));
        SetOverlayScreenPosition(overlay, screenPoint, offset);
    }

    private void SetOverlayScreenPosition(GameObject overlay, Vector2 screenPoint, Vector2 offset)
    {
        if (overlay == null || overlayCanvas == null) return;

        RectTransform canvasRect = overlayCanvas.transform as RectTransform;
        RectTransform overlayRect = overlay.GetComponent<RectTransform>();
        if (canvasRect == null || overlayRect == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 localPoint))
            return;

        overlayRect.anchoredPosition = localPoint + offset;
        overlayRect.localScale = Vector3.one;
        overlayRect.localRotation = Quaternion.identity;
    }

    private void UpdateRotationLockWorldVisual(bool visible)
    {
        GameObject currentPiece = playerSpawner != null ? playerSpawner.CurrentTetromino : null;
        if (!visible || currentPiece == null || dokkaebiPadlockSprite == null)
        {
            ClearRotationLockWorldVisual();
            return;
        }

        if (rotationLockWorldVisual == null || rotationLockVisualPiece != currentPiece)
            CreateRotationLockWorldVisual(currentPiece);
        if (rotationLockWorldVisual == null) return;

        Vector3 center = Vector3.zero;
        int cellCount = 0;
        foreach (Transform cell in currentPiece.transform)
        {
            center += cell.position;
            cellCount++;
        }

        if (cellCount == 0) return;

        center /= cellCount;
        rotationLockPadlockRenderer.transform.position = center + new Vector3(0f, 0f, -0.08f);
        rotationLockPadlockRenderer.transform.rotation = Quaternion.identity;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
        float flash = Mathf.Clamp01((rotationLockFlashUntil - Time.unscaledTime) / 0.18f);
        rotationLockPadlockRenderer.color = Color.Lerp(
            new Color(1f, 1f, 1f, 0.94f),
            new Color(1f, 0.22f, 0.08f, 1f),
            flash);
        float lockScale = 1f + pulse * 0.035f + flash * 0.18f;
        rotationLockPadlockRenderer.transform.localScale = rotationLockPadlockBaseScale * lockScale;
    }

    private void CreateRotationLockWorldVisual(GameObject piece)
    {
        ClearRotationLockWorldVisual();
        if (piece == null) return;

        SpriteRenderer reference = piece.GetComponentInChildren<SpriteRenderer>(true);
        int sortingLayerId = reference != null ? reference.sortingLayerID : 0;
        int sortingOrder = reference != null ? reference.sortingOrder : 0;
        int objectLayer = reference != null ? reference.gameObject.layer : piece.layer;

        rotationLockWorldVisual = new GameObject("Dokkaebi Rotation Lock Visual");
        rotationLockWorldVisual.transform.SetParent(transform, false);
        rotationLockWorldVisual.layer = objectLayer;
        rotationLockVisualPiece = piece;

        GameObject padlockObject = new GameObject("Dokkaebi Padlock");
        padlockObject.transform.SetParent(rotationLockWorldVisual.transform, false);
        padlockObject.layer = objectLayer;
        rotationLockPadlockRenderer = padlockObject.AddComponent<SpriteRenderer>();
        rotationLockPadlockRenderer.sprite = dokkaebiPadlockSprite;
        rotationLockPadlockRenderer.sortingLayerID = sortingLayerId;
        rotationLockPadlockRenderer.sortingOrder = sortingOrder + 10;
        rotationLockPadlockBaseScale = FitSpriteToWorldSize(dokkaebiPadlockSprite, 0.82f);
        rotationLockPadlockRenderer.transform.localScale = rotationLockPadlockBaseScale;
    }

    private static Vector3 FitSpriteToWorldSize(Sprite sprite, float targetSize)
    {
        if (sprite == null) return Vector3.one;
        float largestSide = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        float scale = largestSide > 0f ? targetSize / largestSide : 1f;
        return new Vector3(scale, scale, 1f);
    }

    private void ClearRotationLockWorldVisual()
    {
        if (rotationLockWorldVisual == null
            && rotationLockVisualPiece == null
            && rotationLockShakeCoroutine == null)
            return;

        StopRotationLockShake();
        if (rotationLockWorldVisual != null) Destroy(rotationLockWorldVisual);
        rotationLockWorldVisual = null;
        rotationLockVisualPiece = null;
        rotationLockPadlockRenderer = null;
    }

    private void UpdateReverseArrowWorldVisual(bool visible)
    {
        GameObject currentPiece = playerSpawner != null ? playerSpawner.CurrentTetromino : null;
        if (!visible || currentPiece == null || !TryGetSpriteBounds(currentPiece, out Bounds bounds))
        {
            ClearReverseArrowWorldVisual();
            return;
        }

        if (reverseArrowWorldRoot == null || reverseArrowVisualPiece != currentPiece)
            CreateReverseArrowWorldVisual(currentPiece);
        if (reverseArrowWorldRoot == null) return;

        reverseArrowWorldRoot.transform.position = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z - 0.1f);
        float movement = 0.08f * Mathf.Sin(Time.unscaledTime * 5f);
        Transform left = reverseArrowWorldRoot.transform.Find("Left Reversed Arrow");
        Transform right = reverseArrowWorldRoot.transform.Find("Right Reversed Arrow");
        if (left != null) left.localPosition = new Vector3(-bounds.extents.x - 0.52f - movement, 0f, 0f);
        if (right != null) right.localPosition = new Vector3(bounds.extents.x + 0.52f + movement, 0f, 0f);
    }

    private void CreateReverseArrowWorldVisual(GameObject piece)
    {
        ClearReverseArrowWorldVisual();
        if (piece == null) return;

        SpriteRenderer reference = piece.GetComponentInChildren<SpriteRenderer>(true);
        int sortingLayerId = reference != null ? reference.sortingLayerID : 0;
        int sortingOrder = reference != null ? reference.sortingOrder + 12 : 12;
        int objectLayer = reference != null ? reference.gameObject.layer : piece.layer;

        reverseArrowWorldRoot = new GameObject("Gumiho Reversed Direction Arrows");
        reverseArrowWorldRoot.transform.SetParent(transform, false);
        reverseArrowWorldRoot.layer = objectLayer;
        reverseArrowVisualPiece = piece;

        CreateWorldArrow("Left Reversed Arrow", reverseArrowWorldRoot.transform, true, sortingLayerId, sortingOrder, objectLayer, new Color(0.96f, 0.25f, 0.92f, 0.96f));
        CreateWorldArrow("Right Reversed Arrow", reverseArrowWorldRoot.transform, false, sortingLayerId, sortingOrder, objectLayer, new Color(0.5f, 0.24f, 1f, 0.96f));
    }

    private void CreateWorldArrow(string name, Transform parent, bool pointsRight, int sortingLayerId, int sortingOrder, int objectLayer, Color color)
    {
        GameObject arrow = new GameObject(name);
        arrow.transform.SetParent(parent, false);
        arrow.layer = objectLayer;

        CreateWorldBar("Arrow Shaft", arrow.transform, new Vector2(0.56f, 0.1f), Vector2.zero, 0f, sortingLayerId, sortingOrder, objectLayer, color);
        float headX = pointsRight ? 0.22f : -0.22f;
        float firstRotation = pointsRight ? 42f : -42f;
        float secondRotation = -firstRotation;
        CreateWorldBar("Arrow Head Upper", arrow.transform, new Vector2(0.3f, 0.1f), new Vector2(headX, 0.1f), firstRotation, sortingLayerId, sortingOrder, objectLayer, color);
        CreateWorldBar("Arrow Head Lower", arrow.transform, new Vector2(0.3f, 0.1f), new Vector2(headX, -0.1f), secondRotation, sortingLayerId, sortingOrder, objectLayer, color);
    }

    private void UpdateHardDropMagicWorldVisual(bool visible)
    {
        GameObject currentPiece = playerSpawner != null ? playerSpawner.CurrentTetromino : null;
        Player1_TetrisBlock block = currentPiece != null ? currentPiece.GetComponent<Player1_TetrisBlock>() : null;
        GameObject ghost = block != null ? block.GhostPiece : null;
        if (!visible || ghost == null || !ghost.activeInHierarchy || !TryGetSpriteBounds(ghost, out Bounds bounds))
        {
            ClearHardDropMagicWorldVisual();
            return;
        }

        if (hardDropMagicWorldRoot == null || hardDropMagicGhost != ghost)
            CreateHardDropMagicWorldVisual(ghost);
        if (hardDropMagicWorldRoot == null) return;

        hardDropMagicWorldRoot.transform.position = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z - 0.11f);
        hardDropMagicWorldRoot.transform.rotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 48f);
        float radius = Mathf.Max(0.75f, bounds.extents.magnitude + 0.18f);
        for (int i = 0; i < hardDropMagicWorldRoot.transform.childCount; i++)
        {
            Transform rune = hardDropMagicWorldRoot.transform.GetChild(i);
            float angle = i * Mathf.PI * 2f / hardDropMagicWorldRoot.transform.childCount;
            rune.localPosition = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
        }
    }

    private void CreateHardDropMagicWorldVisual(GameObject ghost)
    {
        ClearHardDropMagicWorldVisual();
        if (ghost == null) return;

        SpriteRenderer reference = ghost.GetComponentInChildren<SpriteRenderer>(true);
        int sortingLayerId = reference != null ? reference.sortingLayerID : 0;
        int sortingOrder = reference != null ? reference.sortingOrder + 10 : 10;
        int objectLayer = reference != null ? reference.gameObject.layer : ghost.layer;

        hardDropMagicWorldRoot = new GameObject("Gumiho Hard Drop Magic Circle");
        hardDropMagicWorldRoot.transform.SetParent(transform, false);
        hardDropMagicWorldRoot.layer = objectLayer;
        hardDropMagicGhost = ghost;

        for (int i = 0; i < 12; i++)
        {
            Color color = i % 2 == 0
                ? new Color(1f, 0.22f, 0.82f, 0.78f)
                : new Color(0.45f, 0.18f, 1f, 0.78f);
            GameObject rune = CreateWorldBar(
                $"Landing Rune {i + 1}",
                hardDropMagicWorldRoot.transform,
                i % 3 == 0 ? new Vector2(0.18f, 0.18f) : new Vector2(0.11f, 0.11f),
                Vector2.zero,
                45f,
                sortingLayerId,
                sortingOrder,
                objectLayer,
                color);
            rune.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
    }

    private GameObject CreateWorldBar(string name, Transform parent, Vector2 size, Vector2 localPosition, float rotation, int sortingLayerId, int sortingOrder, int objectLayer, Color color)
    {
        if (runtimeWhiteSprite == null)
            runtimeWhiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);

        GameObject bar = new GameObject(name);
        bar.transform.SetParent(parent, false);
        bar.layer = objectLayer;
        bar.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
        bar.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        bar.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer renderer = bar.AddComponent<SpriteRenderer>();
        renderer.sprite = runtimeWhiteSprite;
        renderer.color = color;
        renderer.sortingLayerID = sortingLayerId;
        renderer.sortingOrder = sortingOrder;
        return bar;
    }

    private static bool TryGetSpriteBounds(GameObject root, out Bounds bounds)
    {
        bounds = default;
        if (root == null) return false;

        bool initialized = false;
        foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!renderer.enabled) continue;
            if (!initialized)
            {
                bounds = renderer.bounds;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        return initialized;
    }

    private void ClearReverseArrowWorldVisual()
    {
        if (reverseArrowWorldRoot != null) Destroy(reverseArrowWorldRoot);
        reverseArrowWorldRoot = null;
        reverseArrowVisualPiece = null;
    }

    private void ClearHardDropMagicWorldVisual()
    {
        if (hardDropMagicWorldRoot != null) Destroy(hardDropMagicWorldRoot);
        hardDropMagicWorldRoot = null;
        hardDropMagicGhost = null;
    }

    private void ClearGumihoWorldVisuals()
    {
        ClearReverseArrowWorldVisual();
        ClearHardDropMagicWorldVisual();
    }

    private void RestoreTargetUiColors()
    {
        if (holdUiImage == null || nextUiImage == null) FindHoldUi();
        RefreshHoldUi();
        if (nextUiImage != null) nextUiImage.color = nextUiDefaultColor;
    }

    private void ApplyTargetEffect(MonsterEffect effect, Color effectColor, float pulse)
    {
        float strength = Mathf.Lerp(0.18f, 0.42f, pulse);

        if (effect == MonsterEffect.RotationLock && !IsRotationLocked)
            return;

        if (effect == MonsterEffect.RandomNext)
        {
            if (playerSpawner != null)
            {
                for (int i = 0; i < playerSpawner.NextTetrominoes.Count; i++)
                    HideTetromino(playerSpawner.NextTetrominoes[i]);
            }
            return;
        }

        if (effect == MonsterEffect.ReverseControls || effect == MonsterEffect.SwapHoldHardDrop)
            return;

        if (playerSpawner != null)
            TintTetromino(playerSpawner.CurrentTetromino, effectColor, strength);
    }

    private void HideTetromino(GameObject tetromino)
    {
        if (tetromino == null) return;

        foreach (SpriteRenderer renderer in tetromino.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!effectRendererColors.ContainsKey(renderer))
                effectRendererColors.Add(renderer, renderer.color);
            Color hidden = renderer.color;
            hidden.a = 0f;
            renderer.color = hidden;
        }
    }

    private void TintTetromino(GameObject tetromino, Color tint, float strength)
    {
        if (tetromino == null) return;

        foreach (SpriteRenderer renderer in tetromino.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!effectRendererColors.ContainsKey(renderer))
                effectRendererColors.Add(renderer, renderer.color);
            renderer.color = Color.Lerp(effectRendererColors[renderer], tint, strength);
        }
    }

    private void RestoreEffectRendererColors()
    {
        foreach (KeyValuePair<SpriteRenderer, Color> pair in effectRendererColors)
            if (pair.Key != null) pair.Key.color = pair.Value;
        effectRendererColors.Clear();
    }

    private static MonsterEffect ToMonsterEffect(PlayerDebuff debuff)
    {
        switch (debuff)
        {
            case PlayerDebuff.RotationLock: return MonsterEffect.RotationLock;
            case PlayerDebuff.SwapHoldHardDrop: return MonsterEffect.SwapHoldHardDrop;
            default: return MonsterEffect.ReverseControls;
        }
    }

    private static Color GetEffectColor(MonsterEffect effect)
    {
        switch (effect)
        {
            case MonsterEffect.RotationLock: return new Color(1f, 0.2f, 0.13f, 1f);
            case MonsterEffect.RandomNext: return new Color(0.05f, 0.9f, 1f, 1f);
            case MonsterEffect.SwapHoldHardDrop: return new Color(0.88f, 0.2f, 1f, 1f);
            default: return new Color(0.1f, 1f, 0.68f, 1f);
        }
    }

    private static void SetVerticalFill(Image image, float value)
    {
        value = Mathf.Clamp01(value);
        image.gameObject.SetActive(value > 0f);
        if (value <= 0f) return;

        if (image.type == Image.Type.Filled)
        {
            image.fillAmount = value;
            return;
        }

        RectTransform rect = image.rectTransform;
        rect.anchorMax = new Vector2(rect.anchorMax.x, value);
    }

    private static Image CreateAnchoredImage(string name, Transform parent, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject gameObject = CreateImage(name, parent, color);
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        Image image = gameObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static Image CreateCenteredImage(string name, Transform parent, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject gameObject = CreateImage(name, parent, color);
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        Image image = gameObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static GameObject CreateImage(string name, Transform parent, Color color)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        gameObject.transform.SetParent(parent, false);
        gameObject.GetComponent<Image>().color = color;
        return gameObject;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        Vector2 anchoredPosition,
        Vector2 size,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.Normal;

        Shadow shadow = textObject.GetComponent<Shadow>();
        shadow.effectColor = new Color(0.01f, 0f, 0.03f, 0.92f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private static Button CreateButton(string name, Transform parent, string label, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        buttonObject.GetComponent<Image>().color = color;

        TextMeshProUGUI text = CreateText("Label", buttonObject.transform, Vector2.zero, size, 24f, TextAlignmentOptions.Center, Color.white);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = Vector2.zero;
        text.text = label;
        return buttonObject.GetComponent<Button>();
    }
}
