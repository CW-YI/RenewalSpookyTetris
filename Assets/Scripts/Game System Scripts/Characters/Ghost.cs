using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Ghost : MonoBehaviour
{
    private PvPLineController pvpLineController;
    private TextMeshProUGUI passiveText;

    /// <summary>
    /// 플레이어 1이 상대방에게 보낼 예정인 줄 수
    /// </summary>
    [SerializeField] private int player1NumberOfRows = 0;
    /// <summary>
    /// 플레이어 2가 상대방에게 보낼 예정인 줄 수
    /// </summary>
    [SerializeField] private int player2NumberOfRows = 0;

    public GameCharacter gameCharacter;
    public Animator animator_p1;
    public Animator animator_p2;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private bool initialized;

    private void Awake()
    {
        gameCharacter.player2_currentSkillGauge = 0f;
        gameCharacter.player1_currentSkillGauge = 0f;

        SceneManager.sceneLoaded += OnSceneLoaded;

        Debug.Log("P1:" + gameCharacter.player1_currentSkillGauge);
        Debug.Log("P2:" + gameCharacter.player2_currentSkillGauge);
    }
    void Start()
    {
        pvpLineController = FindAnyObjectByType<PvPLineController>();

        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += SetNumberOfLinesForP1;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent += SetNumberOfLinesForP2;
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
        session.OnGhostSetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        session.OnGhostSetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
        session.OnGhostSetNumberOfLinesP1 += HandleSetNumberOfLinesP1;
        session.OnGhostSetNumberOfLinesP2 += HandleSetNumberOfLinesP2;
        session.OnGhostAddRowToPlayer1 += HandleAddRowToPlayer1;
        session.OnGhostAddRowToPlayer2 += HandleAddRowToPlayer2;
        session.OnGhostUseSkillOnPlayer1 += HandleUseSkillOnPlayer1;
        session.OnGhostUseSkillOnPlayer2 += HandleUseSkillOnPlayer2;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnGhostSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnGhostSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnGhostSetNumberOfLinesP1 -= HandleSetNumberOfLinesP1;
        subscribedSession.OnGhostSetNumberOfLinesP2 -= HandleSetNumberOfLinesP2;
        subscribedSession.OnGhostAddRowToPlayer1 -= HandleAddRowToPlayer1;
        subscribedSession.OnGhostAddRowToPlayer2 -= HandleAddRowToPlayer2;
        subscribedSession.OnGhostUseSkillOnPlayer1 -= HandleUseSkillOnPlayer1;
        subscribedSession.OnGhostUseSkillOnPlayer2 -= HandleUseSkillOnPlayer2;
        subscribedSession = null;
    }

    private void OnDestroy()
    {
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= SetNumberOfLinesForP1;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent -= SetNumberOfLinesForP2;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        gameCharacter.player1_skill_6 = false;
        gameCharacter.player2_skill_6 = false;
        gameCharacter.player1_currentSkillGauge = 0f;
        gameCharacter.player2_currentSkillGauge = 0f;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "OnlineTetris" || scene.name == LocalTwoPlayerMode.GameScene) initialized = false;
    }

    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;

        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Ghost")) Session?.RPC_Ghost_SetBoolAsTrueP1();
            if (LocalTwoPlayerMode.IsCharacter(2, "Ghost")) Session?.RPC_Ghost_SetBoolAsTrueP2();
            pvpLineController = FindAnyObjectByType<PvPLineController>();
            return;
        }

        if (OnlineManager.Instance.IsMasterClient)
        {
            if (OnlineManager.LocalSelectedCharacterName == "Ghost")
            {
                gameCharacter.player1_maxSkillGauge = 6.0f;
                gameCharacter.player1_currentSkillGauge = 0f;
                gameCharacter.player1_skill_6 = true;
                Session?.RPC_Ghost_SetBoolAsTrueP1();
            }
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            if (OnlineManager.LocalSelectedCharacterName == "Ghost")
            {
                gameCharacter.player2_maxSkillGauge = 6.0f;
                gameCharacter.player2_currentSkillGauge = 0f;
                gameCharacter.player2_skill_6 = true;
                Session?.RPC_Ghost_SetBoolAsTrueP2();
            }
        }
        else enabled = false;

        pvpLineController = FindAnyObjectByType<PvPLineController>();
    }

    public void PreparePassiveForIntro()
    {
        if (initialized) return;
        Initialize();
        initialized = true;
    }

    void HandleSetBoolAsTrueP1()
    {
        gameCharacter.ConfigureSkill(1, 6f, 6);
    }
    void HandleSetBoolAsTrueP2()
    {
        gameCharacter.ConfigureSkill(2, 6f, 6);
    }

    void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        StartGameMatch match = FindAnyObjectByType<StartGameMatch>();
        if (match?.gameStarted == true) PreparePassiveForIntro();
        if (match == null || !match.gameStarted) return;
        Ghost_PassiveAbility();
        Ghost_ActiveAbility();
    }

    private void Ghost_PassiveAbility()
    {
        if (OnlineManager.Instance == null) return;
        if (PvEMode.IsActive) return;

        if (player1NumberOfRows == player2NumberOfRows && (player1NumberOfRows > 0 && player2NumberOfRows > 0))
        {
            if (LocalTwoPlayerMode.IsActive)
            {
                if (LocalTwoPlayerMode.IsCharacter(1, "Ghost")) Session?.RPC_Ghost_AddRowToPlayer2();
                if (LocalTwoPlayerMode.IsCharacter(2, "Ghost")) Session?.RPC_Ghost_AddRowToPlayer1();
            }
            else if (OnlineManager.Instance.IsMasterClient)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Ghost")
                {
                    Session?.RPC_Ghost_AddRowToPlayer2();
                }
            }
            else if (!OnlineManager.Instance.IsMasterClient)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Ghost")
                {
                    Session?.RPC_Ghost_AddRowToPlayer1();
                }
            }
        }
    }


    private void Ghost_ActiveAbility()
    {
        if (OnlineManager.Instance == null) return;

        if (PvEMode.IsActive)
        {
            if (Input.GetKeyDown(KeyCode.A)
                && OnlineManager.LocalSelectedCharacterName == "Ghost"
                && gameCharacter.player1_currentSkillGauge >= gameCharacter.player1_maxSkillGauge
                && PvEPrototypeController.Instance?.TryGhostReflect() == true)
            {
                Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                gameCharacter.ConsumeSkillGauge(1);
                PvEPrototypeController.Instance?.NotifySkillGaugeChanged();
                animator_p1.SetTrigger("Attack");
            }
            return;
        }

        if (LocalTwoPlayerMode.IsActive)
        {
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1))) UseLocalActive(1);
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2))) UseLocalActive(2);
            return;
        }

        if (Input.GetKeyDown(KeyCode.A))
        {
            if (OnlineManager.Instance.IsMasterClient)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Ghost")
                {
                    if ((int)gameCharacter.player1_currentSkillGauge < (int)gameCharacter.player1_maxSkillGauge)
                    {
                        Debug.Log("Player1: Not enough skill gauge");
                        Debug.Log("current: " + gameCharacter.player1_currentSkillGauge + "max : " + gameCharacter.player1_maxSkillGauge);
                    }
                    else if (pvpLineController == null || pvpLineController.rowsToAddPlayer1 == 0)
                    {
                        Debug.Log("Player1: Cannot use skill now");
                        Debug.Log("rows:" + (pvpLineController == null ? 0 : pvpLineController.rowsToAddPlayer1));
                    }
                    else
                    {
                        Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                        // 원본은 RpcTarget.AllBuffered(늦게 합류하는 클라이언트에게도 재전송)였으나,
                        // 이 게임은 라운드 중 재접속/늦은 합류를 지원하지 않으므로 일반 All 브로드캐스트로 단순화함
                        Session?.RPC_Ghost_UseSkillOnPlayer2(pvpLineController.rowsToAddPlayer1);
                        animator_p1.SetTrigger("Attack");
                    }
                }
            }
            else if (!OnlineManager.Instance.IsMasterClient)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Ghost")
                {
                    if (gameCharacter.player2_currentSkillGauge < gameCharacter.player2_maxSkillGauge)
                    {
                        Debug.Log("Player2: Not enough skill gauge");
                    }
                    else if (pvpLineController == null || pvpLineController.rowsToAddPlayer2 == 0)
                    {
                        Debug.Log("Player2: Cannot use skill now");
                    }
                    else
                    {
                        Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
                        Session?.RPC_Ghost_UseSkillOnPlayer1(pvpLineController.rowsToAddPlayer2);
                        animator_p2.SetTrigger("Attack");
                    }
                }
            }
        }
    }

    private void UseLocalActive(int player)
    {
        if (!LocalTwoPlayerMode.IsCharacter(player, "Ghost") || pvpLineController == null) return;
        float current = player == 1 ? gameCharacter.player1_currentSkillGauge : gameCharacter.player2_currentSkillGauge;
        float maximum = player == 1 ? gameCharacter.player1_maxSkillGauge : gameCharacter.player2_maxSkillGauge;
        int pending = player == 1 ? pvpLineController.rowsToAddPlayer1 : pvpLineController.rowsToAddPlayer2;
        if (current < maximum || pending <= 0) return;

        if (player == 1)
        {
            Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
            Session?.RPC_Ghost_UseSkillOnPlayer2(pending);
            animator_p1.SetTrigger("Attack");
        }
        else
        {
            Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
            Session?.RPC_Ghost_UseSkillOnPlayer1(pending);
            animator_p2.SetTrigger("Attack");
        }
    }

    #region player 1
    /// <summary>
    /// 플레이어 1이 상대방에게 보낼 예정인 줄 수를 설정하는 함수
    /// </summary>
    /// <param name="rows"></param>
    /// <param name="player"></param>
    void SetNumberOfLinesForP1(int rows, string player)
    {
        Session?.RPC_Ghost_SetNumberOfLinesP1(rows);
    }
    void HandleSetNumberOfLinesP1(int rows)
    {
        player1NumberOfRows = rows;
    }

    void HandleAddRowToPlayer1()
    {
        pvpLineController.rowsToAddPlayer1 += 1;
        player1NumberOfRows = 0;
        player2NumberOfRows = 0;
        if (LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient) Session?.RPC_P1UpdateTrashGauge(pvpLineController.rowsToAddPlayer1);
    }
    void HandleUseSkillOnPlayer2(int rows)
    {
        pvpLineController.rowsToAddPlayer1 = Mathf.Max(0, pvpLineController.rowsToAddPlayer1 - rows);
        pvpLineController.rowsToAddPlayer2 += rows;
        gameCharacter.ConsumeSkillGauge(1);
        if (LocalTwoPlayerMode.IsActive || OnlineManager.Instance.IsMasterClient)
        {
            Session?.RPC_P1UpdateTrashGauge(pvpLineController.rowsToAddPlayer1);
            Session?.RPC_P2UpdateTrashGauge(pvpLineController.rowsToAddPlayer2);
        }
    }
    #endregion

    #region player 2
    /// <summary>
    /// 플레이어 2가 상대방에게 보낼 예정인 줄 수를 설정하는 함수
    /// </summary>
    /// <param name="rows"></param>
    /// <param name="player"></param>
    void SetNumberOfLinesForP2(int rows, string player)
    {
        Session?.RPC_Ghost_SetNumberOfLinesP2(rows);
    }
    void HandleSetNumberOfLinesP2(int rows)
    {
        player2NumberOfRows = rows;
    }
    void HandleAddRowToPlayer2()
    {
        pvpLineController.rowsToAddPlayer2 += 1;
        player1NumberOfRows = 0;
        player2NumberOfRows = 0;
        if (LocalTwoPlayerMode.IsActive || OnlineManager.Instance.IsMasterClient) Session?.RPC_P2UpdateTrashGauge(pvpLineController.rowsToAddPlayer2);
    }

    void HandleUseSkillOnPlayer1(int rows)
    {
        pvpLineController.rowsToAddPlayer2 = Mathf.Max(0, pvpLineController.rowsToAddPlayer2 - rows);
        pvpLineController.rowsToAddPlayer1 += rows;
        gameCharacter.ConsumeSkillGauge(2);
        if (LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient)
        {
            Session?.RPC_P2UpdateTrashGauge(pvpLineController.rowsToAddPlayer2);
            Session?.RPC_P1UpdateTrashGauge(pvpLineController.rowsToAddPlayer1);
        }
    }
    #endregion
}
