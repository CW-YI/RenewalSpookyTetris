using EasyTransition;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PvPLineController : MonoBehaviour
{
    public GameObject garbageBlockPrefab;
    private Player1_GameComboManager player1_GameComboManager;
    private Player2_GameComboManager player2_GameComboManager;

    public int rowsToAddPlayer1 = 0;
    public int numberOfRowsLastSentByPlayer1 = 0;

    public int rowsToAddPlayer2 = 0;
    public int numberOfRowsLastSentByPlayer2 = 0;

    private int maxNumberOfRowsAtOnce = 7;
    private int max = 17;

    public float TrashGaugeValueForRows(int rows)
    {
        return Mathf.Clamp01((float)rows / max);
    }

    #region 이벤트 함수
    public delegate void GarbageLinesAddedToPlayer1(int numberOfLines);
    public static event GarbageLinesAddedToPlayer1 OnGarbageLinesAddedToPlayer1;

    public delegate void GarbageLinesAddedToPlayer2(int numberOfLines);
    public static event GarbageLinesAddedToPlayer2 OnGarbageLinesAddedToPlayer2;
    #endregion

    #region 라운드 승리 정보
    public static int P1_roundWon = 0;
    public static int P2_roundWon = 0;
    public static int MatchWinner { get; private set; }

    public static void ResetMatchScore()
    {
        P1_roundWon = 0;
        P2_roundWon = 0;
        MatchWinner = 0;
    }

    public GameObject roundWin;
    #endregion

    #region UI
    public Slider P1_trash_gauge;
    public Slider P2_trash_gauge;

    public GameObject resultScreen;
    public TransitionSettings transition;
    public GameObject player1Canvas;
    public GameObject player2Canvas;
    #endregion

    #region 승리 연출 변수
    private Vector3 targetPosition;
    private Vector3 maskTargetPosition;
    private Vector3 target1Position = new Vector3(9, 5, -10);
    private Vector3 target2Position = new Vector3(43, 5, -10);

    private float zoomspeed = 2.0f;
    private float duration = 2.0f;

    private float currentDistance;
    private Vector3 offset;
    public Camera zoomCamera;
    private float initialSize = 15f;
    private float targetSize = 5f;

    public Material circleMaskMaterial;
    private float maskInitialSize = 1.5f;
    private float maskFinalSize = 0.2f;
    public GameObject CircleWipe;

    public Animator[] Player1SDAnim;
    public Animator[] Player2SDAnim;
    public int player1Index = 0;
    public int player2Index = 0;
    #endregion

    bool isEnding = false;
    bool sessionSubscribed = false;
    SessionSync subscribedSession;
    int player1GarbageSequence;
    int player2GarbageSequence;

    // OnlineManager가 아직 씬에 없거나(Session이 아직 스폰되지 않은 경우) 대비한 안전한 접근자
    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;

    private void Awake()
    {

    }

    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F3)) AddTrashGaugeSegmentForDebug();
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void AddTrashGaugeSegmentForDebug()
    {
        if (LocalTwoPlayerMode.IsActive)
        {
            AddTrashGaugeSegmentForDebug(1);
            AddTrashGaugeSegmentForDebug(2);
        }
        else
        {
            AddTrashGaugeSegmentForDebug(OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient ? 1 : 2);
        }

        Debug.Log("[Developer] F3: local trash gauge +1.");
    }

    // "player"의 공격(트래시) 게이지를 1칸 채웁니다. rowsToAddPlayer1은 상대(Player2)가 보낸 물량이므로
    // Player1의 게이지를 채우려면 RPC_GarbageLinePlusFromPlayer2를 호출해야 합니다.
    private void AddTrashGaugeSegmentForDebug(int player)
    {
        if (Session != null)
        {
            if (player == 1) Session.RPC_GarbageLinePlusFromPlayer2(1);
            else Session.RPC_GarbageLinePlusFromPlayer1(1);
        }
        else
        {
            if (player == 1) HandleGarbageLinePlusFromPlayer2(1);
            else HandleGarbageLinePlusFromPlayer1(1);
        }
    }
