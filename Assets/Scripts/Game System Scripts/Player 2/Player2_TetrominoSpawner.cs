using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player2_TetrominoSpawner : TetrominoSpawner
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

    public Player2_TetrisBlock CurrentActiveBlock
    {
        get
        {
            if (currentTetromino == null || !currentTetromino.activeInHierarchy) return null;
            Player2_TetrisBlock block = currentTetromino.GetComponent<Player2_TetrisBlock>();
            return block != null && block.enabled ? block : null;
        }
    }

    // 이 조각을 실제로 조종할 권한이 없는(=상대) 클라이언트에서 연출용 앵커로 쓰는 더미 미러.
    public Transform RemoteMirrorTransform => remoteTetromino != null ? remoteTetromino.transform : null;

    private void OnEnable()
    {
        Player2_TetrisBlock.EnsureGridInitialized();
        if (OnlineManager.Instance != null) { OnlineManager.Instance.OnSessionAvailable += SubscribeSession; OnlineManager.Instance.OnGarbageRowReliable += HandleGarbageRowAdded; }
        SubscribeSession();
    }
    private void OnDisable()
    {
        if (OnlineManager.Instance != null) { OnlineManager.Instance.OnSessionAvailable -= SubscribeSession; OnlineManager.Instance.OnGarbageRowReliable -= HandleGarbageRowAdded; }
        SessionSync session = OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
        if (session == null) return;
        session.OnTetrominoSpawned -= HandleRemoteSpawn; session.OnTetrominoMoved -= HandleRemoteMove; session.OnTetrominoLockedCell -= HandleRemoteLockCell;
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
        if (OnlineManager.Instance != null
            && (LocalTwoPlayerMode.IsActive || !OnlineManager.Instance.IsMasterClient)
            && startGame)
        {
            HoldTetromino_Player2();
        }
        if (startGame && currentTetromino != null && OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient)
        {
            syncTimer += Time.deltaTime;
            if (syncTimer >= 0.05f) { syncTimer = 0f; Vector3 p = currentTetromino.transform.position; OnlineManager.Instance.Session?.RPC_TetrominoMoved(2, currentActiveIndex, p.x, p.y, currentTetromino.transform.eulerAngles.z); }
        }
    }

    public void NewTetromino()
    {
        if (nextTetrominoes.Count > 0)
        {
            currentTetromino = nextTetrominoes[0];
            currentTetromino.transform.position = transform.position;
            currentTetromino.transform.localScale = new Vector3(1f, 1f, 1f);
            currentTetromino.GetComponent<Player2_TetrisBlock>().enabled = true;
            int activeIndex = nextTetrominoIndices[0];
            currentActiveIndex = activeIndex;
            nextTetrominoes.RemoveAt(0);
            nextTetrominoIndices.RemoveAt(0);
            if (!OnlineManager.IsLocalTestMode) OnlineManager.Instance?.Session?.RPC_TetrominoSpawned(2, activeIndex);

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
            Debug.LogError($"[Player2_TetrominoSpawner] Tetrominoes[{currentIndex}] 프리팹이 비어있습니다 (Inspector에서 배열을 확인하세요).");
            return;
        }

        GameObject nextTetromino = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        nextTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        nextTetromino.GetComponent<Player2_TetrisBlock>().enabled = false;
        nextTetrominoes.Add(nextTetromino);
        nextTetrominoIndices.Add(currentIndex);
        spawnCount++;
        UpdateNextTetrominoPositions();
    }

    public void NotifyLocked(int[] x, int[] y)
    {
        if (x.Length < 4 || y.Length < 4) { Debug.LogError($"[Player2_TetrominoSpawner] Invalid lock cell count: x={x.Length}, y={y.Length}"); return; }
        if (OnlineManager.IsLocalTestMode) return;
        for (int i = 0; i < 4; i++) OnlineManager.Instance?.Session?.RPC_TetrominoLockedCell(2, currentActiveIndex, i, x[i], y[i]);
    }
    private bool IsRemotePlayer => !LocalTwoPlayerMode.IsActive && OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient;
    private void HandleRemoteSpawn(int player, int index)
    {
        if (gameEnded || player != 2 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length) return;
        if (remoteTetromino != null) Destroy(remoteTetromino);
        remoteTetromino = Instantiate(Tetrominoes[index], transform.position, Quaternion.identity);
        remoteTetromino.GetComponent<Player2_TetrisBlock>().enabled = false;
        remoteTetromino.transform.localScale = Vector3.one;
        remoteActiveIndex = index;
        remoteAwaitingNextSpawn = false;
    }
    private void HandleRemoteMove(int player, int index, float x, float y, float rotation)
    {
        if (gameEnded || remoteAwaitingNextSpawn || player != 2 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length) return;
        if (remoteTetromino == null || remoteActiveIndex != index) HandleRemoteSpawn(player, index);
        if (remoteTetromino == null) return;
        remoteTetromino.transform.SetPositionAndRotation(new Vector3(x, y, 0f), Quaternion.Euler(0f, 0f, rotation));
    }
    private void HandleRemoteLockCell(int player, int index, int cell, int x, int y)
    {
        if (gameEnded || player != 2 || !IsRemotePlayer || index < 0 || index >= Tetrominoes.Length || cell < 0 || cell > 3) return;
        Player2_TetrisBlock.EnsureGridInitialized();
        if (x < Player2_TetrisBlock.leftMostXAxis || x > Player2_TetrisBlock.width || y < Player2_TetrisBlock.bottomHeight || y > Player2_TetrisBlock.height) return;
        if (cell == 0) { if (remoteTetromino != null) Destroy(remoteTetromino); remoteTetromino = null; remoteLockedCells.Clear(); remoteLockedRoot = Instantiate(Tetrominoes[index], Vector3.zero, Quaternion.identity); remoteLockedRoot.GetComponent<Player2_TetrisBlock>().enabled = false; remoteLockedRoot.transform.localScale = Vector3.one; foreach (Transform child in remoteLockedRoot.transform) remoteLockedCells.Add(child); }
        if (remoteLockedRoot == null || cell >= remoteLockedCells.Count) return;
        Transform lockedCell = remoteLockedCells[cell]; lockedCell.SetParent(null, true); lockedCell.position = new Vector3(x, y, 0f); Player2_TetrisBlock.grid_2[x, y] = lockedCell;
        Puppeteer_RegisterLockedCell(cell, lockedCell);
        if (cell == 3) { TetrisBlock.PlayLandingEffect(remoteLockedCells); Destroy(remoteLockedRoot); remoteLockedRoot = null; remoteLockedCells.Clear(); remoteActiveIndex = -1; remoteAwaitingNextSpawn = true; }
    }
    private void HandleRemoteLineDeleted(int player, int row)
    {
        if (player != 2 || !IsRemotePlayer || Player2_TetrisBlock.grid_2 == null) return;
        StartCoroutine(PlayRemoteLineClear(row));
    }

    private void HandleRemoteLineDeletedImmediate(int player, int row)
    {
        if (player != 2 || !IsRemotePlayer || Player2_TetrisBlock.grid_2 == null ||
            row < Player2_TetrisBlock.bottomHeight || row >= Player2_TetrisBlock.height) return;

        for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; x++)
        {
            Transform block = Player2_TetrisBlock.grid_2[x, row];
            Player2_TetrisBlock.grid_2[x, row] = null;
            if (block != null) Destroy(block.gameObject);
        }

        for (int y = row + 1; y <= Player2_TetrisBlock.height; y++)
            for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; x++)
                if (Player2_TetrisBlock.grid_2[x, y] != null)
                {
                    Player2_TetrisBlock.grid_2[x, y - 1] = Player2_TetrisBlock.grid_2[x, y];
                    Player2_TetrisBlock.grid_2[x, y] = null;
                    Player2_TetrisBlock.grid_2[x, y - 1].position += Vector3.down;
                }
    }

    private IEnumerator PlayRemoteLineClear(int row)
    {
        for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; x++)
        {
            Transform block = Player2_TetrisBlock.grid_2[x, row];
            if (block == null) continue;
            yield return TetrisBlock.AnimateLineClearCell(block);
            if (Player2_TetrisBlock.grid_2[x, row] == block) Player2_TetrisBlock.grid_2[x, row] = null;
            Destroy(block.gameObject);
        }

        for (int y = row + 1; y <= Player2_TetrisBlock.height; y++) for (int x = Player2_TetrisBlock.leftMostXAxis; x <= Player2_TetrisBlock.width; x++) if (Player2_TetrisBlock.grid_2[x, y] != null) { Player2_TetrisBlock.grid_2[x, y - 1] = Player2_TetrisBlock.grid_2[x, y]; Player2_TetrisBlock.grid_2[x, y] = null; Player2_TetrisBlock.grid_2[x, y - 1].position += Vector3.down; }
    }
    private void HandleGarbageRowAdded(int player, int emptyX)
    {
        if (player != 2 || gameEnded || !IsRemotePlayer) return;
        Player2_TetrisBlock.EnsureGridInitialized();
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
        if (currentTetromino != null) currentTetromino.GetComponent<Player2_TetrisBlock>()?.DestroyGhostPiece();
        if (currentTetromino != null) Destroy(currentTetromino);
        if (holdTetromino != null && holdTetromino != currentTetromino) Destroy(holdTetromino);
        if (remoteTetromino != null) Destroy(remoteTetromino);
        if (remoteLockedRoot != null) Destroy(remoteLockedRoot);
        foreach (GameObject queued in nextTetrominoes) if (queued != null) Destroy(queued);
        nextTetrominoes.Clear(); nextTetrominoIndices.Clear(); remoteLockedCells.Clear();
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

    private void HoldTetromino_Player2()
    {
        KeyCode holdKey = LocalTwoPlayerMode.IsActive ? KeyCode.RightShift : KeyCode.C;
        if (Input.GetKeyDown(holdKey) && !usedHold)
        {
            if (holdTetromino == null)
            {
                currentTetromino.transform.rotation = Quaternion.identity;

                holdTetromino = currentTetromino;
                holdTetromino.GetComponent<Player2_TetrisBlock>().DestroyGhostPiece();
                holdTetromino.GetComponent<Player2_TetrisBlock>().enabled = false;
                holdTetromino.transform.position = HoldDisplayPosition(holdTetromino);
                holdTetromino.transform.rotation = Quaternion.identity;
                holdTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                NewTetromino();
            }
            else
            {
                currentTetromino.GetComponent<Player2_TetrisBlock>().DestroyGhostPiece();

                currentTetromino.GetComponent<Player2_TetrisBlock>().enabled = false;
                currentTetromino.transform.rotation = Quaternion.identity;
                currentTetromino.transform.position = HoldDisplayPosition(currentTetromino);
                currentTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                holdTetromino.transform.position = transform.position;
                holdTetromino.transform.rotation = Quaternion.identity;
                holdTetromino.transform.localScale = new Vector3(1f, 1f, 1f);
                holdTetromino.GetComponent<Player2_TetrisBlock>().enabled = true;

                tempTetromino = currentTetromino;
                currentTetromino = holdTetromino;
                holdTetromino = tempTetromino;

                currentTetromino.GetComponent<Player2_TetrisBlock>().InstantiateGhostPiece();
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
