using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Witch : MonoBehaviour
{
    private const int PvEGrandPurificationRequiredGarbageLines = 10;

    private float player1_defense_gauge = 0;
    private float player2_defense_gauge = 0;
    private float max_defense_gauge = 5f;
    private int pveGarbageLinesCleared;

    public PvPLineController pvpLineController;
    public StartGameMatch startGameMatch;
    public GameCharacter gameCharacter;

    public GameObject garbageBlockPrefab;
    public Animator animator_p1;
    public Animator animator_p2;

    public GameObject p1_defense_UI;
    public TextMeshProUGUI p1_defense_text;

    public GameObject p2_defense_UI;
    public TextMeshProUGUI p2_defense_text;

    bool hasInit = false;
    bool player1PassiveArmed;
    bool player2PassiveArmed;
    bool passiveWinTriggered;
    // Start is called before the first frame update

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;

    private void Awake()
    {
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += P1_CheckGarbageLine;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent += P2_CheckGarbageLine;
        Player1_TetrisBlock.OnGarbageLinesCleared += HandlePvEGarbageLinesCleared;
    }
    void Start()
    {

    }

    private void OnEnable()
    {
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnSessionAvailable += SubscribeSession;
        SubscribeSession();
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnSessionAvailable -= SubscribeSession;
        UnsubscribeSession();
    }

    private void SubscribeSession()
    {
        SessionSync session = Session;
        if (session == null || session == subscribedSession) return;
        UnsubscribeSession();
        subscribedSession = session;
        session.OnWitchSetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        session.OnWitchSetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
        session.OnWitchPlayer1InputOnGrid += HandlePlayer1InputOnGrid;
        session.OnWitchPlayer2InputOnGrid += HandlePlayer2InputOnGrid;
        session.OnWitchP1CheckGarbageLine += HandleP1CheckGarbageLine;
        session.OnWitchP2CheckGarbageLine += HandleP2CheckGarbageLine;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnWitchSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnWitchSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnWitchPlayer1InputOnGrid -= HandlePlayer1InputOnGrid;
        subscribedSession.OnWitchPlayer2InputOnGrid -= HandlePlayer2InputOnGrid;
        subscribedSession.OnWitchP1CheckGarbageLine -= HandleP1CheckGarbageLine;
        subscribedSession.OnWitchP2CheckGarbageLine -= HandleP2CheckGarbageLine;
        subscribedSession = null;
    }

    private void OnDestroy()
    {
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= P1_CheckGarbageLine;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent -= P2_CheckGarbageLine;
        Player1_TetrisBlock.OnGarbageLinesCleared -= HandlePvEGarbageLinesCleared;
    }

    // Update is called once per frame
    void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        if (OnlineManager.Instance == null) return;

        if (startGameMatch.gameStarted == true) PreparePassiveForIntro();
        if (!startGameMatch.gameStarted) return;
        if (startGameMatch.gameStarted == true && !LocalTwoPlayerMode.IsActive && OnlineManager.LocalSelectedCharacterName == "Witch" && hasInit)
        {
            if (PvEMode.IsActive && !passiveWinTriggered && CheckPvEGrandPurificationReady())
            {
                passiveWinTriggered = PvEPrototypeController.Instance?.TriggerWitchGrandPurification() == true;
                return;
            }

            if (OnlineManager.Instance.IsMasterClient && !passiveWinTriggered && CheckPassiveWin())
            {
                passiveWinTriggered = true;
                pvpLineController.ShowResult_P1Win();
            }


            if (!OnlineManager.Instance.IsMasterClient && !passiveWinTriggered && CheckPassiveWin())
            {
                passiveWinTriggered = true;
                pvpLineController.ShowReuslt_P2Win();
            }
        }

        if (LocalTwoPlayerMode.IsActive)
        {
            if (!passiveWinTriggered && LocalTwoPlayerMode.IsCharacter(1, "Witch") && CheckPassiveWin(1))
            {
                passiveWinTriggered = true;
                pvpLineController.ShowResult_P1Win();
            }
            if (!passiveWinTriggered && LocalTwoPlayerMode.IsCharacter(2, "Witch") && CheckPassiveWin(2))
            {
                passiveWinTriggered = true;
                pvpLineController.ShowReuslt_P2Win();
            }
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1))) UseActive(1);
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2))) UseActive(2);
        }
        else if (Input.GetKeyDown(KeyCode.A)) UseActive();
    }

    #region initialize

    private void Init()
    {
        if (OnlineManager.Instance == null) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Witch"))
            {
                player1_defense_gauge = 0;
                Player1_BlockGrid();
                Session?.RPC_Witch_SetBoolAsTrueP1();
            }
            if (LocalTwoPlayerMode.IsCharacter(2, "Witch"))
            {
                player2_defense_gauge = 0;
                Player2_BlockGrid();
                Session?.RPC_Witch_SetBoolAsTrueP2();
            }
            hasInit = true;
            return;
        }
        if (OnlineManager.LocalSelectedCharacterName != "Witch")
        {
            hasInit = true;
            return;
        }
        if (OnlineManager.Instance.IsMasterClient)
        {
            player1_defense_gauge = 0;
            pveGarbageLinesCleared = 0;
            Player1_BlockGrid();
            gameCharacter.player1_maxSkillGauge = 2.0f;

            gameCharacter.player1_skill_2 = true;
            Session?.RPC_Witch_SetBoolAsTrueP1();
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            player2_defense_gauge = 0;
            Player2_BlockGrid();
            gameCharacter.player2_maxSkillGauge = 2.0f;

            gameCharacter.player2_skill_2 = true;
            Session?.RPC_Witch_SetBoolAsTrueP2();
        }

        hasInit = true;
        Debug.Log(hasInit);
    }

    public void PreparePassiveForIntro()
    {
        bool gridsReady = PvEMode.IsActive
            ? Player1_TetrisBlock.grid_1 != null
            : Player1_TetrisBlock.grid_1 != null && Player2_TetrisBlock.grid_2 != null;
        if (!hasInit && gridsReady) Init();
    }

    void HandleSetBoolAsTrueP1()
    {
        p1_defense_UI.SetActive(true);
        gameCharacter.ConfigureSkill(1, 2f, 2);
        player1PassiveArmed = true;
    }
    void HandleSetBoolAsTrueP2()
    {
        p2_defense_UI.SetActive(true);
        gameCharacter.ConfigureSkill(2, 2f, 2);
        player2PassiveArmed = true;
    }

    void Player1_BlockGrid()
    {
        int emptyXAxis = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width + 1);
        float randomChance;
        for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.bottomHeight + 10; ++y)
        {
            randomChance = Random.Range(0f, 1f);

            if (randomChance > 0.7f) emptyXAxis = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width);

            for (int x = Player1_TetrisBlock.leftMostXAxis; x < Player1_TetrisBlock.width + 1; ++x)
            {
                if (x != emptyXAxis && OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
                {
                    Session?.RPC_Witch_Player1InputOnGrid(x, y);
                }
            }
        }
    }

    void Player2_BlockGrid()
    {
        int emptyXAxis = Random.Range(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width);
        float randomChance;

        for (int y = Player2_TetrisBlock.bottomHeight; y < Player2_TetrisBlock.bottomHeight + 10; ++y)
        {
            randomChance = Random.Range(0f, 1f);
            if (randomChance > 0.7f) emptyXAxis = Random.Range(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width);

            for (int x = Player2_TetrisBlock.leftMostXAxis; x < Player2_TetrisBlock.width + 1; ++x)
                if (x != emptyXAxis && OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
                    Session?.RPC_Witch_Player2InputOnGrid(x, y);
        }
    }
    void HandlePlayer1InputOnGrid(int x, int y)
    {
        GameObject garbageBlock = Instantiate(garbageBlockPrefab, new Vector3(x, y, 0), Quaternion.identity);
        Player1_TetrisBlock.grid_1[x, y] = garbageBlock.transform;
        Player1_TetrisBlock.highestHeight = y;
        AnimatePassiveBlock(garbageBlock, x, y);
    }

    void HandlePlayer2InputOnGrid(int x, int y)
    {
        GameObject garbageBlock = Instantiate(garbageBlockPrefab, new Vector3(x, y, 0), Quaternion.identity);
        Player2_TetrisBlock.grid_2[x, y] = garbageBlock.transform;
        Player2_TetrisBlock.highestHeight = y;
        AnimatePassiveBlock(garbageBlock, x, y);
    }

    private void AnimatePassiveBlock(GameObject block, int x, int y)
    {
        Vector3 targetScale = block.transform.localScale;
        block.transform.localScale = Vector3.zero;
        float delay = Mathf.Clamp((y - Player1_TetrisBlock.bottomHeight) * 0.07f + (x % 10) * 0.008f, 0f, 1.15f);
        StartCoroutine(RevealPassiveBlock(block.transform, targetScale, delay));
    }

    private IEnumerator RevealPassiveBlock(Transform block, Vector3 targetScale, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        const float duration = 0.2f;
        float elapsed = 0f;
        while (block != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            block.localScale = targetScale * (1f - Mathf.Pow(1f - t, 3f));
            yield return null;
        }
        if (block != null) block.localScale = targetScale;
    }

    #endregion

    #region active

    void P1_CheckGarbageLine(int rows, string player)
    {
        if (PvEMode.IsActive) return;
        if (OnlineManager.Instance == null || (!LocalTwoPlayerMode.IsActive && !OnlineManager.Instance.IsMasterClient) || !LocalTwoPlayerMode.IsCharacter(1, "Witch")) return;
        Session?.RPC_Witch_P1CheckGarbageLine(rows);
    }
    void HandleP1CheckGarbageLine(int rows)
    {
        if (!gameCharacter.player1_skill_2) return;
        if (player1_defense_gauge + rows < max_defense_gauge) player1_defense_gauge += rows;
        else player1_defense_gauge = max_defense_gauge;

        p1_defense_text.text = player1_defense_gauge.ToString("0.#");
    }
    void P2_CheckGarbageLine(int rows, string player)
    {
        if (OnlineManager.Instance == null || (!LocalTwoPlayerMode.IsActive && OnlineManager.Instance.IsMasterClient) || !LocalTwoPlayerMode.IsCharacter(2, "Witch")) return;
        Session?.RPC_Witch_P2CheckGarbageLine(rows);
    }
    void HandleP2CheckGarbageLine(int rows)
    {
        if (!gameCharacter.player2_skill_2) return;
        if (player2_defense_gauge + rows < max_defense_gauge) player2_defense_gauge += rows;
        else player2_defense_gauge = max_defense_gauge;

        p2_defense_text.text = player2_defense_gauge.ToString("0.#");
    }

    private void HandlePvEGarbageLinesCleared(int rows)
    {
        if (!PvEMode.IsActive || OnlineManager.LocalSelectedCharacterName != "Witch" || rows <= 0) return;
        pveGarbageLinesCleared = Mathf.Min(
            PvEGrandPurificationRequiredGarbageLines,
            pveGarbageLinesCleared + rows);
        player1_defense_gauge = Mathf.Min(max_defense_gauge, player1_defense_gauge + rows * 0.5f);
        if (p1_defense_text != null) p1_defense_text.text = player1_defense_gauge.ToString("0.#");

        // 10번째 쓰레기 줄을 지운 순간에 바로 발동해야 한다.
        // Update까지 미루면 같은 프레임의 일반 공격이 먼저 라운드를 넘기고,
        // 대정화가 다음 몬스터에게 잘못 적용될 수 있다.
        if (!passiveWinTriggered && CheckPvEGrandPurificationReady())
            passiveWinTriggered = PvEPrototypeController.Instance?.TriggerWitchGrandPurification() == true;
    }

    void UseActive(int requestedPlayer = 0)
    {
        if (OnlineManager.Instance == null) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (!LocalTwoPlayerMode.IsCharacter(requestedPlayer, "Witch")) return;
        }
        else if (OnlineManager.LocalSelectedCharacterName != "Witch") return;

        if (PvEMode.IsActive)
        {
            if (gameCharacter.player1_currentSkillGauge < gameCharacter.player1_maxSkillGauge) return;
            int cancellable = Mathf.FloorToInt(player1_defense_gauge);
            int blocked = PvEPrototypeController.Instance?.CancelPendingGarbageRows(cancellable) ?? 0;
            if (blocked <= 0) return;

            animator_p1.SetTrigger("Attack");
            player1_defense_gauge -= blocked;
            if (p1_defense_text != null) p1_defense_text.text = player1_defense_gauge.ToString("0.#");
            gameCharacter.ConsumeSkillGauge(1);
            PvEPrototypeController.Instance?.NotifySkillGaugeChanged();
            Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
            return;
        }

        if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 1 : OnlineManager.Instance.IsMasterClient) && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
        {
            animator_p1.SetTrigger("Attack");
            if (player1_defense_gauge == 0) return;

            int blocked = Mathf.Min(pvpLineController.rowsToAddPlayer1, Mathf.FloorToInt(player1_defense_gauge));
            pvpLineController.rowsToAddPlayer1 -= blocked;
            Session?.RPC_P1UpdateTrashGauge(pvpLineController.rowsToAddPlayer1);
            Session?.RPC_Witch_P1CheckGarbageLine(-blocked);
            gameCharacter.ConsumeSkillGauge(1);
            Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
        }
        else if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 2 : !OnlineManager.Instance.IsMasterClient) && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
        {
            animator_p2.SetTrigger("Attack");
            if (player2_defense_gauge == 0) return;

            int blocked = Mathf.Min(pvpLineController.rowsToAddPlayer2, Mathf.FloorToInt(player2_defense_gauge));
            pvpLineController.rowsToAddPlayer2 -= blocked;
            Session?.RPC_P2UpdateTrashGauge(pvpLineController.rowsToAddPlayer2);
            Session?.RPC_Witch_P2CheckGarbageLine(-blocked);

            // 원본 코드 그대로 보존: !IsMasterClient 분기에서도 player1_currentSkillGauge를 0으로 만드는
            // 원본의 동작(아마도 원본의 오타/버그로 보임)을 그대로 유지했습니다.
            gameCharacter.ConsumeSkillGauge(2);
            Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
        }
    }
    #endregion

    #region passive
    private bool CheckPvEGrandPurificationReady()
    {
        return player1PassiveArmed
            && pveGarbageLinesCleared >= PvEGrandPurificationRequiredGarbageLines;
    }

    bool CheckPassiveWin()
    {
        if (OnlineManager.Instance == null) return false;
        if (OnlineManager.LocalSelectedCharacterName != "Witch") return false;

        if (OnlineManager.Instance.IsMasterClient)
        {
            if (!player1PassiveArmed) return false;
            if (Player1_TetrisBlock.grid_1 == null) return false;

            for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.height; ++y)
                for (int x = Player1_TetrisBlock.leftMostXAxis; x < Player1_TetrisBlock.width + 1; ++x)
                    if (Player1_TetrisBlock.grid_1[x, y] != null)
                        if (Player1_TetrisBlock.grid_1[x, y].gameObject.CompareTag("Garbage")) return false;
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            if (!player2PassiveArmed) return false;
            if (Player2_TetrisBlock.grid_2 == null) return false;

            for (int y = Player2_TetrisBlock.bottomHeight; y < Player2_TetrisBlock.height; ++y)
                for (int x = Player2_TetrisBlock.leftMostXAxis; x < Player2_TetrisBlock.width + 1; ++x)
                    if (Player2_TetrisBlock.grid_2[x, y] != null)
                        if (Player2_TetrisBlock.grid_2[x, y].gameObject.CompareTag("Garbage")) return false;
        }

        return true;
    }

    bool CheckPassiveWin(int player)
    {
        bool armed = player == 1 ? player1PassiveArmed : player2PassiveArmed;
        if (!armed) return false;
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        if (grid == null) return false;
        for (int y = bottom; y < top; y++)
            for (int x = left; x <= right; x++)
                if (grid[x, y] != null && grid[x, y].CompareTag("Garbage")) return false;
        return true;
    }
    #endregion
}
