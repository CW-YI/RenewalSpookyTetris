using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Mummy : MonoBehaviour
{
    public static Mummy Instance { get; private set; }

    public GameObject unremoveable_Block;

    public GameCharacter gameCharacter;
    public StartGameMatch startGameMatch;

    public Animator animator_p1;
    public Animator animator_p2;

    int P1_original_left = 9;
    int P1_original_width = 18;
    int P1_original_bottom = 3;

    int P2_original_left = 32;
    int P2_original_width = 41;
    int P2_original_bottom = 3;
    bool hasInitialized;
    private readonly List<GameObject> spawnedSkillBlocks = new List<GameObject>();
    private MummySkillVFX skillVfx;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private CharacterSkillPresentation Presentation => CharacterSkillPresentation.GetOrCreate(gameCharacter);

    private void Awake()
    {
        Instance = this;
        skillVfx = GetComponent<MummySkillVFX>();
        if (skillVfx == null) skillVfx = gameObject.AddComponent<MummySkillVFX>();
    }

    private void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        // 원본 코드 그대로 보존: gameStarted가 true인 동안 매 프레임 Initialize()가 호출됩니다.
        // 원본에는 재실행을 막는 가드(hasInit 등)가 없어서, Mummy를 선택한 클라이언트에서는
        // BlockGrid RPC가 매 프레임 다시 브로드캐스트되어 unremoveable_Block이 계속 추가로 생성될 수 있습니다.
        // 이는 원본 PUN2 코드에도 이미 존재하던 동작이라 그대로 유지했습니다 (버그로 보이면 별도로 알려주세요).
        if (startGameMatch.gameStarted) PreparePassiveForIntro();
        if (startGameMatch.gameStarted) Trigger_MummyActive();
    }


    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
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
        session.OnMummySetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        session.OnMummySetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
        session.OnMummyBlockGrid += HandleBlockGrid;
        session.OnMummyActiveAbilityRequested += HandleMummyActiveAbilityRequested;
        session.OnMummyCaptureBlock += HandleMummyCaptureBlock;
        session.OnMummyDecorateInstalled += HandleMummyDecorateInstalled;
        session.OnMummyActiveWarning += HandleMummyActiveWarning;
        session.OnMummyActiveExpired += HandleMummyActiveExpired;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnMummySetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnMummySetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnMummyBlockGrid -= HandleBlockGrid;
        subscribedSession.OnMummyActiveAbilityRequested -= HandleMummyActiveAbilityRequested;
        subscribedSession.OnMummyCaptureBlock -= HandleMummyCaptureBlock;
        subscribedSession.OnMummyDecorateInstalled -= HandleMummyDecorateInstalled;
        subscribedSession.OnMummyActiveWarning -= HandleMummyActiveWarning;
        subscribedSession.OnMummyActiveExpired -= HandleMummyActiveExpired;
        subscribedSession = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        //if (scene.name == "OnlineTetris") Initialize();
    }

    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;

        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Mummy"))
            {
                Session?.RPC_Mummy_BlockGrid(1);
                Session?.RPC_Mummy_SetBoolAsTrueP1();
            }
            if (LocalTwoPlayerMode.IsCharacter(2, "Mummy"))
            {
                Session?.RPC_Mummy_BlockGrid(2);
                Session?.RPC_Mummy_SetBoolAsTrueP2();
            }
            hasInitialized = true;
            return;
        }

        if (OnlineManager.LocalSelectedCharacterName != "Mummy")
        {
            hasInitialized = true;
            return;
        }

        if (OnlineManager.Instance.IsMasterClient)
        {
            Session?.RPC_Mummy_BlockGrid(1);
            gameCharacter.player1_maxSkillGauge = 4.0f;
            Player1_TetrisBlock.leftMostXAxis = 10;
            Player1_TetrisBlock.width = 17;
            Player1_TetrisBlock.bottomHeight = 7;

            gameCharacter.player1_skill_4 = true;
            Session?.RPC_Mummy_SetBoolAsTrueP1();
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            Session?.RPC_Mummy_BlockGrid(2);
            gameCharacter.player2_maxSkillGauge = 4.0f;
            Player2_TetrisBlock.leftMostXAxis = 33;
            Player2_TetrisBlock.width = 40;
            Player2_TetrisBlock.bottomHeight = 7;

            gameCharacter.player2_skill_4 = true;
            Session?.RPC_Mummy_SetBoolAsTrueP2();
        }
        hasInitialized = true;
    }

    // 참고: 원본의 Uninit()은 어디서도 호출되지 않는 죽은 코드였기 때문에 이관 과정에서 제외했습니다.

    public void PreparePassiveForIntro()
    {
        if (!hasInitialized) Initialize();
    }

    void HandleSetBoolAsTrueP1()
    {
        Player1_TetrisBlock.leftMostXAxis = 10;
        Player1_TetrisBlock.width = 17;
        Player1_TetrisBlock.bottomHeight = 7;
        gameCharacter.ConfigureSkill(1, 4f, 4);
        Player1_TetrisBlock.highestHeight = Player1_TetrisBlock.bottomHeight;
    }
    void HandleSetBoolAsTrueP2()
    {
        Player2_TetrisBlock.leftMostXAxis = 33;
        Player2_TetrisBlock.width = 40;
        Player2_TetrisBlock.bottomHeight = 7;
        gameCharacter.ConfigureSkill(2, 4f, 4);
        Player2_TetrisBlock.highestHeight = Player2_TetrisBlock.bottomHeight;
    }

    void HandleBlockGrid(int player)
    {
        Presentation?.PlayMummyPassive(player, player == 1 ? animator_p1 : animator_p2);
        if (player == 1)
        {
            for (int y = P1_original_bottom; y < Player1_TetrisBlock.height; ++y)
            {
                if (y >= P1_original_bottom + 4)
                {
                    SpawnMummyBlock(new Vector3(P1_original_left, y, 0f));
                    SpawnMummyBlock(new Vector3(P1_original_width, y, 0f));
                }
            }

            for (int y = P1_original_bottom; y < P1_original_bottom + 4; ++y)
            {
                for (int x = P1_original_left; x <= P1_original_width; ++x)
                {
                    SpawnMummyBlock(new Vector3(x, y, 0f));
                }
            }
        }
        else if (player == 2)
        {
            for (int y = P2_original_bottom; y < Player2_TetrisBlock.height; ++y)
            {
                if (y >= P2_original_bottom + 4)
                {
                    SpawnMummyBlock(new Vector3(P2_original_left, y, 0f));
                    SpawnMummyBlock(new Vector3(P2_original_width, y, 0f));
                }
            }

            for (int y = P2_original_bottom; y < P2_original_bottom + 4; ++y)
            {
                for (int x = P2_original_left; x <= P2_original_width; ++x)
                {
                    SpawnMummyBlock(new Vector3(x, y, 0f));
                }
            }
        }
    }

    private void Trigger_MummyActive()
    {
        if (OnlineManager.Instance == null) return;

        if (LocalTwoPlayerMode.IsActive)
        {
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1)) && LocalTwoPlayerMode.IsCharacter(1, "Mummy") && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
            {
                Session?.RPC_Mummy_ActiveAbilityRequested(1);
            }
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2)) && LocalTwoPlayerMode.IsCharacter(2, "Mummy") && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
            {
                Session?.RPC_Mummy_ActiveAbilityRequested(2);
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.A))
        {
            if (OnlineManager.Instance.IsMasterClient && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Mummy")
                {
                    Session?.RPC_Mummy_ActiveAbilityRequested(1);
                }
            }
            else if (!OnlineManager.Instance.IsMasterClient && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Mummy")
                {
                    Session?.RPC_Mummy_ActiveAbilityRequested(2);
                }
            }
        }
    }

    void HandleMummyActiveAbilityRequested(int player)
    {
        if (!LocalTwoPlayerMode.IsActive)
        {
            if (player == 1 && !OnlineManager.Instance.IsMasterClient) return;
            if (player == 2 && OnlineManager.Instance.IsMasterClient) return;
        }
        Mummy_ActiveAbility(player);
    }

    private void Mummy_ActiveAbility(int requestedPlayer)
    {
        if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 1 : OnlineManager.Instance.IsMasterClient) && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Mummy"))
            {
                Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                gameCharacter.player1_currentSkillGauge = 0f;

                if (gameCharacter.player1_skill_4) gameCharacter.player1_skillGauge_4.fillAmount = 0;
                else if (gameCharacter.player1_skill_6) gameCharacter.player1_skillGauge_6.fillAmount = 0;

                Session?.RPC_Mummy_CaptureBlock(1, 2);
            }
        }
        else if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 2 : !OnlineManager.Instance.IsMasterClient) && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
        {
            if (LocalTwoPlayerMode.IsCharacter(2, "Mummy"))
            {
                Player2_TetrisBlock.numberOfActiveSkillUsed += 1;

                gameCharacter.player2_currentSkillGauge = 0f;

                if (gameCharacter.player2_skill_4) gameCharacter.player2_skillGauge_4.fillAmount = 0f;
                else if (gameCharacter.player2_skill_6) gameCharacter.player2_skillGauge_6.fillAmount = 0f;

                Session?.RPC_Mummy_CaptureBlock(2, 1);
            }
        }
    }

    void HandleMummyCaptureBlock(int attacker, int target)
    {
        StartCoroutine(MummyCaptureRoutine(attacker, target));
    }

    private IEnumerator MummyCaptureRoutine(int attacker, int target)
    {
        // Local test drives both boards in this process. Treating Player2 as a remote
        // board here makes us look for RemoteMirrorTransform, which is never created
        // in GameMode.Single, so the skill consumes its gauge and then exits.
        bool ownTarget = LocalTwoPlayerMode.IsActive
            || OnlineManager.IsLocalTestMode
            || (target == 1 ? OnlineManager.Instance.IsMasterClient : !OnlineManager.Instance.IsMasterClient);
        Animator attackerAnimator = attacker == 1 ? animator_p1 : animator_p2;

        Transform pieceRoot = null;
        Player1_TetrominoSpawner spawner1 = null;
        Player1_TetrisBlock lockedBlock1 = null;
        Player2_TetrominoSpawner spawner2 = null;
        Player2_TetrisBlock lockedBlock2 = null;

        // A piece can be disabled for one frame while it locks and the next one is
        // promoted from the preview queue. Give that hand-off a short grace period
        // instead of silently losing an already-paid skill activation.
        const float acquireTimeout = 0.5f;
        float acquireElapsed = 0f;
        while (pieceRoot == null && acquireElapsed < acquireTimeout)
        {
            if (target == 1)
            {
                if (spawner1 == null) spawner1 = FindAnyObjectByType<Player1_TetrominoSpawner>();
                if (spawner1 != null)
                {
                    if (ownTarget)
                    {
                        lockedBlock1 = spawner1.CurrentActiveBlock;
                        pieceRoot = lockedBlock1 != null ? lockedBlock1.transform : null;
                    }
                    else pieceRoot = spawner1.RemoteMirrorTransform;
                }
            }
            else
            {
                if (spawner2 == null) spawner2 = FindAnyObjectByType<Player2_TetrominoSpawner>();
                if (spawner2 != null)
                {
                    if (ownTarget)
                    {
                        lockedBlock2 = spawner2.CurrentActiveBlock;
                        pieceRoot = lockedBlock2 != null ? lockedBlock2.transform : null;
                    }
                    else pieceRoot = spawner2.RemoteMirrorTransform;
                }
            }

            if (pieceRoot != null) break;
            acquireElapsed += Time.deltaTime;
            yield return null;
        }

        if (pieceRoot == null)
        {
            Debug.LogWarning($"[Mummy] Active skill could not find Player{target}'s active piece.");
            yield break;
        }

        // Stop movement only after a valid target has actually been acquired.
        if (ownTarget)
        {
            if (lockedBlock1 != null)
            {
                lockedBlock1.enabled = false;
                lockedBlock1.DestroyGhostPiece();
            }
            if (lockedBlock2 != null)
            {
                lockedBlock2.enabled = false;
                lockedBlock2.DestroyGhostPiece();
            }
        }

        if (skillVfx != null)
            yield return skillVfx.PlayComicIntro(target);

        yield return Presentation?.PlayMummyCapture(attacker, target, pieceRoot, attackerAnimator);

        if (skillVfx != null)
        {
            yield return skillVfx.PlayEnsnare(
                target,
                pieceRoot,
                Presentation?.PlayMummyCapturePulse(pieceRoot),
                () => DecorateCapturedPiece(pieceRoot));
        }
        else
        {
            yield return Presentation?.PlayMummyCapturePulse(pieceRoot);
            DecorateCapturedPiece(pieceRoot);
        }

        if (!ownTarget)
        {
            Presentation?.PlayMummyLockImpact(target, pieceRoot != null ? pieceRoot.position : Vector3.zero);
            yield break;
        }

        yield return new WaitForSeconds(0.1f); // 붕대가 다 감긴 뒤 잠시 정지했다가 옮겨가는 여유

        if (target == 1) yield return LockCapturedPiece_Player1(spawner1, lockedBlock1);
        else yield return LockCapturedPiece_Player2(spawner2, lockedBlock2);
    }

    private void DecorateCapturedPiece(Transform pieceRoot)
    {
        if (pieceRoot == null) return;
        int cellCount = Mathf.Min(4, pieceRoot.childCount);
        for (int i = 0; i < cellCount; i++)
        {
            Transform cell = pieceRoot.GetChild(i);
            if (cell != null) Presentation?.DecorateMummyBlock(cell.gameObject, false);
        }
    }

    private IEnumerator LockCapturedPiece_Player1(Player1_TetrominoSpawner spawner, Player1_TetrisBlock tetrisBlock)
    {
        if (spawner == null || tetrisBlock == null || tetrisBlock.transform.childCount < 4) yield break;

        Transform[] cells = new Transform[4];
        int[] x = new int[4]; int[] y = new int[4];
        for (int i = 0; i < 4; i++)
        {
            cells[i] = tetrisBlock.transform.GetChild(i);
            x[i] = Mathf.RoundToInt(cells[i].position.x);
            y[i] = Mathf.RoundToInt(cells[i].position.y);
        }
        int targetBottomY1 = Mathf.Clamp(Player1_TetrisBlock.highestHeight + 3, 0, Player1_TetrisBlock.height);
        ResolveCapturedTarget(x, y, Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width, targetBottomY1, Player1_TetrisBlock.height, Player1_TetrisBlock.grid_1);

        tetrisBlock.gameObject.transform.DetachChildren();
        yield return CarryCellsToTarget(cells, x, y);

        Vector3 lockCenter = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            Player1_TetrisBlock.grid_1[x[i], y[i]] = cells[i];
            Presentation?.DecorateMummyBlock(cells[i].gameObject, false);
            lockCenter += cells[i].position;
        }
        lockCenter /= 4f;
        // 갱신 안 하면 다음 캡처가 이 블록들과 겹치는 자리를 목표로 잡을 수 있다
        // (겹치면 grid 참조가 덮어써져서, 먼저 설치된 블록의 만료 좌표가 나중에 설치된 블록을 지워버림).
        Player1_TetrisBlock.highestHeight = tetrisBlock.GetHighestY();

        spawner.NotifyLocked(x, y);
        // 붕대 장식은 이 클라이언트(피해자)에만 반영돼 있으므로, 방금 잠긴 4칸 좌표를 알려서
        // 상대(공격자)와 구경꾼 클라이언트도 같은 칸을 장식하도록 브로드캐스트한다.
        Session?.RPC_Mummy_DecorateInstalled(1, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        tetrisBlock.DeleteBlock(false);
        Destroy(tetrisBlock.gameObject);
        Presentation?.PlayMummyLockImpact(1, lockCenter);

        yield return WaitForTurns(1, ExpireTurnCount - 1);
        RefreshTrackedCoordinates(Player1_TetrisBlock.grid_1, cells, x, y);
        if (Session != null) Session.RPC_Mummy_ActiveWarning(1, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        else HandleMummyActiveWarning(1, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);

        yield return WaitForTurns(1, 1);
        RefreshTrackedCoordinates(Player1_TetrisBlock.grid_1, cells, x, y);
        if (Session != null) Session.RPC_Mummy_ActiveExpired(1, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        else HandleMummyActiveExpired(1, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
    }

    private IEnumerator LockCapturedPiece_Player2(Player2_TetrominoSpawner spawner, Player2_TetrisBlock tetrisBlock)
    {
        if (spawner == null || tetrisBlock == null || tetrisBlock.transform.childCount < 4) yield break;

        Transform[] cells = new Transform[4];
        int[] x = new int[4]; int[] y = new int[4];
        for (int i = 0; i < 4; i++)
        {
            cells[i] = tetrisBlock.transform.GetChild(i);
            x[i] = Mathf.RoundToInt(cells[i].position.x);
            y[i] = Mathf.RoundToInt(cells[i].position.y);
        }
        int targetBottomY2 = Mathf.Clamp(Player2_TetrisBlock.highestHeight + 3, 0, Player2_TetrisBlock.height);
        ResolveCapturedTarget(x, y, Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width, targetBottomY2, Player2_TetrisBlock.height, Player2_TetrisBlock.grid_2);

        tetrisBlock.gameObject.transform.DetachChildren();
        yield return CarryCellsToTarget(cells, x, y);

        Vector3 lockCenter = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            Player2_TetrisBlock.grid_2[x[i], y[i]] = cells[i];
            Presentation?.DecorateMummyBlock(cells[i].gameObject, false);
            lockCenter += cells[i].position;
        }
        lockCenter /= 4f;
        Player2_TetrisBlock.highestHeight = tetrisBlock.GetHighestY();

        spawner.NotifyLocked(x, y);
        Session?.RPC_Mummy_DecorateInstalled(2, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        tetrisBlock.DeleteBlock(false);
        Destroy(tetrisBlock.gameObject);
        Presentation?.PlayMummyLockImpact(2, lockCenter);

        yield return WaitForTurns(2, ExpireTurnCount - 1);
        RefreshTrackedCoordinates(Player2_TetrisBlock.grid_2, cells, x, y);
        if (Session != null) Session.RPC_Mummy_ActiveWarning(2, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        else HandleMummyActiveWarning(2, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);

        yield return WaitForTurns(2, 1);
        RefreshTrackedCoordinates(Player2_TetrisBlock.grid_2, cells, x, y);
        if (Session != null) Session.RPC_Mummy_ActiveExpired(2, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
        else HandleMummyActiveExpired(2, x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);
    }

    private const int ExpireTurnCount = 3;

    void HandleMummyActiveWarning(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        Transform[,] grid = target == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        if (grid == null) return;

        skillVfx?.PlayExpiryWarning(new[]
        {
            GetGridCell(grid, x0, y0),
            GetGridCell(grid, x1, y1),
            GetGridCell(grid, x2, y2),
            GetGridCell(grid, x3, y3)
        });
    }

    void HandleMummyActiveExpired(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        Transform[,] grid = target == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        RemoveExpiredCell(grid, x0, y0);
        RemoveExpiredCell(grid, x1, y1);
        RemoveExpiredCell(grid, x2, y2);
        RemoveExpiredCell(grid, x3, y3);
    }

    private static void RemoveExpiredCell(Transform[,] grid, int x, int y)
    {
        if (!IsInsideGrid(grid, x, y) || grid[x, y] == null) return;
        Destroy(grid[x, y].gameObject);
        grid[x, y] = null;
    }

    private static void RefreshTrackedCoordinates(Transform[,] grid, Transform[] cells, int[] x, int[] y)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            x[i] = -1;
            y[i] = -1;

            Transform cell = cells[i];
            if (cell == null || grid == null) continue;

            int currentX = Mathf.RoundToInt(cell.position.x);
            int currentY = Mathf.RoundToInt(cell.position.y);
            if (IsInsideGrid(grid, currentX, currentY) && grid[currentX, currentY] == cell)
            {
                x[i] = currentX;
                y[i] = currentY;
                continue;
            }

            for (int gridX = 0; gridX < grid.GetLength(0); gridX++)
            {
                for (int gridY = 0; gridY < grid.GetLength(1); gridY++)
                {
                    if (grid[gridX, gridY] != cell) continue;
                    x[i] = gridX;
                    y[i] = gridY;
                    break;
                }

                if (x[i] >= 0) break;
            }
        }
    }

    private static bool IsInsideGrid(Transform[,] grid, int x, int y)
    {
        return grid != null && x >= 0 && x < grid.GetLength(0) && y >= 0 && y < grid.GetLength(1);
    }

    private static Transform GetGridCell(Transform[,] grid, int x, int y)
    {
        return IsInsideGrid(grid, x, y) ? grid[x, y] : null;
    }

    void HandleMummyDecorateInstalled(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3)
    {
        Transform[,] grid = target == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        DecorateInstalledCell(grid, x0, y0);
        DecorateInstalledCell(grid, x1, y1);
        DecorateInstalledCell(grid, x2, y2);
        DecorateInstalledCell(grid, x3, y3);
    }

    private void DecorateInstalledCell(Transform[,] grid, int x, int y)
    {
        if (!IsInsideGrid(grid, x, y) || grid[x, y] == null) return;
        Presentation?.DecorateMummyBlock(grid[x, y].gameObject, false);
    }

    // 대상 플레이어가 블록을 turns번 더 내려놓을 때까지("N턴") 기다린다.
    private static IEnumerator WaitForTurns(int player, int turns)
    {
        int remaining = turns;
        void OnLocked() => remaining--;

        if (player == 1) Player1_TetrisBlock.OnAddToGridFunctionCalled += OnLocked;
        else Player2_TetrisBlock.OnAddToGridFunctionCalled += OnLocked;

        while (remaining > 0) yield return null;

        if (player == 1) Player1_TetrisBlock.OnAddToGridFunctionCalled -= OnLocked;
        else Player2_TetrisBlock.OnAddToGridFunctionCalled -= OnLocked;
    }

    // 얼어붙은 자리에서 목표 위치까지 붕대 감긴 조각 전체를 하나의 덩어리로 들어 옮긴다
    // (기존엔 순간이동하듯 바로 배치돼서 너무 급해 보였음).
    private static IEnumerator CarryCellsToTarget(Transform[] cells, int[] x, int[] y)
    {
        Vector3[] startPositions = new Vector3[4];
        Vector3[] originalScales = new Vector3[4];
        Vector3 startCenter = Vector3.zero;
        Vector3 endCenter = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            startPositions[i] = cells[i].position;
            originalScales[i] = cells[i].localScale;
            startCenter += startPositions[i];
            endCenter += new Vector3(x[i], y[i], 0f);
        }
        startCenter /= 4f;
        endCenter /= 4f;

        Vector3 control = (startCenter + endCenter) * 0.5f + Vector3.up * (Mathf.Max(2.5f, (endCenter - startCenter).magnitude * 0.5f));

        float elapsed = 0f;
        const float carryDuration = 0.4f;
        while (elapsed < carryDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / carryDuration);
            float eased = t * t * (3f - 2f * t);
            float inverse = 1f - eased;
            Vector3 centerOffset = inverse * inverse * startCenter + 2f * inverse * eased * control + eased * eased * endCenter - startCenter;
            float wobble = Mathf.Sin(eased * Mathf.PI) * 0.06f;
            for (int i = 0; i < 4; i++)
            {
                if (cells[i] == null) continue;
                cells[i].position = startPositions[i] + centerOffset;
                cells[i].localScale = originalScales[i] * (1f + wobble);
            }
            yield return null;
        }

        for (int i = 0; i < 4; i++)
        {
            if (cells[i] == null) continue;
            cells[i].position = new Vector3(x[i], y[i], 0f);
            cells[i].localScale = originalScales[i];
        }
    }

    private static void ResolveCapturedTarget(int[] x, int[] y, int left, int right, int targetBottomY, int maxY, Transform[,] grid)
    {
        int minX = x[0], maxX = x[0], minY = y[0], maxYInShape = y[0];
        for (int i = 1; i < 4; i++)
        {
            if (x[i] < minX) minX = x[i];
            if (x[i] > maxX) maxX = x[i];
            if (y[i] < minY) minY = y[i];
            if (y[i] > maxYInShape) maxYInShape = y[i];
        }

        int shapeWidth = maxX - minX + 1;
        int shapeHeight = maxYInShape - minY;
        int newMinX = Mathf.Clamp(left + ((right - left + 1) - shapeWidth) / 2, left, Mathf.Max(left, right - shapeWidth + 1));
        int deltaX = newMinX - minX;
        int deltaY = targetBottomY - minY;
        int maxDeltaY = maxY - shapeHeight - minY;

        // 이미 설치돼 있는 다른 방해블록과 겹치지 않을 때까지 한 칸씩 위로 올려본다.
        // (겹치면 grid 참조가 서로 덮어써져서 나중에 한쪽이 만료될 때 다른 쪽까지 같이 지워짐)
        while (deltaY < maxDeltaY)
        {
            bool blocked = false;
            for (int i = 0; i < 4; i++)
            {
                int fx = x[i] + deltaX, fy = y[i] + deltaY;
                if (grid[fx, fy] != null) { blocked = true; break; }
            }
            if (!blocked) break;
            deltaY++;
        }
        deltaY = Mathf.Min(deltaY, maxDeltaY);

        for (int i = 0; i < 4; i++) { x[i] += deltaX; y[i] += deltaY; }
    }

    private GameObject SpawnMummyBlock(Vector3 position)
    {
        GameObject block = Instantiate(unremoveable_Block, position, Quaternion.identity);
        spawnedSkillBlocks.Add(block);
        Vector3 targetScale = block.transform.localScale;
        block.transform.localScale = Vector3.zero;
        float delay = Mathf.Clamp((position.y - P1_original_bottom) * 0.045f, 0f, 0.9f);
        StartCoroutine(RevealSpawnedBlock(block.transform, targetScale, delay));
        return block;
    }

    private IEnumerator RevealSpawnedBlock(Transform block, Vector3 targetScale, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        const float duration = 0.24f;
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

    public void ClearSkillBlocks()
    {
        foreach (GameObject block in spawnedSkillBlocks)
            if (block != null) Destroy(block);
        spawnedSkillBlocks.Clear();
    }
}