#endif

    private void Start()
    {
        Initialize();
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnSessionAvailable += HandleSessionAvailable;
        StartCoroutine(SubscribeWhenSessionAvailable());
    }

    private void HandleSessionAvailable()
    {
        SessionSync session = Session;
        if (session == null || session == subscribedSession) return;
        SubscribeToSession(session);
    }

    private void SubscribeToSession(SessionSync session)
    {
        if (session == null || session == subscribedSession) return;
        UnsubscribeFromSession();
        subscribedSession = session;
        sessionSubscribed = true;
        session.OnGarbageLinePlusFromPlayer2 += HandleGarbageLinePlusFromPlayer2;
        session.OnGarbageLinePlusFromPlayer1 += HandleGarbageLinePlusFromPlayer1;
        session.OnPlayer1RowUp += HandlePlayer1RowUp;
        session.OnPlayer2RowUp += HandlePlayer2RowUp;
        session.OnPlayer1InputOnGrid += HandlePlayer1InputOnGrid;
        session.OnPlayer2InputOnGrid += HandlePlayer2InputOnGrid;
        session.OnP1UpdateTrashGauge += HandleP1UpdateTrashGauge;
        session.OnP2UpdateTrashGauge += HandleP2UpdateTrashGauge;
        session.OnShowResult += HandleShowResult;
    }

    private void UnsubscribeFromSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnGarbageLinePlusFromPlayer2 -= HandleGarbageLinePlusFromPlayer2;
        subscribedSession.OnGarbageLinePlusFromPlayer1 -= HandleGarbageLinePlusFromPlayer1;
        subscribedSession.OnPlayer1RowUp -= HandlePlayer1RowUp;
        subscribedSession.OnPlayer2RowUp -= HandlePlayer2RowUp;
        subscribedSession.OnPlayer1InputOnGrid -= HandlePlayer1InputOnGrid;
        subscribedSession.OnPlayer2InputOnGrid -= HandlePlayer2InputOnGrid;
        subscribedSession.OnP1UpdateTrashGauge -= HandleP1UpdateTrashGauge;
        subscribedSession.OnP2UpdateTrashGauge -= HandleP2UpdateTrashGauge;
        subscribedSession.OnShowResult -= HandleShowResult;
        subscribedSession = null;
        sessionSubscribed = false;
    }

    private IEnumerator SubscribeWhenSessionAvailable()
    {
        if (sessionSubscribed) yield break;
        while (Session == null) yield return null;
        if (sessionSubscribed) yield break;
        SubscribeToSession(Session);
        Debug.Log("[PvPLineController] SessionSync subscriptions are ready.");
    }

    private void OnEnable()
    {
        if (Session == null)
        {
            Debug.LogWarning("[PvPLineController] SessionSync가 아직 준비되지 않았습니다. OnlineManager/SessionSync 스폰 순서를 확인하세요.");
            return;
        }

        SubscribeToSession(Session);
    }

    private void OnDisable()
    {
        UnsubscribeFromSession();
    }

    private void OnDestroy()
    {
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnSessionAvailable -= HandleSessionAvailable;
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= Player2_AddGarbageLinesFromOpponent;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent -= Player1_AddGarbageLinesFromOpponent;

        Player1_TetrisBlock.OnSendGarbageLinesToOpponent -= P2_UpdateTrashGauge;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent -= P1_UpdateTrashGauge;

        Player1_TetrisBlock.OnAddToGridFunctionCalled -= Player1_CheckAndAddGarbageLines;
        Player2_TetrisBlock.OnAddToGridFunctionCalled -= Player2_CheckAndAddGarbageLines;

        Player1_TetrisBlock.OnGameOver -= ShowReuslt_P2Win;
        Player2_TetrisBlock.OnGameOver -= ShowResult_P1Win;
    }

    void Initialize()
    {
        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += Player2_AddGarbageLinesFromOpponent;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent += Player1_AddGarbageLinesFromOpponent;

        Player1_TetrisBlock.OnSendGarbageLinesToOpponent += P2_UpdateTrashGauge;
        Player2_TetrisBlock.OnSendGarbageLinesToOpponent += P1_UpdateTrashGauge;

        Player1_TetrisBlock.OnAddToGridFunctionCalled += Player1_CheckAndAddGarbageLines;
        Player2_TetrisBlock.OnAddToGridFunctionCalled += Player2_CheckAndAddGarbageLines;

        Player1_TetrisBlock.OnGameOver += ShowReuslt_P2Win;
        Player2_TetrisBlock.OnGameOver += ShowResult_P1Win;
    }

    public void ResetMatchValues()
    {
        rowsToAddPlayer1 = 0;
        rowsToAddPlayer2 = 0;
        numberOfRowsLastSentByPlayer1 = 0;
        numberOfRowsLastSentByPlayer2 = 0;
        player1GarbageSequence = 0;
        player2GarbageSequence = 0;
        ResetMatchScore();
        isEnding = false;
        if (P1_trash_gauge != null) P1_trash_gauge.value = 0f;
        if (P2_trash_gauge != null) P2_trash_gauge.value = 0f;
    }

    #region trash gauge logic

    void Player1_AddGarbageLinesFromOpponent(int rows, string player)
    {
        int totalRows = CalculateTotalRows(rows, Player2_TetrisBlock.comboCounter);
        Session?.RPC_GarbageLinePlusFromPlayer2(totalRows);
    }

    void Player2_AddGarbageLinesFromOpponent(int rows, string player)
    {
        int totalRows = CalculateTotalRows(rows, Player1_TetrisBlock.comboCounter);
        Session?.RPC_GarbageLinePlusFromPlayer1(totalRows);
    }

    int CalculateTotalRows(int rows, int combo)
    {
        int rowsToAdd = 0;
        switch (rows)
        {
            case 1: rowsToAdd += 0; break;
            case 2: rowsToAdd += 1; break;
            case 3: rowsToAdd += 2; break;
            case 4: rowsToAdd += 4; break;
        }

        switch (combo)
        {
            case 0: case 1: rowsToAdd += 0; break;
            case 2: case 3: rowsToAdd += 1; break;
            case 4: case 5: rowsToAdd += 2; break;
            case 6: case 7: rowsToAdd += 3; break;
            case 8: case 9: case 10: rowsToAdd += 4; break;
            default: rowsToAdd += 5; break;
        }

        return rowsToAdd;
    }

    void HandleGarbageLinePlusFromPlayer2(int rows)
    {
        if (rowsToAddPlayer1 + rows < max) rowsToAddPlayer1 += rows;
        else rowsToAddPlayer1 = max;

        P1_UpdateTrashGauge(rowsToAddPlayer1, " ");
    }

    void HandleGarbageLinePlusFromPlayer1(int rows)
    {
        if (rowsToAddPlayer2 + rows < max) rowsToAddPlayer2 += rows;
        else rowsToAddPlayer2 = max;

        P2_UpdateTrashGauge(rowsToAddPlayer2, " ");
    }

    void Player1_CheckAndAddGarbageLines()
    {
        if (OnlineManager.Instance == null || (!LocalTwoPlayerMode.IsActive && !OnlineManager.Instance.IsMasterClient)) return;
        ApplyPendingGarbageForPlayer(1);
    }
    void Player2_CheckAndAddGarbageLines()
    {
        if (OnlineManager.Instance == null || (!LocalTwoPlayerMode.IsActive && OnlineManager.Instance.IsMasterClient)) return;
        ApplyPendingGarbageForPlayer(2);
    }

    void HandlePlayer1RowUp(int rows)
    {
        for (int i = 0; i < rows; ++i)
        {
            for (int y = Player1_TetrisBlock.height; y >= Player1_TetrisBlock.bottomHeight; --y)
            {
                for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; ++x)
                {
                    if (Player1_TetrisBlock.grid_1[x, y] != null)
                    {
                        Player1_TetrisBlock.grid_1[x, y + 1] = Player1_TetrisBlock.grid_1[x, y];
                        Player1_TetrisBlock.grid_1[x, y].transform.position += new Vector3(0, 1, 0);
                        Player1_TetrisBlock.grid_1[x, y] = null;
                    }
                }
            }
        }
    }

    void HandlePlayer2RowUp(int rows)
    {
        for (int i = 0; i < rows; ++i)
        {
            for (int y = Player2_TetrisBlock.height; y >= Player2_TetrisBlock.bottomHeight; --y)
                for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; ++x)
                {
                    if (Player2_TetrisBlock.grid_2[x, y] != null)
                    {
                        Player2_TetrisBlock.grid_2[x, y + 1] = Player2_TetrisBlock.grid_2[x, y];
                        Player2_TetrisBlock.grid_2[x, y].transform.position += new Vector3(0, 1, 0);
                        Player2_TetrisBlock.grid_2[x, y] = null;
                    }
                }
        }
    }

    void SendGarbageRows(int player, int rows)
    {
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        for (int i = 0; i < rows; i++)
        {
            int emptyX = Random.Range(left, right + 1);
            ApplyGarbageRow(player, emptyX);
            Session?.RPC_GarbageRowAdded(player, emptyX);
        }
    }

    public void ApplyPendingGarbageForPlayer(int player)
    {
        int pending = player == 1 ? rowsToAddPlayer1 : rowsToAddPlayer2;
        if (pending <= 0) return;
        int rows = Mathf.Min(pending, maxNumberOfRowsAtOnce);
        SendGarbageRows(player, rows);
        if (player == 1) { rowsToAddPlayer1 -= rows; Session?.RPC_P1UpdateTrashGauge(rowsToAddPlayer1); OnGarbageLinesAddedToPlayer1?.Invoke(rows); }
        else { rowsToAddPlayer2 -= rows; Session?.RPC_P2UpdateTrashGauge(rowsToAddPlayer2); OnGarbageLinesAddedToPlayer2?.Invoke(rows); }
    }

    public void ApplyGarbageRow(int player, int emptyX)
    {
        if (player == 1) Player1_TetrisBlock.EnsureGridInitialized();
        else Player2_TetrisBlock.EnsureGridInitialized();
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        if (grid == null) return;
        for (int y = top - 1; y >= bottom; y--) for (int x = left; x <= right; x++) if (grid[x, y] != null) { grid[x, y + 1] = grid[x, y]; grid[x, y] = null; grid[x, y + 1].position += Vector3.up; }
        for (int x = left; x <= right; x++) if (x != emptyX) { GameObject block = Instantiate(garbageBlockPrefab, new Vector3(x, bottom, 0f), Quaternion.identity); grid[x, bottom] = block.transform; }
    }

    // 드라큘라 액티브 전용: 빈 칸 없이 완전히 채워진 쓰레기 줄을 생성한다.
    public void ApplyFullGarbageRow(int player)
    {
        if (player == 1) Player1_TetrisBlock.EnsureGridInitialized();
        else Player2_TetrisBlock.EnsureGridInitialized();
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        if (grid == null) return;
        for (int y = top - 1; y >= bottom; y--) for (int x = left; x <= right; x++) if (grid[x, y] != null) { grid[x, y + 1] = grid[x, y]; grid[x, y] = null; grid[x, y + 1].position += Vector3.up; }
        for (int x = left; x <= right; x++) { GameObject block = Instantiate(garbageBlockPrefab, new Vector3(x, bottom, 0f), Quaternion.identity); grid[x, bottom] = block.transform; }
    }

    void Player1_InsertGarbageLines(int rows)
    {
        int emptyXAxis = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width + 1);
        float randomChance;
        for (int y = Player1_TetrisBlock.bottomHeight; y < Player1_TetrisBlock.bottomHeight + rows; ++y)
        {
            randomChance = Random.Range(0f, 1f);

            if (randomChance > 0.7f) emptyXAxis = Random.Range(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width);

            for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; ++x)
            {
                if (x != emptyXAxis && OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
                {
                    Session?.RPC_Player1InputOnGrid(x, y);
                }
            }
        }
    }

    void HandlePlayer1InputOnGrid(int x, int y)
    {
        GameObject garbageBlock = Instantiate(garbageBlockPrefab, new Vector3(x, y, 0), Quaternion.identity);
        Player1_TetrisBlock.grid_1[x, y] = garbageBlock.transform;
    }

    void Player2_InsertGarbageLines(int rows)
    {
        int emptyXAxis = Random.Range(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width);
        float randomChance;

        for (int y = Player2_TetrisBlock.bottomHeight; y < Player2_TetrisBlock.bottomHeight + rows; ++y)
        {
            randomChance = Random.Range(0f, 1f);
            if (randomChance > 0.7f) emptyXAxis = Random.Range(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width);

            for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; ++x)
                if (x != emptyXAxis && OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
                    Session?.RPC_Player2InputOnGrid(x, y);
        }
    }

    void HandlePlayer2InputOnGrid(int x, int y)
    {
        GameObject garbageBlock = Instantiate(garbageBlockPrefab, new Vector3(x, y, 0), Quaternion.identity);
        Player2_TetrisBlock.grid_2[x, y] = garbageBlock.transform;
    }

    #endregion

    #region UI LOGIC

    public void ShowReuslt_P2Win()
    {
        Session?.RPC_ShowResult("P2");
    }
    public void ShowResult_P1Win()
    {
        Session?.RPC_ShowResult("P1");
    }

    void HandleShowResult(string player)
    {
        // 양쪽 게임오버가 같은 프레임에 들어와도 최초 결과만 확정한다.
        // 이전에는 각 결과가 자기 점수만 1로 설정해서 P1/P2 결과가 연속으로
        // 도착하면 1:1이 될 수 있었다.
        if (isEnding) return;
        isEnding = true;

        MatchWinner = player == "P1" ? 1 : 2;
        P1_roundWon = MatchWinner == 1 ? 1 : 0;
        P2_roundWon = MatchWinner == 2 ? 1 : 0;
        Debug.Log($"[PvPLineController] Match result finalized: winner=P{MatchWinner}, score={P1_roundWon}:{P2_roundWon}");

        player1Canvas.SetActive(false); player2Canvas.SetActive(false);
        ClearGameBoardVisuals();
        CircleWipe.SetActive(true);

        if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
        {
            // TODO: PhotonNetwork.DestroyAll()에 대응하는 Fusion API가 없습니다.
            // 라운드 종료 시 스폰된 네트워크 오브젝트(테트로미노 조각 등)를 정리하려면
            // 씬에 남아있는 NetworkObject들을 순회하며 Runner.Despawn()을 개별 호출해야 합니다.
            // 예시:
            // foreach (var no in FindObjectsByType<Fusion.NetworkObject>(FindObjectsSortMode.None))
            //     OnlineManager.Instance.Runner.Despawn(no);
            // 정리 대상(테트로미노 조각 vs 고정 배치 오브젝트)을 정확히 구분해서 구현해야 합니다.
        }

        StartCoroutine(ZoomInToObject());
    }

    void DeleteAllGarbageBlock()
    {
    }

    void ClearGameBoardVisuals()
    {
        FindAnyObjectByType<Mummy>()?.ClearSkillBlocks();
        FindAnyObjectByType<Player1_TetrominoSpawner>()?.ClearAllVisuals();
        FindAnyObjectByType<Player2_TetrominoSpawner>()?.ClearAllVisuals();
        foreach (Player1_TetrisBlock block in FindObjectsByType<Player1_TetrisBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { block.DestroyGhostPiece(); Destroy(block.gameObject); }
        foreach (Player2_TetrisBlock block in FindObjectsByType<Player2_TetrisBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { block.DestroyGhostPiece(); Destroy(block.gameObject); }
        ClearGrid(Player1_TetrisBlock.grid_1, Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.width, Player1_TetrisBlock.height);
        ClearGrid(Player2_TetrisBlock.grid_2, Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.width, Player2_TetrisBlock.height);
    }

    void ClearGrid(Transform[,] grid, int left, int right, int top)
    {
        if (grid == null) return;
        for (int x = left; x <= right; x++) for (int y = 0; y <= top; y++) if (grid[x, y] != null) { Destroy(grid[x, y].gameObject); grid[x, y] = null; }
    }

    IEnumerator ZoomInToObject()
    {
        isEnding = true;
        Vector3 initialPosition = zoomCamera.transform.position;
        if (P1_roundWon == 1)
        {
            targetPosition = target1Position;
            maskTargetPosition = new Vector3(target1Position.x, target1Position.y + 8, target1Position.z);

            Player1SDAnim[player1Index].SetTrigger("Win");
        }
        else
        {
            targetPosition = target2Position;
            maskTargetPosition = new Vector3(target2Position.x - 6, target2Position.y + 10, target2Position.z);
            Player2SDAnim[player2Index].SetTrigger("Win");
        }
        float elapsedTime = 0;

        zoomCamera.orthographicSize = initialSize;
        circleMaskMaterial.SetFloat("_Cutoff", maskInitialSize);
        circleMaskMaterial.SetVector("_Center", zoomCamera.WorldToViewportPoint(maskTargetPosition));

        while (elapsedTime < duration)
        {
            zoomCamera.transform.position = Vector3.Lerp(initialPosition, targetPosition, (elapsedTime / duration));
            zoomCamera.orthographicSize = Mathf.Lerp(initialSize, targetSize, (elapsedTime / duration));

            circleMaskMaterial.SetFloat("_Cutoff", Mathf.Lerp(maskInitialSize, maskFinalSize, (elapsedTime / duration)));

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        circleMaskMaterial.SetFloat("_Cutoff", maskFinalSize);
        zoomCamera.transform.position = targetPosition;
        zoomCamera.orthographicSize = targetSize;

        yield return new WaitForSeconds(3f);

        elapsedTime = 0;
        while (elapsedTime < 1f)
        {
            circleMaskMaterial.SetFloat("_Cutoff", Mathf.Lerp(maskFinalSize, 0f, elapsedTime / duration));

            elapsedTime += Time.deltaTime;
            yield return null;
        }
        circleMaskMaterial.SetFloat("_Cutoff", 0);
        CircleWipe.SetActive(false);
        LoadScreenTransition("OnlineTetris");
    }

    void LoadScreenTransition(string _sceneName)
    {
        resultScreen.SetActive(true);

        Player1_TetrisBlock P1_TetrisBlock = FindAnyObjectByType<Player1_TetrisBlock>();
        if (P1_TetrisBlock != null)
        {
            P1_TetrisBlock.enabled = false;
        }

        Player2_TetrisBlock P2_TetrisBlock = FindAnyObjectByType<Player2_TetrisBlock>();
        if (P2_TetrisBlock != null)
        {
            P2_TetrisBlock.enabled = false;
        }

        this.enabled = false;
    }

    void P1_UpdateTrashGauge(int rows, string player)
    {
        Session?.RPC_P1UpdateTrashGauge(rows);
    }

    void HandleP1UpdateTrashGauge(int rows)
    {
        rowsToAddPlayer1 = rows;
        P1_trash_gauge.value = Mathf.Clamp01((float)rowsToAddPlayer1 / max);
    }

    void P2_UpdateTrashGauge(int rows, string player)
    {
        Session?.RPC_P2UpdateTrashGauge(rows);
    }

    void HandleP2UpdateTrashGauge(int rows)
    {
        rowsToAddPlayer2 = rows;
        P2_trash_gauge.value = Mathf.Clamp01((float)rowsToAddPlayer2 / max);
    }
    #endregion
}
