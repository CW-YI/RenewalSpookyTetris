using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player1_TetrominoSpawner : TetrominoSpawner
{
    public GameObject[] Tetrominoes;
    public GameObject nextTetrominoLocation_1;
    public GameObject nextTetrominoLocation_2;
    public GameObject nextTetrominoLocation_3;
    public GameObject nextTetrominoLocation_4;
    public GameObject holdTetrominoLocation;

    #region Hold Variables
    private GameObject currentTetromino;
    private List<GameObject> nextTetrominoes = new List<GameObject>();
    private List<int> nextTetrominoIndices = new List<int>();
    private GameObject holdTetromino = null;
    private GameObject tempTetromino = null;
    #endregion

    public GameObject CurrentTetromino => currentTetromino;
    public GameObject HoldTetromino => holdTetromino;
    public IReadOnlyList<GameObject> NextTetrominoes => nextTetrominoes;

    int[] tetrominoesArray = { 0, 1, 2, 3, 4, 5, 6 };
    private int currentIndex = 0;
    private int spawnCount;

    private bool firstBlock = true;
    [HideInInspector] public bool usedHold = false;

    private bool startGame = false;
    private GameObject remoteTetromino;
    private float syncTimer;
    private int currentActiveIndex = -1;
    private int remoteActiveIndex = -1;
    private GameObject remoteLockedRoot;
    private readonly List<Transform> remoteLockedCells = new List<Transform>();
    private bool gameEnded;
    private bool remoteAwaitingNextSpawn;

    public Player1_TetrisBlock CurrentActiveBlock
    {
        get
        {
            if (currentTetromino == null || !currentTetromino.activeInHierarchy) return null;
            Player1_TetrisBlock block = currentTetromino.GetComponent<Player1_TetrisBlock>();
            return block != null && block.enabled ? block : null;
        }
    }

    // 이 조각을 실제로 조종할 권한이 없는(=상대) 클라이언트에서 연출용 앵커로 쓰는 더미 미러.
    public Transform RemoteMirrorTransform => remoteTetromino != null ? remoteTetromino.transform : null;

    private void OnEnable()
    {
        Player1_TetrisBlock.EnsureGridInitialized();
        if (OnlineManager.Instance != null) { OnlineManager.Instance.OnSessionAvailable += SubscribeSession; OnlineManager.Instance.OnGarbageRowReliable += HandleGarbageRowAdded; }
        SubscribeSession();
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance != null) { OnlineManager.Instance.OnSessionAvailable -= SubscribeSession; OnlineManager.Instance.OnGarbageRowReliable -= HandleGarbageRowAdded; }
        SessionSync session = OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
        if (session == null) return;
        session.OnTetrominoSpawned -= HandleRemoteSpawn;
        session.OnTetrominoMoved -= HandleRemoteMove;
        session.OnTetrominoLockedCell -= HandleRemoteLockCell;
        session.OnTetrominoLineDeleted -= HandleRemoteLineDeleted;
        session.OnTetrominoLineDeletedImmediate -= HandleRemoteLineDeletedImmediate;
        session.OnGarbageRowAdded -= HandleGarbageRowAdded;
    }

    private void SubscribeSession()
    {
        SessionSync session = OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
        if (session == null) return;
        session.OnTetrominoSpawned -= HandleRemoteSpawn; session.OnTetrominoSpawned += HandleRemoteSpawn;
        session.OnTetrominoMoved -= HandleRemoteMove; session.OnTetrominoMoved += HandleRemoteMove;
        session.OnTetrominoLockedCell -= HandleRemoteLockCell; session.OnTetrominoLockedCell += HandleRemoteLockCell;
        session.OnTetrominoLineDeleted -= HandleRemoteLineDeleted; session.OnTetrominoLineDeleted += HandleRemoteLineDeleted;
        session.OnTetrominoLineDeletedImmediate -= HandleRemoteLineDeletedImmediate; session.OnTetrominoLineDeletedImmediate += HandleRemoteLineDeletedImmediate;
        session.OnGarbageRowAdded -= HandleGarbageRowAdded; session.OnGarbageRowAdded += HandleGarbageRowAdded;
    }

    public void StartGame()
    {
        startGame = true;
        for (int i = 0; i < 4; i++)
        {
            InstantiateNextTetromino();
        }
        NewTetromino();
    }

    void Update()
    {
        if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient && startGame) HoldTetromino_Player1();
        if (startGame && currentTetromino != null && OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
        {
            syncTimer += Time.deltaTime;
            if (syncTimer >= 0.05f) { syncTimer = 0f; Vector3 p = currentTetromino.transform.position; OnlineManager.Instance.Session?.RPC_TetrominoMoved(1, currentActiveIndex, p.x, p.y, currentTetromino.transform.eulerAngles.z); }
        }
    }

    public void NewTetromino()
    {
        if (nextTetrominoes.Count > 0)
        {
            bool randomizeSpawn = PvEPrototypeController.Instance?.ConsumeRandomizedSpawn() == true;
            int activeIndex;
            if (randomizeSpawn)
            {
                Destroy(nextTetrominoes[0]);
                activeIndex = Random.Range(0, Tetrominoes.Length);
                currentTetromino = Instantiate(Tetrominoes[activeIndex], transform.position, Quaternion.identity);
            }
            else
            {
                currentTetromino = nextTetrominoes[0];
                activeIndex = nextTetrominoIndices[0];
            }

            currentTetromino.transform.position = transform.position;
            currentTetromino.transform.localScale = new Vector3(1f, 1f, 1f);
            currentTetromino.GetComponent<Player1_TetrisBlock>().enabled = true;
            currentActiveIndex = activeIndex;
            nextTetrominoes.RemoveAt(0);
            nextTetrominoIndices.RemoveAt(0);
            if (!OnlineManager.IsLocalTestMode) OnlineManager.Instance?.Session?.RPC_TetrominoSpawned(1, activeIndex);

            InstantiateNextTetromino();
        }
        else
        {
            Debug.LogError("No tetrominoes available to spawn!");
        }
    }

    public void InstantiateNextTetromino()
    {
        currentIndex = Random.Range(0, Tetrominoes.Length);
        while (CheckIfBlockHasAlreadySpawned(currentIndex)) currentIndex = Random.Range(0, Tetrominoes.Length);

        GameObject prefab = Tetrominoes[currentIndex];
        if (prefab == null)
        {
            Debug.LogError($"[Player1_TetrominoSpawner] Tetrominoes[{currentIndex}] 프리팹이 비어있습니다 (Inspector에서 배열을 확인하세요).");
            return;
        }

        GameObject nextTetromino = Instantiate(prefab, Vector3.zero, Quaternion.identity);

        nextTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        nextTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
        nextTetrominoes.Add(nextTetromino);
        nextTetrominoIndices.Add(currentIndex);
        spawnCount++;

        UpdateNextTetrominoPositions();
    }

    public void NotifyLocked(int[] x, int[] y)
    {
        if (x.Length < 4 || y.Length < 4) { Debug.LogError($"[Player1_TetrominoSpawner] Invalid lock cell count: x={x.Length}, y={y.Length}"); return; }
        if (OnlineManager.IsLocalTestMode) return;
        for (int i = 0; i < 4; i++) OnlineManager.Instance?.Session?.RPC_TetrominoLockedCell(1, currentActiveIndex, i, x[i], y[i]);
    }

    private bool IsRemotePlayer => !LocalTwoPlayerMode.IsActive && OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient;
    private void HandleRemoteSpawn(int player, int index)
    {
        if (gameEnded || player != 1 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length) return;
        if (remoteTetromino != null) Destroy(remoteTetromino);
        remoteTetromino = Instantiate(Tetrominoes[index], transform.position, Quaternion.identity);
        remoteTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
        remoteTetromino.transform.localScale = Vector3.one;
        remoteActiveIndex = index;
        remoteAwaitingNextSpawn = false;
    }
    private void HandleRemoteMove(int player, int index, float x, float y, float rotation)
    {
        if (gameEnded || remoteAwaitingNextSpawn || player != 1 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length) return;
        if (remoteTetromino == null || remoteActiveIndex != index) HandleRemoteSpawn(player, index);
        if (remoteTetromino == null) return;
        remoteTetromino.transform.SetPositionAndRotation(new Vector3(x, y, 0f), Quaternion.Euler(0f, 0f, rotation));
    }
    private void HandleRemoteLockCell(int player, int index, int cell, int x, int y)
    {
        if (gameEnded || player != 1 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length || cell < 0 || cell > 3) return;
        Player1_TetrisBlock.EnsureGridInitialized();
        if (x < Player1_TetrisBlock.leftMostXAxis || x > Player1_TetrisBlock.width || y < Player1_TetrisBlock.bottomHeight || y > Player1_TetrisBlock.height) return;
        if (cell == 0) { if (remoteTetromino != null) Destroy(remoteTetromino); remoteTetromino = null; remoteLockedCells.Clear(); remoteLockedRoot = Instantiate(Tetrominoes[index], Vector3.zero, Quaternion.identity); remoteLockedRoot.GetComponent<Player1_TetrisBlock>().enabled = false; remoteLockedRoot.transform.localScale = Vector3.one; foreach (Transform child in remoteLockedRoot.transform) remoteLockedCells.Add(child); }
        if (remoteLockedRoot == null || cell >= remoteLockedCells.Count) return;
        Transform lockedCell = remoteLockedCells[cell]; lockedCell.SetParent(null, true); lockedCell.position = new Vector3(x, y, 0f); Player1_TetrisBlock.grid_1[x, y] = lockedCell;
        Puppeteer_RegisterLockedCell(cell, lockedCell);
        if (cell == 3) { TetrisBlock.PlayLandingEffect(remoteLockedCells); Destroy(remoteLockedRoot); remoteLockedRoot = null; remoteLockedCells.Clear(); remoteActiveIndex = -1; remoteAwaitingNextSpawn = true; }
    }
    private void HandleRemoteLineDeleted(int player, int row)
    {
        if (player != 1 || !IsRemotePlayer || Player1_TetrisBlock.grid_1 == null) return;
        StartCoroutine(PlayRemoteLineClear(row));
    }

    private void HandleRemoteLineDeletedImmediate(int player, int row)
    {
        if (player != 1 || !IsRemotePlayer || Player1_TetrisBlock.grid_1 == null ||
            row < Player1_TetrisBlock.bottomHeight || row >= Player1_TetrisBlock.height) return;

        for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; x++)
        {
            Transform block = Player1_TetrisBlock.grid_1[x, row];
            Player1_TetrisBlock.grid_1[x, row] = null;
            if (block != null) Destroy(block.gameObject);
        }

        for (int y = row + 1; y <= Player1_TetrisBlock.height; y++)
            for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; x++)
                if (Player1_TetrisBlock.grid_1[x, y] != null)
                {
                    Player1_TetrisBlock.grid_1[x, y - 1] = Player1_TetrisBlock.grid_1[x, y];
                    Player1_TetrisBlock.grid_1[x, y] = null;
                    Player1_TetrisBlock.grid_1[x, y - 1].position += Vector3.down;
                }
    }

    private IEnumerator PlayRemoteLineClear(int row)
    {
        for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; x++)
        {
            Transform block = Player1_TetrisBlock.grid_1[x, row];
            if (block == null) continue;
            yield return TetrisBlock.AnimateLineClearCell(block);
            if (Player1_TetrisBlock.grid_1[x, row] == block) Player1_TetrisBlock.grid_1[x, row] = null;
            Destroy(block.gameObject);
        }

        for (int y = row + 1; y <= Player1_TetrisBlock.height; y++) for (int x = Player1_TetrisBlock.leftMostXAxis; x <= Player1_TetrisBlock.width; x++) if (Player1_TetrisBlock.grid_1[x, y] != null) { Player1_TetrisBlock.grid_1[x, y - 1] = Player1_TetrisBlock.grid_1[x, y]; Player1_TetrisBlock.grid_1[x, y] = null; Player1_TetrisBlock.grid_1[x, y - 1].position += Vector3.down; }
    }
    private void HandleGarbageRowAdded(int player, int emptyX)
    {
        if (player != 1 || gameEnded || !IsRemotePlayer) return;
        Player1_TetrisBlock.EnsureGridInitialized();
        FindAnyObjectByType<PvPLineController>()?.ApplyGarbageRow(player, emptyX);
    }

    private void UpdateNextTetrominoPositions()
    {
        Vector3[] positions = new Vector3[]
        {
            nextTetrominoLocation_1.transform.position,
            nextTetrominoLocation_2.transform.position,
            nextTetrominoLocation_3.transform.position,
            nextTetrominoLocation_4.transform.position
        };

        for (int i = 0; i < nextTetrominoes.Count && i < positions.Length; i++)
        {
            nextTetrominoes[i].transform.position = positions[i];
        }
    }

    public void ClearAllVisuals()
    {
        gameEnded = true;
        startGame = false;
        if (currentTetromino != null) currentTetromino.GetComponent<Player1_TetrisBlock>()?.DestroyGhostPiece();
        if (currentTetromino != null) Destroy(currentTetromino);
        if (holdTetromino != null && holdTetromino != currentTetromino) Destroy(holdTetromino);
        if (remoteTetromino != null) Destroy(remoteTetromino);
        if (remoteLockedRoot != null) Destroy(remoteLockedRoot);
        foreach (GameObject queued in nextTetrominoes) if (queued != null) Destroy(queued);
        nextTetrominoes.Clear(); nextTetrominoIndices.Clear(); remoteLockedCells.Clear();
    }

    /// <summary>
    /// PvE에서 다음 몬스터로 넘어갈 때 홀드와 NEXT를 포함한 조각 상태를 새 라운드로 초기화합니다.
    /// 보드에 고정된 블록은 PvE 컨트롤러가 먼저 정리합니다.
    /// </summary>
    public void ResetForPvERound()
    {
        if (currentTetromino != null) currentTetromino.GetComponent<Player1_TetrisBlock>()?.DestroyGhostPiece();
        if (currentTetromino != null) Destroy(currentTetromino);
        if (holdTetromino != null && holdTetromino != currentTetromino) Destroy(holdTetromino);
        if (remoteTetromino != null) Destroy(remoteTetromino);
        if (remoteLockedRoot != null) Destroy(remoteLockedRoot);
        foreach (GameObject queued in nextTetrominoes)
            if (queued != null) Destroy(queued);

        currentTetromino = null;
        holdTetromino = null;
        tempTetromino = null;
        remoteTetromino = null;
        remoteLockedRoot = null;
        nextTetrominoes.Clear();
        nextTetrominoIndices.Clear();
        remoteLockedCells.Clear();

        for (int i = 0; i < tetrominoesArray.Length; i++) tetrominoesArray[i] = i;
        currentIndex = 0;
        spawnCount = 0;
        currentActiveIndex = -1;
        remoteActiveIndex = -1;
        usedHold = false;
        gameEnded = false;
        remoteAwaitingNextSpawn = false;
        startGame = true;

        for (int i = 0; i < 4; i++) InstantiateNextTetromino();
        NewTetromino();
        SetPvERoundPaused(true);
    }

    public void SetPvERoundPaused(bool paused)
    {
        enabled = !paused;
        SetPvERoundVisualsVisible(!paused);
        if (currentTetromino == null) return;

        Player1_TetrisBlock block = currentTetromino.GetComponent<Player1_TetrisBlock>();
        if (block != null) block.enabled = !paused;
    }

    private void SetPvERoundVisualsVisible(bool visible)
    {
        SetTetrominoRenderersVisible(currentTetromino, visible);
        SetTetrominoRenderersVisible(holdTetromino, visible);
        SetTetrominoRenderersVisible(remoteTetromino, visible);
        SetTetrominoRenderersVisible(remoteLockedRoot, visible);

        foreach (GameObject queued in nextTetrominoes)
            SetTetrominoRenderersVisible(queued, visible);

        if (currentTetromino == null) return;
        Player1_TetrisBlock currentBlock = currentTetromino.GetComponent<Player1_TetrisBlock>();
        if (currentBlock != null)
            SetTetrominoRenderersVisible(currentBlock.GhostPiece, visible);
    }

    private static void SetTetrominoRenderersVisible(GameObject tetromino, bool visible)
    {
        if (tetromino == null) return;
        foreach (SpriteRenderer renderer in tetromino.GetComponentsInChildren<SpriteRenderer>(true))
            renderer.enabled = visible;
    }

    private bool CheckIfBlockHasAlreadySpawned(int index)
    {
        if (spawnCount == 7)
        {
            for (int i = 0; i < 7; ++i)
                tetrominoesArray[i] = i;

            spawnCount = 0;
        }
        for (int i = 0; i < 7; ++i)
        {
            if (currentIndex == tetrominoesArray[i])
            {
                tetrominoesArray[i] = -1;
                return false;
            }
        }

        return true;
    }

    private void HoldTetromino_Player1()
    {
        KeyCode holdKey = LocalTwoPlayerMode.IsActive
            ? KeyCode.Q
            : PvEPrototypeController.IsHoldHardDropSwapped ? KeyCode.Space : KeyCode.C;
        if (PvEPrototypeController.IsHoldLocked)
        {
            if (Input.GetKeyDown(holdKey)) PvEPrototypeController.Instance?.NotifyHoldBlocked();
            return;
        }

        if (Input.GetKeyDown(holdKey) && usedHold == false)
        {
            if (holdTetromino == null)
            {
                currentTetromino.transform.rotation = Quaternion.identity;

                holdTetromino = currentTetromino;
                holdTetromino.GetComponent<Player1_TetrisBlock>().DestroyGhostPiece();
                holdTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
                holdTetromino.transform.position = HoldDisplayPosition(holdTetromino);
                holdTetromino.transform.rotation = Quaternion.identity;
                holdTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                NewTetromino();
            }
            else
            {
                currentTetromino.GetComponent<Player1_TetrisBlock>().DestroyGhostPiece();
                currentTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
                currentTetromino.transform.rotation = Quaternion.identity;
                currentTetromino.transform.position = HoldDisplayPosition(currentTetromino);
                currentTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                holdTetromino.transform.position = transform.position;
                holdTetromino.transform.rotation = Quaternion.identity;
                holdTetromino.transform.localScale = new Vector3(1f, 1f, 1f);

                tempTetromino = currentTetromino;
                currentTetromino = holdTetromino;
                holdTetromino = tempTetromino;

                currentTetromino.GetComponent<Player1_TetrisBlock>().enabled = true;
                holdTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
                currentTetromino.GetComponent<Player1_TetrisBlock>().InstantiateGhostPiece();
                currentTetromino.transform.position = transform.position;
            }
            usedHold = true;
        }
    }

    // I 조각은 다른 조각들과 프리팹의 로컬 원점이 조각 자체 안에서 다른 위치에 있어, 같은
    // holdTetrominoLocation 좌표에 그대로 놓으면 다른 조각들보다 유독 아래로 처져 보인다.
    // 홀드 슬롯에서만 I 조각을 살짝 위로 올려 다른 조각들과 시각적으로 맞춘다.
    private Vector3 HoldDisplayPosition(GameObject piece)
    {
        Vector3 position = holdTetrominoLocation.transform.position;
        if (piece != null && piece.CompareTag("I")) position += new Vector3(0f, 0.5f, 0f);
        return position;
    }
}
