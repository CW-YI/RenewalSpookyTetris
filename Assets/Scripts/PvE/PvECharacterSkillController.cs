using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PvE 전용 캐릭터 스킬 실행기입니다.
/// PvP 캐릭터 컴포넌트는 PvE에서 비활성화하고, 같은 캐릭터의 PvE 규칙만 여기서 처리합니다.
/// </summary>
public sealed class PvECharacterSkillController : MonoBehaviour
{
    private const int WitchRequiredGarbageLines = 10;

    private PvEPrototypeController battle;
    private StartGameMatch startGameMatch;
    private GameCharacter gameCharacter;
    private Player1_TetrominoSpawner playerSpawner;
    private Animator skillAnimator;
    private GameObject mummyBoundaryPrefab;
    private GameObject witchDefenseUi;
    private TextMeshProUGUI witchDefenseText;

    private string selectedCharacter;
    private float witchDefenseGauge;
    private int witchGarbageLinesCleared;
    private bool witchPurificationTriggered;
    private bool initialized;

    private void Awake()
    {
        battle = PvEPrototypeController.Instance;
        startGameMatch = FindAnyObjectByType<StartGameMatch>();
        gameCharacter = FindAnyObjectByType<GameCharacter>();
        playerSpawner = FindAnyObjectByType<Player1_TetrominoSpawner>(FindObjectsInactive.Include);
        selectedCharacter = OnlineManager.LocalSelectedCharacterName;

        CapturePresentationAndDisablePvPSkills();
        InitializeSelectedSkill();
    }

    private void OnEnable()
    {
        Player1_TetrisBlock.OnSpecialColorLineCleared += HandleSpecialColorLineCleared;
        Player1_TetrisBlock.OnGarbageLinesCleared += HandleGarbageLinesCleared;
    }

    private void OnDisable()
    {
        Player1_TetrisBlock.OnSpecialColorLineCleared -= HandleSpecialColorLineCleared;
        Player1_TetrisBlock.OnGarbageLinesCleared -= HandleGarbageLinesCleared;
    }

    private void Update()
    {
        if (!PvEMode.IsActive) return;
        if (selectedCharacter == "Mummy") ApplyMummyBoardBounds();
        if (!initialized) InitializeSelectedSkill();
        if (battle == null || startGameMatch == null || !startGameMatch.gameStarted || !battle.IsBattleActive) return;

        if (Input.GetKeyDown(KeyCode.A)) TryUseActiveSkill();
    }

    public void AddLineClearGauge(int rows)
    {
        if (gameCharacter == null || rows <= 0) return;
        gameCharacter.player1_currentSkillGauge = Mathf.Min(
            gameCharacter.player1_maxSkillGauge,
            gameCharacter.player1_currentSkillGauge + rows);
        RefreshGaugeImage();
    }

    public void PrepareBoardForStage()
    {
        if (selectedCharacter != "Mummy") return;
        ApplyMummyBoardBounds();
        CreateMummyBoundary();
    }

    private void InitializeSelectedSkill()
    {
        if (initialized || gameCharacter == null || string.IsNullOrEmpty(selectedCharacter)) return;

        switch (selectedCharacter)
        {
            case "Witch":
                gameCharacter.ConfigureSkill(1, 2f, 2);
                witchDefenseGauge = 0f;
                if (witchDefenseUi != null) witchDefenseUi.SetActive(true);
                RefreshWitchDefenseUi();
                battle?.AddStartingGarbageRows(WitchRequiredGarbageLines);
                break;

            case "Mummy":
                gameCharacter.ConfigureSkill(1, 4f, 4);
                ApplyMummyBoardBounds();
                CreateMummyBoundary();
                break;

            case "Puppeteer":
            case "Ghost":
                gameCharacter.ConfigureSkill(1, 6f, 6);
                break;

            default:
                gameCharacter.ConfigureSkill(1, 6f, 6);
                break;
        }

        initialized = true;
    }

