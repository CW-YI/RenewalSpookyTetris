using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GameCharacter : MonoBehaviour
{
    #region 플레이어 1 스킬 게이지 관련 변수
    public float player1_currentSkillGauge = 0f;
    public float player1_maxSkillGauge = 6f;
    protected float player1_base_skillGaugeIncrementRate = 0.1f;
    protected float player1_lineDelete_skillGaugeIncrementRate = 1f;
    protected float player1_attacked_skillGaugeIncrementRate = 0.5f;

    protected bool player1_hasUsedSpecialRecovery = false;
    public bool player1_skill_4 = false;
    public bool player1_skill_6 = false;
    public bool player1_skill_2 = false;
    public bool player1_skill_8 = false;

    #region skill gauge
    public Image player1_skillGauge_2;
    public Image player1_skillGauge_4;
    public Image player1_skillGauge_6;
    public Image player1_skillGauge_8;
    #endregion

    #endregion

    #region 플레이어 2 스킬 게이지 관련 변수
    public float player2_currentSkillGauge = 0f;
    public float player2_maxSkillGauge = 6f;
    protected float player2_base_skillGaugeIncrementRate = 0.1f;
    protected float player2_lineDelete_skillGaugeIncrementRate = 1f;
    protected float player2_attacked_skillGaugeIncrementRate = 0.5f;

    protected bool player2_hasUsedSpecialRecovery = false;
    public bool player2_skill_4 = false;
    public bool player2_skill_6 = false;
    public bool player2_skill_2 = false;
    public bool player2_skill_8 = false;

    #region skill gauge
    public Image player2_skillGauge_2;
    public Image player2_skillGauge_4;
    public Image player2_skillGauge_6;
    public Image player2_skillGauge_8;
    #endregion

    #endregion

    bool isfindImage = false;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private SkillGaugeReadyVFX player1ReadyVfx;
    private SkillGaugeReadyVFX player2ReadyVfx;
    private Image player1ReadyGauge;
    private Image player2ReadyGauge;

    private void Awake()
    {
        player2_currentSkillGauge = 0f;
        player1_currentSkillGauge = 0f;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private void Start()
    {
        Initialize();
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
        session.OnUpdateGaugePlayer1 += UpdateGaugePlayer1;
        session.OnUpdateGaugePlayer2 += UpdateGaugePlayer2;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnUpdateGaugePlayer1 -= UpdateGaugePlayer1;
        subscribedSession.OnUpdateGaugePlayer2 -= UpdateGaugePlayer2;
        subscribedSession = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "OnlineTetris" && scene.name != LocalTwoPlayerMode.GameScene) return;
        player1_currentSkillGauge = 0f;

        Session?.RPC_UpdateGaugePlayer1(0f);

        player2_currentSkillGauge = 0f;

        // 원본 코드 그대로 보존: Player2 초기화 시점에도 UpdateGaugePlayer1을 호출하던 원본의 동작을 유지함
        Session?.RPC_UpdateGaugePlayer1(0f);
    }

    void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        RefreshSkillReadyPresentation(1);
        RefreshSkillReadyPresentation(2);
        if (OnlineManager.Instance == null) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F2)) FillSkillGaugeForDebug();
