using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Puppeteer : MonoBehaviour
{
    // Start is called before the first frame update

    public GameCharacter gameCharacter;
    public StartGameMatch startGameMatch;
    public PvPLineController pvpLineController;

    public Animator animator_p1;
    public Animator animator_p2;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private bool initialized;
    private PuppeteerSkillVFX skillVfx;

    private void Awake()
    {
        skillVfx = GetComponent<PuppeteerSkillVFX>();
        if (skillVfx == null) skillVfx = gameObject.AddComponent<PuppeteerSkillVFX>();
    }

    void Start()
    {
        Player1_TetrisBlock.OnSpecialColorLineCleared += P1_CheckPassive;
        Player2_TetrisBlock.OnSpecialColorLineCleared += P2_CheckPassive;
    }

    private void OnDestroy()
    {
        Player1_TetrisBlock.OnSpecialColorLineCleared -= P1_CheckPassive;
        Player2_TetrisBlock.OnSpecialColorLineCleared -= P2_CheckPassive;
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
        session.OnPuppeteerSetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        session.OnPuppeteerSetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnPuppeteerSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnPuppeteerSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession = null;
    }

    void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        if (startGameMatch.gameStarted) PreparePassiveForIntro();
        if (!startGameMatch.gameStarted) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1))) UseActive(1);
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2))) UseActive(2);
        }
        else if (Input.GetKeyDown(KeyCode.A)) UseActive();
    }

    #region initalize
    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Puppeteer")) Session?.RPC_Puppeteer_SetBoolAsTrueP1();
            if (LocalTwoPlayerMode.IsCharacter(2, "Puppeteer")) Session?.RPC_Puppeteer_SetBoolAsTrueP2();
            return;
        }
        if (OnlineManager.LocalSelectedCharacterName != "Puppeteer") return;

        if (OnlineManager.Instance.IsMasterClient)
        {
            gameCharacter.player1_maxSkillGauge = 6f;
            gameCharacter.player1_skill_6 = true;
            Session?.RPC_Puppeteer_SetBoolAsTrueP1();
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            gameCharacter.player2_maxSkillGauge = 6.0f;
            gameCharacter.player2_skill_6 = true;
            Session?.RPC_Puppeteer_SetBoolAsTrueP2();
        }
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
    #endregion

    #region active
    void UseActive(int requestedPlayer = 0)
    {
        if (OnlineManager.Instance == null) return;
        if (LocalTwoPlayerMode.IsActive)
        {
            if (!LocalTwoPlayerMode.IsCharacter(requestedPlayer, "Puppeteer")) return;
        }
        else if (OnlineManager.LocalSelectedCharacterName != "Puppeteer") return;

        // 참고: 원본 코드에도 이 스킬은 네트워크 RPC 없이 로컬에서만 grid 배열을 재배치합니다.
        // (상대방 화면에는 반영되지 않는 원본의 동작을 그대로 유지했습니다.)
        if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 1 : OnlineManager.Instance.IsMasterClient) && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
        {
            int count = 0;
            Player1_TetrominoSpawner spawner = FindAnyObjectByType<Player1_TetrominoSpawner>();
            Player1_TetrisBlock tetrisBlock = spawner != null ? spawner.CurrentActiveBlock : null;
            if (tetrisBlock == null || tetrisBlock.transform.childCount < 4) return;
            if (!HasFourEmptyCells(Player1_TetrisBlock.grid_1, Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width, Player1_TetrisBlock.bottomHeight, Player1_TetrisBlock.height)) return;

            Transform block1, block2, block3, block4;
            block1 = tetrisBlock.gameObject.transform.GetChild(0);
            block2 = tetrisBlock.gameObject.transform.GetChild(1);
            block3 = tetrisBlock.gameObject.transform.GetChild(2);
            block4 = tetrisBlock.gameObject.transform.GetChild(3);

            Transform[] blocks = { block1, block2, block3, block4 };
            Vector3[] sourcePositions = { block1.position, block2.position, block3.position, block4.position };
            Vector3[] destinationPositions = new Vector3[4];

            tetrisBlock.gameObject.transform.DetachChildren();

            for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.height; ++y)
                for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; ++x)
                    if (Player1_TetrisBlock.grid_1[x, y] == null)
                        switch (count)
                        {
                            case 0: destinationPositions[0] = new Vector3(x, y, 0); block1.transform.position = destinationPositions[0]; Player1_TetrisBlock.grid_1[x, y] = block1; count++; break;
                            case 1: destinationPositions[1] = new Vector3(x, y, 0); block2.transform.position = destinationPositions[1]; Player1_TetrisBlock.grid_1[x, y] = block2; count++; break;
                            case 2: destinationPositions[2] = new Vector3(x, y, 0); block3.transform.position = destinationPositions[2]; Player1_TetrisBlock.grid_1[x, y] = block3; count++; break;
                            case 3: destinationPositions[3] = new Vector3(x, y, 0); block4.transform.position = destinationPositions[3]; Player1_TetrisBlock.grid_1[x, y] = block4; count++; break;
                        }

            if (count == 4)
            {
                animator_p1.SetTrigger("Attack");
                System.Func<IEnumerator> clearCompletedLines = Player1_TetrisBlock.ResolvePuppeteerCompletedLinesAnimated;
                // 스킬 연출이 끝나기 전에 다음 조각이 그리드에 미리 떨어지면 안 되므로, 연출이 진행
                // 중일 때는 DeleteBlock에서 바로 스폰하지 않고 연출이 완전히 끝난 뒤에 스폰한다.
                if (skillVfx != null) skillVfx.PlayActive(1, animator_p1, blocks, sourcePositions, destinationPositions, clearCompletedLines, () => spawner.NewTetromino());
                else { StartCoroutine(clearCompletedLines()); spawner.NewTetromino(); }
                spawner.NotifyLocked(
                    new[] { Mathf.RoundToInt(block1.position.x), Mathf.RoundToInt(block2.position.x), Mathf.RoundToInt(block3.position.x), Mathf.RoundToInt(block4.position.x) },
                    new[] { Mathf.RoundToInt(block1.position.y), Mathf.RoundToInt(block2.position.y), Mathf.RoundToInt(block3.position.y), Mathf.RoundToInt(block4.position.y) });
                gameCharacter.ConsumeSkillGauge(1);
                Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                tetrisBlock.DeleteBlock(false, false);
                Destroy(tetrisBlock.gameObject);
            }
        }
        else if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 2 : !OnlineManager.Instance.IsMasterClient) && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
        {
            int count = 0;
            Player2_TetrominoSpawner spawner = FindAnyObjectByType<Player2_TetrominoSpawner>();
            Player2_TetrisBlock tetrisBlock = spawner != null ? spawner.CurrentActiveBlock : null;
            if (tetrisBlock == null || tetrisBlock.transform.childCount < 4) return;
            if (!HasFourEmptyCells(Player2_TetrisBlock.grid_2, Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width, Player2_TetrisBlock.bottomHeight, Player2_TetrisBlock.height)) return;
            Transform block1, block2, block3, block4;
            block1 = tetrisBlock.gameObject.transform.GetChild(0);
            block2 = tetrisBlock.gameObject.transform.GetChild(1);
            block3 = tetrisBlock.gameObject.transform.GetChild(2);
            block4 = tetrisBlock.gameObject.transform.GetChild(3);

            Transform[] blocks = { block1, block2, block3, block4 };
            Vector3[] sourcePositions = { block1.position, block2.position, block3.position, block4.position };
            Vector3[] destinationPositions = new Vector3[4];

            tetrisBlock.gameObject.transform.DetachChildren();

            for (int y = Player2_TetrisBlock.bottomHeight; y < Player2_TetrisBlock.height; ++y)
                for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; ++x)
                    if (Player2_TetrisBlock.grid_2[x, y] == null)
                        switch (count)
                        {
                            case 0: destinationPositions[0] = new Vector3(x, y, 0); block1.transform.position = destinationPositions[0]; Player2_TetrisBlock.grid_2[x, y] = block1; count++; break;
                            case 1: destinationPositions[1] = new Vector3(x, y, 0); block2.transform.position = destinationPositions[1]; Player2_TetrisBlock.grid_2[x, y] = block2; count++; break;
                            case 2: destinationPositions[2] = new Vector3(x, y, 0); block3.transform.position = destinationPositions[2]; Player2_TetrisBlock.grid_2[x, y] = block3; count++; break;
                            case 3: destinationPositions[3] = new Vector3(x, y, 0); block4.transform.position = destinationPositions[3]; Player2_TetrisBlock.grid_2[x, y] = block4; count++; break;
                        }

            if (count == 4)
            {
                animator_p2.SetTrigger("Attack");
                System.Func<IEnumerator> clearCompletedLines = Player2_TetrisBlock.ResolvePuppeteerCompletedLinesAnimated;
                // 스킬 연출이 끝나기 전에 다음 조각이 그리드에 미리 떨어지면 안 되므로, 연출이 진행
                // 중일 때는 DeleteBlock에서 바로 스폰하지 않고 연출이 완전히 끝난 뒤에 스폰한다.
                if (skillVfx != null) skillVfx.PlayActive(2, animator_p2, blocks, sourcePositions, destinationPositions, clearCompletedLines, () => spawner.NewTetromino());
                else { StartCoroutine(clearCompletedLines()); spawner.NewTetromino(); }
                spawner.NotifyLocked(
                    new[] { Mathf.RoundToInt(block1.position.x), Mathf.RoundToInt(block2.position.x), Mathf.RoundToInt(block3.position.x), Mathf.RoundToInt(block4.position.x) },
                    new[] { Mathf.RoundToInt(block1.position.y), Mathf.RoundToInt(block2.position.y), Mathf.RoundToInt(block3.position.y), Mathf.RoundToInt(block4.position.y) });
                gameCharacter.ConsumeSkillGauge(2);
                Player2_TetrisBlock.numberOfActiveSkillUsed += 1;
                tetrisBlock.DeleteBlock(false, false);
                Destroy(tetrisBlock.gameObject);
            }
        }
    }
    #endregion

    private bool HasFourEmptyCells(Transform[,] grid, int left, int right, int bottom, int top)
    {
        if (grid == null) return false;
        int empty = 0;
        for (int y = bottom; y < top; y++)
            for (int x = left; x <= right; x++)
                if (grid[x, y] == null && ++empty >= 4) return true;
        return false;
    }

    #region passive

    void P1_CheckPassive(int row)
    {
        if (OnlineManager.Instance != null && (LocalTwoPlayerMode.IsActive || OnlineManager.Instance.IsMasterClient) && LocalTwoPlayerMode.IsCharacter(1, "Puppeteer"))
        {
            skillVfx?.PlayPassive(1, row, animator_p1);
            Session?.RPC_GarbageLinePlusFromPlayer1(1);
        }
    }

    void P2_CheckPassive(int row)
    {
        if (OnlineManager.Instance != null && (LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient) && LocalTwoPlayerMode.IsCharacter(2, "Puppeteer"))
        {
            skillVfx?.PlayPassive(2, row, animator_p2);
            Session?.RPC_GarbageLinePlusFromPlayer2(1);
        }
    }
    #endregion
}
