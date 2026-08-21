using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Witch : MonoBehaviour
{
    public PvPLineController pvpLineController;
    public StartGameMatch startGameMatch;
    public GameCharacter gameCharacter;

    public GameObject garbageBlockPrefab;
    public Animator animator_p1;
    public Animator animator_p2;

    bool hasInit = false;
    bool player1PassiveArmed;
    bool player2PassiveArmed;
    bool passiveWinTriggered;
    // Start is called before the first frame update

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private WitchSkillVFX skillVfx;

    private void Awake()
    {
        skillVfx = GetComponent<WitchSkillVFX>();
        if (skillVfx == null) skillVfx = gameObject.AddComponent<WitchSkillVFX>();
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
        session.OnWitchActiveSweep += HandleActiveSweep;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnWitchSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnWitchSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnWitchPlayer1InputOnGrid -= HandlePlayer1InputOnGrid;
        subscribedSession.OnWitchPlayer2InputOnGrid -= HandlePlayer2InputOnGrid;
        subscribedSession.OnWitchActiveSweep -= HandleActiveSweep;
        subscribedSession = null;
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
                Player1_BlockGrid();
                Session?.RPC_Witch_SetBoolAsTrueP1();
            }
            if (LocalTwoPlayerMode.IsCharacter(2, "Witch"))
            {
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
            Player1_BlockGrid();
            gameCharacter.player1_maxSkillGauge = 2.0f;

            gameCharacter.player1_skill_2 = true;
            Session?.RPC_Witch_SetBoolAsTrueP1();
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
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
        if (!hasInit && Player1_TetrisBlock.grid_1 != null && Player2_TetrisBlock.grid_2 != null) Init();
    }

    void HandleSetBoolAsTrueP1()
    {
        gameCharacter.ConfigureSkill(1, 2f, 2);
        player1PassiveArmed = true;
    }
    void HandleSetBoolAsTrueP2()
    {
        gameCharacter.ConfigureSkill(2, 2f, 2);
        player2PassiveArmed = true;
    }

    void Player1_BlockGrid()
    {
        int emptyXAxis = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width + 1);
        for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.bottomHeight + 10; ++y)
        {
            emptyXAxis = NextDifferentColumn(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width, emptyXAxis);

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

        for (int y = Player2_TetrisBlock.bottomHeight; y < Player2_TetrisBlock.bottomHeight + 10; ++y)
        {
            emptyXAxis = NextDifferentColumn(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width, emptyXAxis);

            for (int x = Player2_TetrisBlock.leftMostXAxis; x < Player2_TetrisBlock.width + 1; ++x)
                if (x != emptyXAxis && OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
                    Session?.RPC_Witch_Player2InputOnGrid(x, y);
        }
    }

    // 인접한 두 줄이 같은 열에 빈 칸을 두지 않도록 보장 — 세로 한 줄로 여러 줄을 한 번에 뚫는 것을 방지
    private static int NextDifferentColumn(int left, int right, int previous)
    {
        int next = Random.Range(left, right + 1);
        if (next == previous) next = next == right ? left : next + 1;
        return next;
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

    private void HandleActiveSweep(int player, int blockedRows)
    {
        Animator animator = player == 1 ? animator_p1 : animator_p2;
        UnityEngine.UI.Slider trashGauge = player == 1 ? pvpLineController.P1_trash_gauge : pvpLineController.P2_trash_gauge;
        float startingGaugeValue = pvpLineController.TrashGaugeValueForRows(blockedRows);
        skillVfx?.PlayActive(player, blockedRows, animator, trashGauge, startingGaugeValue);
    }

    void UseActive(int requestedPlayer = 0)
    {
        if (OnlineManager.Instance == null) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (!LocalTwoPlayerMode.IsCharacter(requestedPlayer, "Witch")) return;
        }
        else if (OnlineManager.LocalSelectedCharacterName != "Witch") return;

        if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 1 : OnlineManager.Instance.IsMasterClient) && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
        {
            if (pvpLineController.rowsToAddPlayer1 <= 0) return;

            int blocked = pvpLineController.rowsToAddPlayer1;
            if (Session != null) Session.RPC_Witch_ActiveSweep(1, blocked);
            else HandleActiveSweep(1, blocked);
            pvpLineController.rowsToAddPlayer1 -= blocked;
            Session?.RPC_P1UpdateTrashGauge(pvpLineController.rowsToAddPlayer1);
            gameCharacter.ConsumeSkillGauge(1);
            Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
        }
        else if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 2 : !OnlineManager.Instance.IsMasterClient) && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
        {
            if (pvpLineController.rowsToAddPlayer2 <= 0) return;

            int blocked = pvpLineController.rowsToAddPlayer2;
            if (Session != null) Session.RPC_Witch_ActiveSweep(2, blocked);
            else HandleActiveSweep(2, blocked);
            pvpLineController.rowsToAddPlayer2 -= blocked;
            Session?.RPC_P2UpdateTrashGauge(pvpLineController.rowsToAddPlayer2);
            gameCharacter.ConsumeSkillGauge(2);
            Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
        }
    }
    #endregion

    #region passive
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
