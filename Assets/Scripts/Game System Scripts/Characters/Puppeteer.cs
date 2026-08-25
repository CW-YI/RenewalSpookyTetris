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
        session.OnPuppeteerActiveVisual += HandlePuppeteerActiveVisual;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnPuppeteerSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnPuppeteerSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnPuppeteerActiveVisual -= HandlePuppeteerActiveVisual;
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

        // 그리드 재배치 자체는 실제 조각 데이터를 쥐고 있는 이 클라이언트에서만 계산할 수 있어 로컬에서
        // 진행하지만, 결과는 NotifyLocked(-> RPC_TetrominoLockedCell)로, 연출은 RPC_Puppeteer_ActiveVisual로
        // 각각 상대에게 브로드캐스트되어 상대 화면에도 동일하게 반영/재생된다.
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
                // 그리드 재배치/줄삭제 자체는 NotifyLocked -> RPC_TetrominoLockedCell / RPC_TetrominoLineDeleted로
                // 이미 상대에게 동기화되지만, 실/마리오네트 막대 연출은 이 클라이언트에서만 재생되고 있었다.
                // 상대 화면에서도 같은 연출을 볼 수 있도록 소스/목적지 좌표를 브로드캐스트한다.
                Session?.RPC_Puppeteer_ActiveVisual(
                    1,
                    sourcePositions[0].x, sourcePositions[0].y,
                    sourcePositions[1].x, sourcePositions[1].y,
                    sourcePositions[2].x, sourcePositions[2].y,
                    sourcePositions[3].x, sourcePositions[3].y,
                    Mathf.RoundToInt(destinationPositions[0].x), Mathf.RoundToInt(destinationPositions[0].y),
                    Mathf.RoundToInt(destinationPositions[1].x), Mathf.RoundToInt(destinationPositions[1].y),
                    Mathf.RoundToInt(destinationPositions[2].x), Mathf.RoundToInt(destinationPositions[2].y),
                    Mathf.RoundToInt(destinationPositions[3].x), Mathf.RoundToInt(destinationPositions[3].y));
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
                // 그리드 재배치/줄삭제 자체는 NotifyLocked -> RPC_TetrominoLockedCell / RPC_TetrominoLineDeleted로
                // 이미 상대에게 동기화되지만, 실/마리오네트 막대 연출은 이 클라이언트에서만 재생되고 있었다.
                // 상대 화면에서도 같은 연출을 볼 수 있도록 소스/목적지 좌표를 브로드캐스트한다.
                Session?.RPC_Puppeteer_ActiveVisual(
                    2,
                    sourcePositions[0].x, sourcePositions[0].y,
                    sourcePositions[1].x, sourcePositions[1].y,
                    sourcePositions[2].x, sourcePositions[2].y,
                    sourcePositions[3].x, sourcePositions[3].y,
                    Mathf.RoundToInt(destinationPositions[0].x), Mathf.RoundToInt(destinationPositions[0].y),
                    Mathf.RoundToInt(destinationPositions[1].x), Mathf.RoundToInt(destinationPositions[1].y),
                    Mathf.RoundToInt(destinationPositions[2].x), Mathf.RoundToInt(destinationPositions[2].y),
                    Mathf.RoundToInt(destinationPositions[3].x), Mathf.RoundToInt(destinationPositions[3].y));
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

    // 실제로 조각을 쥐고 있던 클라이언트(방금 UseActive에서 이미 실물 블록으로 연출을 재생한 쪽)는
    // 다시 재생할 필요가 없으므로 건너뛰고, 그 결과를 구경하는 반대쪽 클라이언트에서만 고스트 전용으로
    // 같은 연출을 재생한다. 반대쪽엔 실제 블록 Transform이 없으므로(그리드 반영은 RPC_TetrominoLockedCell로
    // 뒤이어 별도 처리됨), 이동 중인 조각의 원격 미러(RemoteMirrorTransform)에서 스프라이트만 빌려 온다.
    void HandlePuppeteerActiveVisual(
        int player,
        float sx0, float sy0, float sx1, float sy1, float sx2, float sy2, float sx3, float sy3,
        int dx0, int dy0, int dx1, int dy1, int dx2, int dy2, int dx3, int dy3)
    {
        if (OnlineManager.Instance == null || LocalTwoPlayerMode.IsActive || OnlineManager.IsLocalTestMode) return;

        bool isOwner = player == 1 ? OnlineManager.Instance.IsMasterClient : !OnlineManager.Instance.IsMasterClient;
        if (isOwner) return;

        Animator animator = player == 1 ? animator_p1 : animator_p2;
        if (animator != null) animator.SetTrigger("Attack");

        TetrominoSpawner spawner = player == 1
            ? (TetrominoSpawner)FindAnyObjectByType<Player1_TetrominoSpawner>()
            : FindAnyObjectByType<Player2_TetrominoSpawner>();
        Transform mirror = player == 1
            ? ((Player1_TetrominoSpawner)spawner)?.RemoteMirrorTransform
            : ((Player2_TetrominoSpawner)spawner)?.RemoteMirrorTransform;

        Transform[] blocks = new Transform[4];
        if (mirror != null)
            for (int i = 0; i < 4 && i < mirror.childCount; i++) blocks[i] = mirror.GetChild(i);

        Vector3[] sourcePositions = { new Vector3(sx0, sy0, 0f), new Vector3(sx1, sy1, 0f), new Vector3(sx2, sy2, 0f), new Vector3(sx3, sy3, 0f) };
        Vector3[] destinationPositions = { new Vector3(dx0, dy0, 0f), new Vector3(dx1, dy1, 0f), new Vector3(dx2, dy2, 0f), new Vector3(dx3, dy3, 0f) };

        // 그리드 동기화(RPC_TetrominoLockedCell)로 실제 블록이 먼저 도착해도, 이 클라이언트의 마리오네트
        // 연출(아래 PlayActive)이 각 블록을 실제로 꿰매 넣는 시점까지는 숨겨 뒀다가 그때 보여준다.
        // 그래야 상대 화면에서도 캐스터 본인 화면과 동일하게 "실이 블록을 꽂는 순간"에 블록이 나타난다.
        spawner?.Puppeteer_ArmPendingReveal();
        skillVfx?.PlayActive(player, animator, blocks, sourcePositions, destinationPositions,
            onFinished: () => spawner?.Puppeteer_DisarmPendingReveal(),
            onBlockRevealed: index => spawner?.Puppeteer_RevealCell(index));
    }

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