    private void CapturePresentationAndDisablePvPSkills()
    {
        foreach (Ghost component in FindObjectsByType<Ghost>(FindObjectsInactive.Include))
        {
            if (selectedCharacter == "Ghost") skillAnimator = component.animator_p1;
            component.enabled = false;
            Destroy(component);
        }

        foreach (Mummy component in FindObjectsByType<Mummy>(FindObjectsInactive.Include))
        {
            if (selectedCharacter == "Mummy")
            {
                skillAnimator = component.animator_p1;
                mummyBoundaryPrefab = component.unremoveable_Block;
            }
            component.enabled = false;
            Destroy(component);
        }

        foreach (Puppeteer component in FindObjectsByType<Puppeteer>(FindObjectsInactive.Include))
        {
            if (selectedCharacter == "Puppeteer") skillAnimator = component.animator_p1;
            component.enabled = false;
            Destroy(component);
        }

        foreach (Witch component in FindObjectsByType<Witch>(FindObjectsInactive.Include))
        {
            if (selectedCharacter == "Witch")
            {
                skillAnimator = component.animator_p1;
                witchDefenseUi = component.p1_defense_UI;
                witchDefenseText = component.p1_defense_text;
            }
            component.enabled = false;
            Destroy(component);
        }
    }

    private void TryUseActiveSkill()
    {
        if (gameCharacter == null
            || gameCharacter.player1_currentSkillGauge < gameCharacter.player1_maxSkillGauge)
            return;

        bool used;
        bool consumeAfterUse = true;
        switch (selectedCharacter)
        {
            case "Ghost":
                used = battle != null && battle.TryGhostReflect();
                break;
            case "Mummy":
                used = battle != null && battle.TryBeginMummySeal();
                break;
            case "Witch":
                used = TryUseWitchDefense();
                break;
            case "Puppeteer":
                used = TryUsePuppeteerActive();
                consumeAfterUse = false;
                break;
            default:
                used = false;
                break;
        }

        if (!used) return;
        if (skillAnimator != null) skillAnimator.SetTrigger("Attack");
        if (consumeAfterUse) gameCharacter.ConsumeSkillGauge(1);
        Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
        battle?.NotifySkillGaugeChanged();
    }

    private bool TryUseWitchDefense()
    {
        int cancellable = Mathf.FloorToInt(witchDefenseGauge);
        int blocked = battle != null ? battle.CancelPendingGarbageRows(cancellable) : 0;
        if (blocked <= 0) return false;

        witchDefenseGauge = Mathf.Max(0f, witchDefenseGauge - blocked);
        RefreshWitchDefenseUi();
        return true;
    }

