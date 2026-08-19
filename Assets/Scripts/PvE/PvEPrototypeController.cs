using System.Collections;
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

    private static readonly MonsterDefinition[] Monsters =
    {
        new MonsterDefinition("창귀", "HOLD 봉인 / 다음 3블록 무작위", 120, 12f, 1, MonsterEffect.RandomNext, new Color(0.26f, 0.48f, 0.58f)),
        new MonsterDefinition("도깨비", "다음 3블록 회전 봉인", 190, 11f, 1, MonsterEffect.RotationLock, new Color(0.72f, 0.32f, 0.18f)),
        new MonsterDefinition("구미호", "HOLD·하드드롭 또는 좌우 조작 교환", 260, 10f, 1, MonsterEffect.GumihoCycle, new Color(0.72f, 0.35f, 0.72f)),
        new MonsterDefinition("장산범", "제거 불가 쓰레기 줄 / 중간보스 패턴 모방", 560, 8f, 1, MonsterEffect.BossCycle, new Color(0.78f, 0.74f, 0.66f), true),
    };

    private const float BaseGarbageInterval = 12f;
    private const float DokkaebiGarbageIntervalMultiplier = 0.8f;
    private const float BossGarbageInterval = 8f;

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
    private Color holdUiDefaultColor = Color.white;

    private PvPLineController lineController;
    private Player1_TetrominoSpawner playerSpawner;
    private StartGameMatch startGameMatch;
    private GameCharacter gameCharacter;

    private Canvas overlayCanvas;
    private Image monsterPortrait;
    private Sprite changguiSprite;
    private Sprite dokkaebiVersusSprite;
    private Sprite gumihoVersusSprite;
    private GameObject activeMonsterRig;
    private Animator activeMonsterAnimator;
    private Coroutine monsterAnimationCoroutine;
    private Image monsterHpFrame;
    private Image monsterHpFill;
    private GameObject bossHpOrnaments;
    private GameObject debuffFxRoot;
    private GameObject rotationLockIcon;
    private GameObject randomNextIcon;
    private GameObject swapInputIcon;
    private GameObject reverseInputIcon;
    private Image[] debuffEdges;
    private Image[] debuffPips;
    private GameObject resultPanel;
    private TextMeshProUGUI resultText;

    public bool IsBattleActive => !battleEnded && !stageTransitioning && Time.time >= combatUnlockTime;
    public bool IsBossStage => Monsters[stageIndex].IsBoss;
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
        startGameMatch = FindAnyObjectByType<StartGameMatch>();
        gameCharacter = FindAnyObjectByType<GameCharacter>();
        unremoveableGarbagePrefab = Resources.Load<GameObject>("Unremoveable Block");
        ConfigurePvEBattleLayout();
        FindHoldUi();
        BuildPrototypeUi();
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
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= HandleLineClear;
        Player1_TetrisBlock.OnAddToGridFunctionCalled -= HandlePieceLocked;
        Player1_TetrisBlock.OnGameOver -= HandleGameOver;
        ClearAnimatedMonster();
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        // StartGameMatch가 카운트다운 중 2P 보드를 다시 켜므로 PvE에서는 계속 숨긴다.
        if (startGameMatch != null && startGameMatch.GamePlayer2 != null && startGameMatch.GamePlayer2.activeSelf)
            startGameMatch.GamePlayer2.SetActive(false);

        if (stageTransitioning && playerSpawner != null)
            playerSpawner.SetPvERoundPaused(true);
    }

    private void Update()
    {
        UpdateCombatVisuals();
        if (!IsBattleActive || startGameMatch == null || !startGameMatch.gameStarted) return;
        if (sealPlacementsRemaining > 0) return;

        secondsUntilAttack -= Time.deltaTime;
        secondsUntilGarbage -= Time.deltaTime;

        if (secondsUntilGarbage <= 0f)
        {
            if (Monsters[stageIndex].IsBoss) pendingUnremoveableGarbageRows++;
            else QueueGarbageRows(1);
            secondsUntilGarbage = CurrentGarbageInterval;
        }

        if (secondsUntilAttack <= 0f && !attackPending)
        {
            attackPending = true;
            int expectedStage = stageIndex;
            int expectedSequence = attackSequence;
            StartCoroutine(MonsterAttackAfterWarning(expectedStage, expectedSequence));
        }

        RefreshUi();
    }

    private void ConfigurePvEBattleLayout()
    {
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
            if (!image.name.StartsWith("HoldTextImage")) continue;
            holdUiImage = image;
            holdUiDefaultColor = image.color;
            break;
        }
    }

    private void RefreshHoldUi()
    {
        if (holdUiImage == null) FindHoldUi();
        if (holdUiImage == null) return;

        holdUiImage.color = stageIndex == 0
            ? new Color(0.18f, 0.2f, 0.24f, 0.38f)
            : holdUiDefaultColor;
    }

    private void StartStage(int index)
    {
        stageIndex = index;
        MonsterDefinition monster = Monsters[stageIndex];
        currentHp = monster.MaxHp;
        currentBreak = MaxBreakGauge;
        secondsUntilAttack = CurrentAttackInterval;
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

        Sprite portraitSprite = stageIndex == 0 ? LoadChangguiSprite() : null;
        monsterPortrait.sprite = portraitSprite;
        monsterPortrait.color = portraitSprite != null ? Color.white : Color.clear;
        if (portraitSprite == null) TrySpawnAnimatedMonster(stageIndex);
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

        if (index == 1)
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

        FitAnimatedMonsterToRightSide(renderers);

        activeMonsterAnimator = activeMonsterRig.GetComponentInChildren<Animator>(true);
        if (activeMonsterAnimator == null)
            activeMonsterAnimator = activeMonsterRig.AddComponent<Animator>();
        if (controller != null)
            activeMonsterAnimator.runtimeAnimatorController = controller;
        activeMonsterAnimator.Play(idleState, 0, 0f);
        return true;
    }

    private void FitAnimatedMonsterToRightSide(SpriteRenderer[] renderers)
    {
        if (activeMonsterRig == null || renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        // 리그마다 원본 바운드와 피벗이 달라도 HUD를 침범하지 않도록
        // 같은 키와 같은 발 위치를 기준으로 배치한다.
        const float targetWorldHeight = 15f;
        float scale = bounds.size.y > 0.01f ? targetWorldHeight / bounds.size.y : 1f;
        activeMonsterRig.transform.localScale *= scale;

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        Camera camera = Camera.main;
        float targetX = camera != null
            ? camera.transform.position.x + camera.orthographicSize * camera.aspect * 0.4f
            : 36.1f;
        float targetBottomY = camera != null
            ? camera.transform.position.y - camera.orthographicSize * 0.2f
            : 10.8f;
        Vector3 targetAnchor = new Vector3(targetX, targetBottomY, 0f);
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
        if (activeMonsterRig != null) Destroy(activeMonsterRig);
        activeMonsterRig = null;
        activeMonsterAnimator = null;
    }

    private float CurrentAttackInterval
    {
        get
        {
            MonsterDefinition monster = Monsters[stageIndex];
            if (monster.IsBoss && currentHp <= monster.MaxHp / 2)
                return Mathf.Max(5f, monster.AttackInterval - 1.5f);
            return monster.AttackInterval;
        }
    }

    private float CurrentGarbageInterval
    {
        get
        {
            if (Monsters[stageIndex].IsBoss) return BossGarbageInterval;
            return stageIndex == 1
                ? BaseGarbageInterval * DokkaebiGarbageIntervalMultiplier
                : BaseGarbageInterval;
        }
    }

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

        gameCharacter?.AddSkillGauge(1, rows);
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
        PlayAnimatedMonsterSkill();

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
                int rotationPlacements = monster.IsBoss ? 5 : 3;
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

    private void PlayAnimatedMonsterSkill()
    {
        if (activeMonsterAnimator == null) return;

        string skillState;
        string idleState;
        if (stageIndex == 1)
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
        monsterAnimationCoroutine = StartCoroutine(ReturnMonsterToIdle(activeMonsterAnimator, idleState));
    }

    private IEnumerator ReturnMonsterToIdle(Animator expectedAnimator, string idleState)
    {
        yield return new WaitForSeconds(2f);
        if (expectedAnimator != null && expectedAnimator == activeMonsterAnimator)
            expectedAnimator.Play(idleState, 0, 0f);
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
        if (IsRotationLocked) ShowMessage("회전이 봉인되었습니다.");
    }

    public void NotifyHoldBlocked()
    {
        if (IsHoldLocked) ShowMessage("창귀의 패시브로 HOLD를 사용할 수 없습니다.");
    }

    public bool ConsumeRandomizedSpawn()
    {
        if (!IsBattleActive || randomizedSpawnsRemaining <= 0) return false;
        randomizedSpawnsRemaining--;
        RefreshUi();
        return true;
    }

    private void QueueGarbageRows(int rows)
    {
        pendingGarbageRows += Mathf.Max(0, rows);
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
        ApplyDamage(CalculateLineDamage(reflectedPower), 0, $"유령 거울 반격(위력 {reflectedPower})");
        return true;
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

            int emptyX = Random.Range(left, right + 1);
            for (int x = left; x <= right; x++)
            {
                if (x == emptyX) continue;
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
        while (!startGameMatch.gameStarted) yield return null;
        overlayCanvas.enabled = true;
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
        if (activeMonsterRig != null) activeMonsterRig.SetActive(true);
        if (overlayCanvas != null) overlayCanvas.enabled = true;
    }

    private Sprite LoadVersusMonsterSprite(int index)
    {
        switch (index)
        {
            case 0:
                return LoadChangguiSprite();
            case 1:
                if (dokkaebiVersusSprite == null)
                    dokkaebiVersusSprite = Resources.Load<Sprite>("PvE/Monsters/DokkaebiVS");
                return dokkaebiVersusSprite;
            case 2:
                if (gumihoVersusSprite == null)
                    gumihoVersusSprite = Resources.Load<Sprite>("PvE/Monsters/GumihoVS");
                return gumihoVersusSprite;
            default:
                return null;
        }
    }

    private void ResetPlayerBoardForNextRound()
    {
        FindAnyObjectByType<Mummy>()?.ClearSkillBlocks();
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

        resultPanel.SetActive(true);
        resultText.text = victory
            ? "PVE CLEAR!\n장산범을 처치했습니다"
            : "GAME OVER\n다시 도전해보세요";
        ShowMessage(victory ? "프로토타입 승리!" : "패배했습니다.");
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
        if (monsterHpFill != null)
            SetVerticalFill(monsterHpFill, Monsters[stageIndex].MaxHp > 0
                ? (float)currentHp / Monsters[stageIndex].MaxHp
                : 0f);

        bool boss = Monsters[stageIndex].IsBoss;
        if (monsterHpFrame != null)
            monsterHpFrame.color = boss
                ? new Color(0.78f, 0.52f, 0.12f, 1f)
                : new Color(0.3f, 0.08f, 0.42f, 1f);
        if (monsterHpFill != null)
            monsterHpFill.color = boss
                ? new Color(0.78f, 0.035f, 0.08f, 1f)
                : new Color(0.88f, 0.06f, 0.18f, 1f);
        if (bossHpOrnaments != null) bossHpOrnaments.SetActive(boss);

        UpdateCombatVisuals();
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
        portraitRect.anchoredPosition = new Vector2(390f, -140f);
        portraitRect.sizeDelta = new Vector2(680f, 680f);
        monsterPortrait = portrait.GetComponent<Image>();
        monsterPortrait.preserveAspect = true;

        const float hudCenterX = 430f;
        CreateTextlessMonsterHpBar(monsterHud.transform, new Vector2(790f, -210f));
        BuildCombatEffectUi(overlayCanvas.transform);

        Button lobbyButton = CreateButton("Lobby Button", monsterHud.transform, "LOBBY", new Vector2(hudCenterX, -954f), new Vector2(250f, 42f), new Color(0.12f, 0.1f, 0.18f, 0.86f));
        lobbyButton.onClick.AddListener(ReturnToLobby);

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
        Image shadow = CreateAnchoredImage(
            "Monster HP Shadow",
            parent,
            anchoredPosition + new Vector2(7f, -7f),
            new Vector2(34f, 610f),
            new Color(0.01f, 0f, 0.025f, 0.82f));
        shadow.raycastTarget = false;

        monsterHpFrame = CreateAnchoredImage(
            "Monster HP Frame",
            parent,
            anchoredPosition,
            new Vector2(30f, 600f),
            new Color(0.3f, 0.08f, 0.42f, 1f));
        monsterHpFrame.raycastTarget = false;

        Image interior = CreateCenteredImage(
            "Monster HP Interior",
            monsterHpFrame.transform,
            Vector2.zero,
            new Vector2(16f, 584f),
            new Color(0.035f, 0.008f, 0.055f, 0.98f));

        monsterHpFill = CreateCenteredImage(
            "Monster HP Fill",
            interior.transform,
            Vector2.zero,
            new Vector2(10f, 576f),
            new Color(0.88f, 0.06f, 0.18f, 1f));
        RectTransform fillRect = monsterHpFill.rectTransform;
        fillRect.anchorMin = new Vector2(0.5f, 0f);
        fillRect.anchorMax = new Vector2(0.5f, 1f);
        fillRect.pivot = new Vector2(0.5f, 0f);
        fillRect.anchoredPosition = new Vector2(0f, 4f);
        fillRect.sizeDelta = new Vector2(10f, -8f);

        Image shine = CreateCenteredImage(
            "Monster HP Shine",
            monsterHpFill.transform,
            new Vector2(-2f, 0f),
            new Vector2(3f, 0f),
            new Color(1f, 0.62f, 0.68f, 0.34f));
        RectTransform shineRect = shine.rectTransform;
        shineRect.anchorMin = new Vector2(0.5f, 0f);
        shineRect.anchorMax = new Vector2(0.5f, 1f);

        bossHpOrnaments = new GameObject("Boss HP Ornaments", typeof(RectTransform));
        bossHpOrnaments.transform.SetParent(parent, false);
        RectTransform ornamentRoot = bossHpOrnaments.GetComponent<RectTransform>();
        ornamentRoot.anchorMin = new Vector2(0.5f, 1f);
        ornamentRoot.anchorMax = new Vector2(0.5f, 1f);
        ornamentRoot.pivot = new Vector2(0.5f, 1f);
        ornamentRoot.anchoredPosition = anchoredPosition;
        ornamentRoot.sizeDelta = new Vector2(70f, 680f);

        Color gold = new Color(0.96f, 0.67f, 0.16f, 1f);
        Image topDiamond = CreateCenteredImage("Top Boss Fang", bossHpOrnaments.transform, new Vector2(0f, 320f), new Vector2(34f, 34f), gold);
        topDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image bottomDiamond = CreateCenteredImage("Bottom Boss Fang", bossHpOrnaments.transform, new Vector2(0f, -280f), new Vector2(34f, 34f), gold);
        bottomDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image topWing = CreateCenteredImage("Top Boss Wing", bossHpOrnaments.transform, new Vector2(0f, 347f), new Vector2(8f, 62f), gold);
        topWing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -28f);
        Image bottomWing = CreateCenteredImage("Bottom Boss Wing", bossHpOrnaments.transform, new Vector2(0f, -307f), new Vector2(8f, 62f), gold);
        bottomWing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 28f);
        bossHpOrnaments.SetActive(false);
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

        rotationLockIcon = CreateEffectIconRoot("Rotation Lock Icon", debuffFxRoot.transform);
        BuildRotationLockIcon(rotationLockIcon.transform);
        randomNextIcon = CreateEffectIconRoot("Random Next Icon", debuffFxRoot.transform);
        BuildRandomNextIcon(randomNextIcon.transform);
        swapInputIcon = CreateEffectIconRoot("Swap Input Icon", debuffFxRoot.transform);
        BuildSwapInputIcon(swapInputIcon.transform);
        reverseInputIcon = CreateEffectIconRoot("Reverse Input Icon", debuffFxRoot.transform);
        BuildReverseInputIcon(reverseInputIcon.transform);

        debuffPips = new Image[5];
        for (int i = 0; i < debuffPips.Length; i++)
        {
            debuffPips[i] = CreateAnchoredImage(
                $"Skill Duration Pip {i + 1}",
                debuffFxRoot.transform,
                new Vector2(-310f + i * 20f, -205f),
                new Vector2(12f, 12f),
                Color.clear);
            debuffPips[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        debuffFxRoot.SetActive(false);
    }

    private static GameObject CreateEffectIconRoot(string name, Transform parent)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-270f, -145f);
        rect.sizeDelta = new Vector2(96f, 96f);
        return root;
    }

    private static void BuildRotationLockIcon(Transform parent)
    {
        Color red = new Color(1f, 0.2f, 0.13f, 0.92f);
        Image plate = CreateCenteredImage("Seal Plate", parent, Vector2.zero, new Vector2(72f, 72f), new Color(0.24f, 0.015f, 0.03f, 0.68f));
        plate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        CreateCenteredImage("Seal Top", parent, new Vector2(0f, 29f), new Vector2(54f, 7f), red);
        CreateCenteredImage("Seal Bottom", parent, new Vector2(0f, -29f), new Vector2(54f, 7f), red);
        CreateCenteredImage("Seal Left", parent, new Vector2(-29f, 0f), new Vector2(7f, 54f), red);
        CreateCenteredImage("Seal Right", parent, new Vector2(29f, 0f), new Vector2(7f, 54f), red);
        Image slash = CreateCenteredImage("Rotation Slash", parent, Vector2.zero, new Vector2(88f, 10f), red);
        slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
    }

    private static void BuildRandomNextIcon(Transform parent)
    {
        Image plate = CreateCenteredImage("Glitch Plate", parent, Vector2.zero, new Vector2(72f, 72f), new Color(0.025f, 0.12f, 0.2f, 0.68f));
        plate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Color cyan = new Color(0.05f, 0.9f, 1f, 0.95f);
        Color pink = new Color(1f, 0.12f, 0.72f, 0.95f);
        CreateCenteredImage("Glitch A", parent, new Vector2(-23f, 18f), new Vector2(25f, 25f), cyan);
        CreateCenteredImage("Glitch B", parent, new Vector2(4f, 18f), new Vector2(25f, 25f), pink);
        CreateCenteredImage("Glitch C", parent, new Vector2(23f, -10f), new Vector2(25f, 25f), cyan);
        CreateCenteredImage("Glitch D", parent, new Vector2(-6f, -20f), new Vector2(25f, 25f), pink);
    }

    private static void BuildSwapInputIcon(Transform parent)
    {
        Color violet = new Color(0.88f, 0.2f, 1f, 0.95f);
        Image plate = CreateCenteredImage("Swap Plate", parent, Vector2.zero, new Vector2(72f, 72f), new Color(0.16f, 0.02f, 0.22f, 0.72f));
        plate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        CreateCenteredImage("Swap Upper", parent, new Vector2(0f, 16f), new Vector2(62f, 8f), violet);
        CreateCenteredImage("Swap Lower", parent, new Vector2(0f, -16f), new Vector2(62f, 8f), violet);
        Image upperHead = CreateCenteredImage("Swap Upper Head", parent, new Vector2(28f, 8f), new Vector2(25f, 8f), violet);
        upperHead.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image lowerHead = CreateCenteredImage("Swap Lower Head", parent, new Vector2(-28f, -8f), new Vector2(25f, 8f), violet);
        lowerHead.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
    }

    private static void BuildReverseInputIcon(Transform parent)
    {
        Color teal = new Color(0.1f, 1f, 0.68f, 0.95f);
        Image plate = CreateCenteredImage("Reverse Plate", parent, Vector2.zero, new Vector2(72f, 72f), new Color(0.015f, 0.17f, 0.13f, 0.72f));
        plate.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image leftTop = CreateCenteredImage("Reverse Left Top", parent, new Vector2(-20f, 10f), new Vector2(38f, 9f), teal);
        leftTop.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image leftBottom = CreateCenteredImage("Reverse Left Bottom", parent, new Vector2(-20f, -10f), new Vector2(38f, 9f), teal);
        leftBottom.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image rightTop = CreateCenteredImage("Reverse Right Top", parent, new Vector2(20f, 10f), new Vector2(38f, 9f), teal);
        rightTop.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image rightBottom = CreateCenteredImage("Reverse Right Bottom", parent, new Vector2(20f, -10f), new Vector2(38f, 9f), teal);
        rightBottom.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
    }

    private void UpdateCombatVisuals()
    {
        if (debuffFxRoot == null) return;

        MonsterEffect visualEffect = MonsterEffect.BossCycle;
        int remaining = 0;
        int maximum = 0;
        bool hasEffect = false;

        if (randomizedSpawnsRemaining > 0)
        {
            visualEffect = MonsterEffect.RandomNext;
            remaining = randomizedSpawnsRemaining;
            maximum = Monsters[stageIndex].IsBoss ? 5 : 3;
            hasEffect = true;
        }
        else if (activeDebuff != PlayerDebuff.None || pendingDebuff != PlayerDebuff.None)
        {
            PlayerDebuff shownDebuff = activeDebuff != PlayerDebuff.None ? activeDebuff : pendingDebuff;
            visualEffect = ToMonsterEffect(shownDebuff);
            remaining = activeDebuff != PlayerDebuff.None
                ? activeDebuffPlacementsRemaining
                : pendingDebuffPlacements;
            maximum = activeDebuff != PlayerDebuff.None
                ? Mathf.Max(1, activeDebuffMaxPlacements)
                : Mathf.Max(1, pendingDebuffPlacements);
            hasEffect = remaining > 0;
        }

        bool visible = hasEffect || attackWarningVisual;
        debuffFxRoot.SetActive(visible);
        if (!visible) return;

        rotationLockIcon.SetActive(hasEffect && visualEffect == MonsterEffect.RotationLock);
        randomNextIcon.SetActive(hasEffect && visualEffect == MonsterEffect.RandomNext);
        swapInputIcon.SetActive(hasEffect && visualEffect == MonsterEffect.SwapHoldHardDrop);
        reverseInputIcon.SetActive(hasEffect && visualEffect == MonsterEffect.ReverseControls);

        Color effectColor = attackWarningVisual
            ? new Color(1f, 0.34f, 0.08f, 1f)
            : GetEffectColor(visualEffect);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (attackWarningVisual ? 12f : 6f));
        float edgeAlpha = attackWarningVisual ? Mathf.Lerp(0.18f, 0.8f, pulse) : Mathf.Lerp(0.08f, 0.42f, pulse);
        foreach (Image edge in debuffEdges)
            edge.color = new Color(effectColor.r, effectColor.g, effectColor.b, edgeAlpha);

        for (int i = 0; i < debuffPips.Length; i++)
        {
            bool inRange = hasEffect && i < maximum;
            debuffPips[i].gameObject.SetActive(inRange);
            if (!inRange) continue;
            float alpha = i < remaining ? 0.98f : 0.16f;
            debuffPips[i].color = new Color(effectColor.r, effectColor.g, effectColor.b, alpha);
        }

        GameObject activeIcon = visualEffect == MonsterEffect.RotationLock ? rotationLockIcon
            : visualEffect == MonsterEffect.RandomNext ? randomNextIcon
            : visualEffect == MonsterEffect.SwapHoldHardDrop ? swapInputIcon
            : reverseInputIcon;
        if (hasEffect && activeIcon != null)
        {
            float scale = Mathf.Lerp(0.96f, 1.06f, pulse);
            activeIcon.transform.localScale = new Vector3(scale, scale, 1f);
        }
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