#endif

        if ((LocalTwoPlayerMode.IsActive || OnlineManager.Instance.IsMasterClient) && !player1_hasUsedSpecialRecovery && (Player1_TetrisBlock.highestHeight > Player1_TetrisBlock.height * (2f / 3)))
        {
            if (player1_skillGauge_4 == null && player1_skillGauge_6 == null && player1_skillGauge_2 == null && player1_skillGauge_8 == null) return;
            Player1_On2Over3Filled_IncreaseSkillGauge();
            player1_hasUsedSpecialRecovery = true;
        }
        if ((LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient) && !player2_hasUsedSpecialRecovery && (Player2_TetrisBlock.highestHeight > Player2_TetrisBlock.height * (2f / 3)))
        {
            if (player2_skillGauge_4 == null && player2_skillGauge_6 == null && player2_skillGauge_2 == null && player2_skillGauge_8 == null) return;
            Player2_On2Over3Filled_IncreaseSkillGauge();
            player2_hasUsedSpecialRecovery = true;
            Debug.Log("HERE WE GO");
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void FillSkillGaugeForDebug()
    {
        if (LocalTwoPlayerMode.IsActive)
        {
            FillPlayerSkillGaugeForDebug(1);
            FillPlayerSkillGaugeForDebug(2);
        }
        else
        {
            FillPlayerSkillGaugeForDebug(OnlineManager.Instance.IsMasterClient ? 1 : 2);
        }

        Debug.Log("[Developer] F2: local skill gauge filled.");
    }

    private void FillPlayerSkillGaugeForDebug(int player)
    {
        float current = player == 1 ? player1_currentSkillGauge : player2_currentSkillGauge;
        float maximum = player == 1 ? player1_maxSkillGauge : player2_maxSkillGauge;
        float amount = Mathf.Max(0f, maximum - current);

        if (Session != null)
        {
            if (player == 1) Session.RPC_UpdateGaugePlayer1(amount);
            else Session.RPC_UpdateGaugePlayer2(amount);
        }
        else
        {
            if (player == 1) UpdateGaugePlayer1(amount);
            else UpdateGaugePlayer2(amount);
        }
    }
#endif

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        Player2_TetrisBlock.OnAddToGridFunctionCalled -= Player2_BlockPlacement_IncreaseSkillGauge; //블록 1개 배치할 때마다 +0.1
        PvPLineController.OnGarbageLinesAddedToPlayer1 -= Player2_OnSendGarbageLines_IncreaseSkillGauge; //쓰레기줄 보낼 때 줄당 +1
        PvPLineController.OnGarbageLinesAddedToPlayer2 -= Player2_OnReceiveGarbageLines_IncreaseSkillGauge; //공격받은 줄당 +0.5

        Player1_TetrisBlock.OnAddToGridFunctionCalled -= Player1_BlockPlacement_IncreaseSkillGauge;
        PvPLineController.OnGarbageLinesAddedToPlayer2 -= Player1_OnSendGarbageLines_IncreaseSkillGauge;
        PvPLineController.OnGarbageLinesAddedToPlayer1 -= Player1_OnReceiveGarbageLines_IncreaseSkillGauge;
        player2_currentSkillGauge = 0f;
        player1_currentSkillGauge = 0f;
    }

    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;

        #region player 2
        if (LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient)
        {
            Player2_TetrisBlock.OnAddToGridFunctionCalled -= Player2_BlockPlacement_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer1 -= Player2_OnSendGarbageLines_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer2 -= Player2_OnReceiveGarbageLines_IncreaseSkillGauge;
            Player2_TetrisBlock.OnAddToGridFunctionCalled += Player2_BlockPlacement_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer1 += Player2_OnSendGarbageLines_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer2 += Player2_OnReceiveGarbageLines_IncreaseSkillGauge;

            if (player2_skillGauge_2 != null) player2_skillGauge_2.fillAmount = 0;
            if (player2_skillGauge_4 != null) player2_skillGauge_4.fillAmount = 0;
            if (player2_skillGauge_6 != null) player2_skillGauge_6.fillAmount = 0;
            if (player2_skillGauge_8 != null) player2_skillGauge_8.fillAmount = 0;
            player2_currentSkillGauge = 0f;
        }
        #endregion

        #region player1
        if (LocalTwoPlayerMode.IsActive || OnlineManager.Instance.IsMasterClient)
        {
            Player1_TetrisBlock.OnAddToGridFunctionCalled -= Player1_BlockPlacement_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer2 -= Player1_OnSendGarbageLines_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer1 -= Player1_OnReceiveGarbageLines_IncreaseSkillGauge;
            Player1_TetrisBlock.OnAddToGridFunctionCalled += Player1_BlockPlacement_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer2 += Player1_OnSendGarbageLines_IncreaseSkillGauge;
            PvPLineController.OnGarbageLinesAddedToPlayer1 += Player1_OnReceiveGarbageLines_IncreaseSkillGauge;

            if (player1_skillGauge_2 != null) player1_skillGauge_2.fillAmount = 0;
            if (player1_skillGauge_4 != null) player1_skillGauge_4.fillAmount = 0;
            if (player1_skillGauge_6 != null) player1_skillGauge_6.fillAmount = 0;
            if (player1_skillGauge_8 != null) player1_skillGauge_8.fillAmount = 0;
            player1_currentSkillGauge = 0f;
        }
        #endregion

        if (!LocalTwoPlayerMode.IsCharacter(1, "Mummy") || !LocalTwoPlayerMode.IsCharacter(2, "Mummy"))
        {
            if (LocalTwoPlayerMode.IsActive)
            {
                if (!LocalTwoPlayerMode.IsCharacter(1, "Mummy"))
                {
                    Player1_TetrisBlock.leftMostXAxis = 9;
                    Player1_TetrisBlock.width = 18;
                    Player1_TetrisBlock.bottomHeight = 3;
                }
                if (!LocalTwoPlayerMode.IsCharacter(2, "Mummy"))
                {
                    Player2_TetrisBlock.leftMostXAxis = 32;
                    Player2_TetrisBlock.width = 41;
                    Player2_TetrisBlock.bottomHeight = 3;
                }
            }
            else if (OnlineManager.Instance.IsMasterClient)
            {
                if (Player1_TetrisBlock.leftMostXAxis != 9) Player1_TetrisBlock.leftMostXAxis = 9;
                if (Player1_TetrisBlock.width != 18) Player1_TetrisBlock.width = 18;
                if (Player1_TetrisBlock.bottomHeight != 3) Player1_TetrisBlock.bottomHeight = 3;
            }
            else
            {
                if (Player2_TetrisBlock.leftMostXAxis != 32) Player2_TetrisBlock.leftMostXAxis = 32;
                if (Player2_TetrisBlock.width != 41) Player2_TetrisBlock.width = 41;
                if (Player2_TetrisBlock.bottomHeight != 3) Player2_TetrisBlock.bottomHeight = 3;
            }
        }
    }

    public void ResetForNewMatch()
    {
        player1_currentSkillGauge = 0f;
        player2_currentSkillGauge = 0f;
        player1_hasUsedSpecialRecovery = false;
        player2_hasUsedSpecialRecovery = false;
        if (player1_skillGauge_2 != null) player1_skillGauge_2.fillAmount = 0f;
        if (player1_skillGauge_4 != null) player1_skillGauge_4.fillAmount = 0f;
        if (player1_skillGauge_6 != null) player1_skillGauge_6.fillAmount = 0f;
        if (player1_skillGauge_8 != null) player1_skillGauge_8.fillAmount = 0f;
        if (player2_skillGauge_2 != null) player2_skillGauge_2.fillAmount = 0f;
        if (player2_skillGauge_4 != null) player2_skillGauge_4.fillAmount = 0f;
        if (player2_skillGauge_6 != null) player2_skillGauge_6.fillAmount = 0f;
        if (player2_skillGauge_8 != null) player2_skillGauge_8.fillAmount = 0f;
    }

    public void ConsumeSkillGauge(int player)
    {
        if (player == 1) player1_currentSkillGauge = 0f;
        else player2_currentSkillGauge = 0f;
        if (player == 1 && player1_skillGauge_2 != null) player1_skillGauge_2.fillAmount = 0f;
        if (player == 1 && player1_skillGauge_4 != null) player1_skillGauge_4.fillAmount = 0f;
        if (player == 1 && player1_skillGauge_6 != null) player1_skillGauge_6.fillAmount = 0f;
        if (player == 1 && player1_skillGauge_8 != null) player1_skillGauge_8.fillAmount = 0f;
        if (player == 2 && player2_skillGauge_2 != null) player2_skillGauge_2.fillAmount = 0f;
        if (player == 2 && player2_skillGauge_4 != null) player2_skillGauge_4.fillAmount = 0f;
        if (player == 2 && player2_skillGauge_6 != null) player2_skillGauge_6.fillAmount = 0f;
        if (player == 2 && player2_skillGauge_8 != null) player2_skillGauge_8.fillAmount = 0f;
    }

    public void ConfigureSkill(int player, float maxGauge, int gaugeSlot)
    {
        if (player == 1)
        {
            player1_maxSkillGauge = maxGauge;
            player1_skill_2 = gaugeSlot == 2;
            player1_skill_4 = gaugeSlot == 4;
            player1_skill_6 = gaugeSlot == 6;
            player1_skill_8 = gaugeSlot == 8;
        }
        else
        {
            player2_maxSkillGauge = maxGauge;
            player2_skill_2 = gaugeSlot == 2;
            player2_skill_4 = gaugeSlot == 4;
            player2_skill_6 = gaugeSlot == 6;
            player2_skill_8 = gaugeSlot == 8;
        }
        ConsumeSkillGauge(player);
    }

    private void RefreshSkillReadyPresentation(int player)
    {
        Image gauge = GetConfiguredSkillGauge(player);
        SkillGaugeReadyVFX effect = player == 1 ? player1ReadyVfx : player2ReadyVfx;
        Image previousGauge = player == 1 ? player1ReadyGauge : player2ReadyGauge;

        if (previousGauge != gauge)
        {
            if (effect != null) effect.SetReady(false);
            effect = SkillGaugeReadyVFX.GetOrCreate(gauge);
            if (player == 1)
            {
                player1ReadyGauge = gauge;
                player1ReadyVfx = effect;
            }
            else
            {
                player2ReadyGauge = gauge;
                player2ReadyVfx = effect;
            }
        }

        float current = player == 1 ? player1_currentSkillGauge : player2_currentSkillGauge;
        float maximum = player == 1 ? player1_maxSkillGauge : player2_maxSkillGauge;
        if (effect != null) effect.SetReady(maximum > 0f && current >= maximum - 0.001f);
    }

    private Image GetConfiguredSkillGauge(int player)
    {
        if (player == 1)
        {
            if (player1_skill_2) return player1_skillGauge_2;
            if (player1_skill_4) return player1_skillGauge_4;
            if (player1_skill_6) return player1_skillGauge_6;
            if (player1_skill_8) return player1_skillGauge_8;
        }
        else
        {
            if (player2_skill_2) return player2_skillGauge_2;
            if (player2_skill_4) return player2_skillGauge_4;
            if (player2_skill_6) return player2_skillGauge_6;
            if (player2_skill_8) return player2_skillGauge_8;
        }
        return null;
    }

    #region player 1
    protected void Player1_BlockPlacement_IncreaseSkillGauge() //블록 1개 배치할 때마다 +0.4 (기존 +0.1의 4배)
    {
        Session?.RPC_UpdateGaugePlayer1(0.4f);
    }
    protected void Player1_OnSendGarbageLines_IncreaseSkillGauge(int numberOfRows) //쓰레기줄 보낼 때 줄당 +4 (기존 +1의 4배)
    {
        Session?.RPC_UpdateGaugePlayer1(4.0f * (float)numberOfRows);
    }
    protected void Player1_OnReceiveGarbageLines_IncreaseSkillGauge(int numberOfRows) //공격받은 줄당 +2 (기존 +0.5의 4배)
    {
        Session?.RPC_UpdateGaugePlayer1(2.0f * (float)numberOfRows);
    }
    protected void Player1_On2Over3Filled_IncreaseSkillGauge() // 2/3 채워지면
    {
        Session?.RPC_UpdateGaugePlayer1(player1_maxSkillGauge);
    }

    protected virtual void UpdateGaugePlayer1(float gauge)
    {
        if (player1_currentSkillGauge < player1_maxSkillGauge)
        {
            player1_currentSkillGauge += gauge;
            if (player1_currentSkillGauge > player1_maxSkillGauge) player1_currentSkillGauge = player1_maxSkillGauge;
        }

        if (player1_skill_4 && player1_skillGauge_4 != null)
        {
            player1_skillGauge_4.fillAmount = Mathf.Clamp01(player1_currentSkillGauge / player1_maxSkillGauge);
        }
        else if (player1_skill_6 && player1_skillGauge_6 != null)
        {
            player1_skillGauge_6.fillAmount = Mathf.Clamp01(player1_currentSkillGauge / player1_maxSkillGauge);
        }
        else if (player1_skill_8 && player1_skillGauge_8 != null)
        {
            player1_skillGauge_8.fillAmount = Mathf.Clamp01(player1_currentSkillGauge / player1_maxSkillGauge);
        }
        else if (player1_skill_2 && player1_skillGauge_2 != null)
        {
            player1_skillGauge_2.fillAmount = Mathf.Clamp01(player1_currentSkillGauge / player1_maxSkillGauge);
        }
    }

    #endregion

    #region player 2
    protected void Player2_BlockPlacement_IncreaseSkillGauge() //블록 1개 배치할 때마다 +0.4 (기존 +0.1의 4배)
    {
        Session?.RPC_UpdateGaugePlayer2(0.4f);
    }

    protected void Player2_OnSendGarbageLines_IncreaseSkillGauge(int numberOfRows) //쓰레기줄 보낼 때 줄당 +4 (기존 +1의 4배)
    {
        Session?.RPC_UpdateGaugePlayer2(4.0f * (float)numberOfRows);
    }

    protected void Player2_OnReceiveGarbageLines_IncreaseSkillGauge(int numberOfRows) //공격받은 줄당 +2 (기존 +0.5의 4배)
    {
        Session?.RPC_UpdateGaugePlayer2(2.0f * (float)numberOfRows);
    }

    protected void Player2_On2Over3Filled_IncreaseSkillGauge()
    {
        Session?.RPC_UpdateGaugePlayer2(player2_maxSkillGauge);
    }

    protected virtual void UpdateGaugePlayer2(float gauge)
    {
        if (player2_currentSkillGauge < player2_maxSkillGauge)
        {
            player2_currentSkillGauge += gauge;
            if (player2_currentSkillGauge > player2_maxSkillGauge) player2_currentSkillGauge = player2_maxSkillGauge;
        }


        if (player2_skill_4 && player2_skillGauge_4 != null)
        {
            player2_skillGauge_4.fillAmount = Mathf.Clamp01(player2_currentSkillGauge / player2_maxSkillGauge);
        }
        else if (player2_skill_6 && player2_skillGauge_6 != null)
        {
            player2_skillGauge_6.fillAmount = Mathf.Clamp01(player2_currentSkillGauge / player2_maxSkillGauge);
        }
        else if (player2_skill_8 && player2_skillGauge_8 != null)
        {
            player2_skillGauge_8.fillAmount = Mathf.Clamp01(player2_currentSkillGauge / player2_maxSkillGauge);
        }

        else if (player2_skill_2 && player2_skillGauge_2 != null)
        {
            player2_skillGauge_2.fillAmount = Mathf.Clamp01(player2_currentSkillGauge / player2_maxSkillGauge);
        }
    }

    #endregion
}