    private bool TryUsePuppeteerActive()
    {
        Player1_TetrisBlock tetrisBlock = FindAnyObjectByType<Player1_TetrisBlock>();
        if (tetrisBlock == null || tetrisBlock.transform.childCount < 4) return false;
        if (!HasFourEmptyCells(
                Player1_TetrisBlock.grid_1,
                Player1_TetrisBlock.leftMostXAxis,
                Player1_TetrisBlock.width,
                Player1_TetrisBlock.bottomHeight,
                Player1_TetrisBlock.height))
            return false;

        Transform[] pieces = new Transform[4];
        for (int i = 0; i < pieces.Length; i++) pieces[i] = tetrisBlock.transform.GetChild(i);
        tetrisBlock.transform.DetachChildren();

        int placed = 0;
        for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.height && placed < pieces.Length; y++)
        {
            for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width && placed < pieces.Length; x++)
            {
                if (Player1_TetrisBlock.grid_1[x, y] != null) continue;
                pieces[placed].position = new Vector3(x, y, 0f);
                Player1_TetrisBlock.grid_1[x, y] = pieces[placed];
                placed++;
            }
        }

        if (placed < pieces.Length) return false;

        playerSpawner?.NotifyLocked(
            new[]
            {
                Mathf.RoundToInt(pieces[0].position.x), Mathf.RoundToInt(pieces[1].position.x),
                Mathf.RoundToInt(pieces[2].position.x), Mathf.RoundToInt(pieces[3].position.x)
            },
            new[]
            {
                Mathf.RoundToInt(pieces[0].position.y), Mathf.RoundToInt(pieces[1].position.y),
                Mathf.RoundToInt(pieces[2].position.y), Mathf.RoundToInt(pieces[3].position.y)
            });
        // 실제 줄 삭제 전에 게이지를 소비해야 스킬로 지운 줄의 게이지가 정상적으로 다시 쌓인다.
        gameCharacter.ConsumeSkillGauge(1);
        battle?.NotifySkillGaugeChanged();
        tetrisBlock.DeleteBlock();
        Destroy(tetrisBlock.gameObject);
        return true;
    }

    private void HandleSpecialColorLineCleared()
    {
        if (!PvEMode.IsActive || selectedCharacter != "Puppeteer") return;
        battle?.QueueCharacterBonusDamage(20, 1);
    }

    private void HandleGarbageLinesCleared(int rows)
    {
        if (!PvEMode.IsActive || selectedCharacter != "Witch" || rows <= 0) return;

        witchGarbageLinesCleared = Mathf.Min(WitchRequiredGarbageLines, witchGarbageLinesCleared + rows);
        witchDefenseGauge = Mathf.Min(5f, witchDefenseGauge + rows * 0.5f);
        RefreshWitchDefenseUi();

        if (!witchPurificationTriggered && witchGarbageLinesCleared >= WitchRequiredGarbageLines)
            witchPurificationTriggered = battle != null && battle.TriggerWitchGrandPurification();
    }

    private void RefreshGaugeImage()
    {
        if (gameCharacter == null || gameCharacter.player1_maxSkillGauge <= 0f) return;
        float amount = Mathf.Clamp01(gameCharacter.player1_currentSkillGauge / gameCharacter.player1_maxSkillGauge);
        Image gauge = gameCharacter.player1_skill_2
            ? gameCharacter.player1_skillGauge_2
            : gameCharacter.player1_skill_4
                ? gameCharacter.player1_skillGauge_4
                : gameCharacter.player1_skillGauge_6;
        if (gauge != null) gauge.fillAmount = amount;
    }

    private void RefreshWitchDefenseUi()
    {
        if (witchDefenseText != null) witchDefenseText.text = witchDefenseGauge.ToString("0.#");
    }

    private void ApplyMummyBoardBounds()
    {
        Player1_TetrisBlock.leftMostXAxis = 10;
        Player1_TetrisBlock.width = 17;
        Player1_TetrisBlock.bottomHeight = 7;
        if (Player1_TetrisBlock.highestHeight < Player1_TetrisBlock.bottomHeight)
            Player1_TetrisBlock.highestHeight = Player1_TetrisBlock.bottomHeight;
    }

    private void CreateMummyBoundary()
    {
        if (mummyBoundaryPrefab == null) return;
        Player1_TetrisBlock.EnsureGridInitialized();
        Transform[,] grid = Player1_TetrisBlock.grid_1;
        if (grid == null) return;

        for (int y = 7; y < Player1_TetrisBlock.height; y++)
        {
            SpawnMummyBoundaryCell(grid, 9, y);
            SpawnMummyBoundaryCell(grid, 18, y);
        }

        for (int y = 3; y < 7; y++)
            for (int x = 9; x <= 18; x++)
                SpawnMummyBoundaryCell(grid, x, y);
    }

    private void SpawnMummyBoundaryCell(Transform[,] grid, int x, int y)
    {
        if (grid[x, y] != null) return;
        GameObject block = Instantiate(mummyBoundaryPrefab, new Vector3(x, y, 0f), Quaternion.identity);
        grid[x, y] = block.transform;
    }

    private static bool HasFourEmptyCells(Transform[,] grid, int left, int right, int bottom, int top)
    {
        if (grid == null) return false;
        int empty = 0;
        for (int y = bottom; y < top; y++)
            for (int x = left; x <= right; x++)
                if (grid[x, y] == null && ++empty >= 4) return true;
        return false;
    }
}
