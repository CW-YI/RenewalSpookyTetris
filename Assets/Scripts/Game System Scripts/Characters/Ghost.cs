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

    private bool player1_hasUsedPassive = false;
    private bool player2_hasUsedPassive = false;

    public GameCharacter gameCharacter;
    public Animator animator_p1;
    public Animator animator_p2;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;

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
        Initialize();

        pvpLineController = FindAnyObjectByType<PvPLineController>();

        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += SetNumberOfLinesForP1;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent += SetNumberOfLinesForP2;
    }

    private void OnEnable()
    {
        if (Session == null) return;

        Session.OnGhostSetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        Session.OnGhostSetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
        Session.OnGhostSetNumberOfLinesP1 += HandleSetNumberOfLinesP1;
        Session.OnGhostSetNumberOfLinesP2 += HandleSetNumberOfLinesP2;
        Session.OnGhostAddRowToPlayer1 += HandleAddRowToPlayer1;
        Session.OnGhostAddRowToPlayer2 += HandleAddRowToPlayer2;
        Session.OnGhostUseSkillOnPlayer1 += HandleUseSkillOnPlayer1;
        Session.OnGhostUseSkillOnPlayer2 += HandleUseSkillOnPlayer2;
    }

    private void OnDisable()
    {
        if (Session == null) return;

        Session.OnGhostSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        Session.OnGhostSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        Session.OnGhostSetNumberOfLinesP1 -= HandleSetNumberOfLinesP1;
        Session.OnGhostSetNumberOfLinesP2 -= HandleSetNumberOfLinesP2;
        Session.OnGhostAddRowToPlayer1 -= HandleAddRowToPlayer1;
        Session.OnGhostAddRowToPlayer2 -= HandleAddRowToPlayer2;
        Session.OnGhostUseSkillOnPlayer1 -= HandleUseSkillOnPlayer1;
        Session.OnGhostUseSkillOnPlayer2 -= HandleUseSkillOnPlayer2;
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
        if (scene.name == "OnlineTetris") Initialize();
    }

    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;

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

    void HandleSetBoolAsTrueP1()
    {
        gameCharacter.player1_skill_4 = false;
        gameCharacter.player1_skill_6 = true;
        gameCharacter.player1_maxSkillGauge = 6.0f;
        gameCharacter.player1_currentSkillGauge = 0f;
    }
    void HandleSetBoolAsTrueP2()
    {
        gameCharacter.player2_skill_4 = false;
        gameCharacter.player2_skill_6 = true;
        gameCharacter.player2_maxSkillGauge = 6.0f;
        gameCharacter.player2_currentSkillGauge = 0f;
    }

    void Update()
    {
        Ghost_PassiveAbility();
        Ghost_ActiveAbility();
    }

    private void Ghost_PassiveAbility()
    {
        if (OnlineManager.Instance == null) return;

        if (player1NumberOfRows == player2NumberOfRows && (player1NumberOfRows > 0 && player2NumberOfRows > 0))
        {
            if (OnlineManager.Instance.IsMasterClient && !player1_hasUsedPassive)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Ghost")
                {
                    Session?.RPC_Ghost_AddRowToPlayer2();
                }
            }
            else if (!OnlineManager.Instance.IsMasterClient && !player2_hasUsedPassive)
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
                    else if (player2NumberOfRows == 0)
                    {
                        Debug.Log("Player1: Cannot use skill now");
                        Debug.Log("rows:" + player2NumberOfRows);
                    }
                    else
                    {
                        Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                        // 원본은 RpcTarget.AllBuffered(늦게 합류하는 클라이언트에게도 재전송)였으나,
                        // 이 게임은 라운드 중 재접속/늦은 합류를 지원하지 않으므로 일반 All 브로드캐스트로 단순화함
                        Session?.RPC_Ghost_UseSkillOnPlayer2(player2NumberOfRows);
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
                    else if (player1NumberOfRows == 0)
                    {
                        Debug.Log("Player2: Cannot use skill now");
                    }
                    else
                    {
                        Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
                        Session?.RPC_Ghost_UseSkillOnPlayer1(player1NumberOfRows);
                        animator_p2.SetTrigger("Attack");
                    }
                }
            }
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
        player2_hasUsedPassive = false;
    }
    void HandleSetNumberOfLinesP1(int rows)
    {
        player1NumberOfRows = rows;
    }

    void HandleAddRowToPlayer1()
    {
        pvpLineController.rowsToAddPlayer1 += 1;
        player1_hasUsedPassive = true;
        player1NumberOfRows = 0;
        player2NumberOfRows = 0;
    }
    void HandleUseSkillOnPlayer2(int rows)
    {
        pvpLineController.rowsToAddPlayer2 += rows;
        gameCharacter.player1_currentSkillGauge = 0f;

        if (gameCharacter.player1_skill_4) gameCharacter.player1_skillGauge_4.fillAmount = 0;
        else if (gameCharacter.player1_skill_6) gameCharacter.player1_skillGauge_6.fillAmount = 0;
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
        player1_hasUsedPassive = false;
    }
    void HandleAddRowToPlayer2()
    {
        pvpLineController.rowsToAddPlayer2 += 1;
        player2_hasUsedPassive = false;
        player1NumberOfRows = 0;
        player2NumberOfRows = 0;
    }

    void HandleUseSkillOnPlayer1(int rows)
    {
        pvpLineController.rowsToAddPlayer1 += rows;
        gameCharacter.player2_currentSkillGauge = 0f;
        if (gameCharacter.player2_skill_4) gameCharacter.player2_skillGauge_4.fillAmount = 0;
        else if (gameCharacter.player2_skill_6) gameCharacter.player2_skillGauge_6.fillAmount = 0;
    }
    #endregion
}
