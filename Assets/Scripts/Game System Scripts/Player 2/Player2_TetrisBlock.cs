using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Player2_TetrisBlock : TetrisBlock
{
    #region 낙하 중일때 쓰이는 변수들
    private bool firstInput = true;
    public static bool hasPlacedBlock = false;

    private bool isLastMoveRotation = false;
    private bool isValidPlacement = false;
    #endregion

    #region 화면 경계선 확인할때 쓰이는 변수들
    Vector3 objectPosition;
    Vector3 objectScale;

    public static int leftMostXAxis = 32;
    public static int width = 41;
    public static int bottomHeight = 3;
    public static int height = 23;

    public static Transform[,] grid_2;
    public static bool hasGrid = false;

    public static void EnsureGridInitialized()
    {
        if (grid_2 != null) return;
        grid_2 = new Transform[width + 3, height + 1];
        hasGrid = true;
    }
    #endregion

    #region 고스트 피스
    private GameObject ghostPiece;
    #endregion

    #region 콤보 관련 변수들
    public static int comboCounter = 0;
    public static bool isCombo = false;
    public static int rowsDeleted = 0;
    #endregion

    #region 스킬 게이지 관련 변수
    public static int highestHeight = 3;
    #endregion

    #region 다른 스크립트 참조
    private Player2_TetrominoSpawner tetrominoSpawner;
    #endregion

    #region 이벤트 함수
    public delegate void AddToGridFunctionCalled();
    public static event AddToGridFunctionCalled OnAddToGridFunctionCalled;

    public delegate void DeleteLineFunctionCalled();
    public static event DeleteLineFunctionCalled OnDeleteLineFunctionCalled;

    public delegate void UpdateComboFunctionCalled();
    public static event UpdateComboFunctionCalled OnUpdateComboFunctionCalled;

    public delegate void SendGarbageLinesToOpponent(int rows, string player);
    public static event SendGarbageLinesToOpponent OnSendGarbageLinesToOpponent;

    public delegate void SpecialColorLineCleared(int row);
    public static event SpecialColorLineCleared OnSpecialColorLineCleared;

    public delegate void P2_GameOver();
    public static event P2_GameOver OnGameOver;
    #endregion

    #region 전적창 관련
    public static int numberOfBlocksPlaced = 0;
    public static int numberOfLinesDeleted = 0;
    public static int numberOfActiveSkillUsed = 0;
    public static float piecesPerSecond = 0f;
    public static float linesPerMinute = 0f;

    private static bool isPlaying = true;
    public static bool isGameOver = false;
    #endregion

    public static void ResetMatchStatistics()
    {
        comboCounter = 0;
        isCombo = false;
        rowsDeleted = 0;
        highestHeight = bottomHeight;
        numberOfBlocksPlaced = 0;
        numberOfLinesDeleted = 0;
        numberOfActiveSkillUsed = 0;
        piecesPerSecond = 0f;
        linesPerMinute = 0f;
        isPlaying = true;
        isGameOver = false;
    }

    private void Awake()
    {
        tetrominoSpawner = FindAnyObjectByType<Player2_TetrominoSpawner>();
    }
    void Start()
    {
        EnsureGridInitialized();
        isLastMoveRotation = false;
        isValidPlacement = false;
        isGameOver = false;

        // 이 조각의 State Authority를 가진 클라이언트(=이 조각을 스폰한 클라이언트, 보통 게스트)만
        // 고스트 피스를 만듭니다.
        if (HasControlAuthority) InstantiateGhostPiece();
    }

    void Update()
    {
        if (HasControlAuthority)
        {
            if (!IsGameOver())
            {
                MoveTetrominoes_Player2();
                // Start()가 Fusion의 HasStateAuthority 확정 전에 먼저 실행돼서 고스트 피스가
                // 아직 안 만들어졌을 수 있습니다. 여기서 늦게라도 만들어주는 방식으로 방어합니다.
                if (ghostPiece == null) InstantiateGhostPiece();
                UpdateGhostPiecePosition();
            }
            else
            {
                if (!isGameOver)
                {
                    // 정상 경로에서는 게임오버가 이제 잠금 시점(LockAndAdvance)에 이미 처리되어 이 분기에
                    // 도달하지 않는다. 잠금 경로를 거치지 않는 다른 스폰 경로(스킬 연출 등)가 언젠가 이
                    // 상태를 유발할 경우를 대비한 방어적 폴백이므로, 여기서의 gameObject는 아직 grid_2에
                    // 반영되지 않은(락되지 않은) 조각이라 currentPiece로 그대로 넘긴다.
                    bool revived = Dracula.TryConsumePassive(2, gameObject,
                        () => FindAnyObjectByType<Player2_TetrominoSpawner>().NewTetromino());
                    if (revived)
                    {
                        Destroy(ghostPiece);
                        this.enabled = false;
                    }
                    else
                    {
                        isGameOver = true;
                        OnGameOver?.Invoke();
                        Destroy(ghostPiece);
                        Destroy(gameObject);
                        this.enabled = false;
                    }
                }
            }
        }

        if (isPlaying)
        {
            //timeElapsedInSeconds += Time.deltaTime;
        }
    }

    void MoveTetrominoes_Player2()
    {
        // 캐릭터 스킬 솔로 테스트(2인 로컬 모드가 아닌 IsLocalTestMode)에서는 Player2가
        // Player1과 동일한 방향키를 공유하게 되므로, 이 경우엔 입력을 무시하고 중력만 적용해
        // 상대 그리드가 저절로 떨어지도록 합니다. (온라인 실제 매치나 2인 로컬 모드는 그대로 동작)
        bool allowManualInput = !OnlineManager.IsLocalTestMode || LocalTwoPlayerMode.IsActive;

        if (allowManualInput && Input.GetKey(PlayerLeftKey)) // 왼쪽 이동
        {
            if (firstInput == true)
            {
                transform.position += new Vector3(-1, 0, 0);
                firstInput = false;
            }

            if (firstInput == false) inputTimer += Time.deltaTime;

            if (inputTimer > inputDelay)
            {
                transform.position += new Vector3(-1, 0, 0);
                inputTimer = 0;
            }

            if (!ValidMove(gameObject)) transform.position -= new Vector3(-1, 0, 0);
            else placementDelay_timer = 0;

            isLastMoveRotation = false;
            previousRotation = Mathf.RoundToInt(transform.rotation.eulerAngles.z);
        }
        else if (allowManualInput && Input.GetKey(PlayerRightKey)) //오른쪽 이동
        {
            if (firstInput == true)
            {
                transform.position += new Vector3(1, 0, 0);
                firstInput = false;
            }

            if (firstInput == false) inputTimer += Time.deltaTime;

            if (inputTimer > inputDelay)
            {
                transform.position += new Vector3(1, 0, 0);
                inputTimer = 0;
            }
            if (!ValidMove(gameObject)) transform.position -= new Vector3(1, 0, 0);
            else placementDelay_timer = 0;

            isLastMoveRotation = false;
            previousRotation = Mathf.RoundToInt(transform.rotation.eulerAngles.z);
        }
        if (allowManualInput && Input.GetKeyDown(PlayerRotateKey)) //회전
        {
            placementDelay_timer = 0;
            isValidPlacement = false;

            // 월킥이 모두 실패하면 회전뿐 아니라 위치도 정확히 원상 복구해야 한다.
            // 기존 코드는 월킥 오프셋을 누적한 뒤 회전만 되돌려, 특히 폭이 좁은
            // 미라 보드에서 I자가 그리드 밖에 남을 수 있었다.
            Vector3 positionBeforeRotation = transform.position;
            Quaternion rotationBeforeRotation = transform.rotation;

            transform.RotateAround(transform.TransformPoint(rotationPoint), new Vector3(0, 0, 1), -90);
            currentRotation = Mathf.RoundToInt(transform.rotation.eulerAngles.z);
            Vector3 rotatedBasePosition = transform.position;

            if (ValidMove(gameObject) && !GroundCheck())
            {
                isValidPlacement = true;
            }
            else
            {
                bool isITetromino = gameObject.CompareTag("I");
                int transition = GetClockwiseRotationTransition(previousRotation, currentRotation);
                for (int i = 0; i < 5; ++i)
                {
                    if (transition < 0) break;
                    int offsetX = isITetromino ? I_WallKick_Clockwise_x[transition, i] : WallKick_Clockwise_x[transition, i];
                    int offsetY = isITetromino ? I_WallKick_Clockwise_y[transition, i] : WallKick_Clockwise_y[transition, i];
                    transform.position = rotatedBasePosition + new Vector3(offsetX, offsetY, 0);

                    if (ValidMove(gameObject))
                    {
                        isValidPlacement = true;
                        break;
                    }
                }
            }

            if (!isValidPlacement) transform.SetPositionAndRotation(positionBeforeRotation, rotationBeforeRotation);
            else previousRotation = currentRotation;
            isLastMoveRotation = isValidPlacement;
        }
        else if (allowManualInput && (Input.GetKeyUp(PlayerLeftKey) || Input.GetKeyUp(PlayerRightKey)))
        {
            inputTimer = 0;
            firstInput = true;
        }

        if (Time.time - previousTime > ((allowManualInput && Input.GetKey(PlayerSoftDropKey)) ? fallTime / 10 : fallTime)) //빠르게 떨어짐
        {
            transform.position += new Vector3(0, -1, 0);
            if (!ValidMove(gameObject))
            {
                transform.position -= new Vector3(0, -1, 0);

                AddToGrid();
                PlayLandingEffect(transform);

                if (isLastMoveRotation && TSpinCheck()) Debug.Log("T SPIN!");
                CheckForLines();
                Destroy(ghostPiece);

                this.enabled = false;
                LockAndAdvance();
            }
            previousTime = Time.time;
            isLastMoveRotation = false;
        }
        if (Time.time - previousTime > ((allowManualInput && Input.GetKeyDown(PlayerHardDropKey)) ? fallTime / 10 : fallTime))
        {
            while (ValidMove(gameObject))
            {
                transform.position += new Vector3(0, -1, 0);

                if (!ValidMove(gameObject))
                {
                    transform.position -= new Vector3(0, -1, 0);
                    AddToGrid();
                    PlayLandingEffect(transform);

                    if (isLastMoveRotation && TSpinCheck()) Debug.Log("T SPIN!");
                    CheckForLines();
                    Destroy(ghostPiece);

                    this.enabled = false;
                    LockAndAdvance();
                    break;
                }
            }

            previousRotation = 0;
        }


        if (GroundCheck()) placementDelay_timer += Time.deltaTime;
    }

    // AddToGrid()/CheckForLines() 직후 자연 낙하로 조각이 고정될 때만 호출한다. 오버플로우 판정 줄
    // (height)은 CollapseRowsAbove가 건드리지 않으므로 여기서 바로 게임오버를 판정할 수 있다. 과거에는
    // 이 판정 없이 다음 조각을 먼저 스폰해서, 꽉 찬 보드 위에 새 조각이 겹쳐 생성되며 게임오버 시 파괴되지
    // 않는 고아 블록이 남는 버그가 있었다.
    private void LockAndAdvance()
    {
        if (IsGameOver())
        {
            // 방금 잠긴 조각은 이미 AddToGrid()로 grid_2에 반영되어 있으므로 currentPiece로 null을
            // 넘긴다. gameObject를 또 넘기면 상단 줄 스캔(BuildRevivalMeltGroups)과 이중으로
            // 파괴(Destroy)될 수 있다.
            bool revived = Dracula.TryConsumePassive(2, null,
                () => FindAnyObjectByType<Player2_TetrominoSpawner>().NewTetromino());
            if (!revived)
            {
                isGameOver = true;
                OnGameOver?.Invoke();
            }
        }
        else
        {
            FindAnyObjectByType<Player2_TetrominoSpawner>().NewTetromino();
        }
        tetrominoSpawner.usedHold = false;
        rowsDeleted = 0;
    }

    // spawnNext=false로 호출하면 다음 조각을 그리드에 바로 스폰하지 않는다. 인형사 액티브처럼
    // 연출이 진행되는 동안 새 조각이 끼어들지 않아야 하는 경우, 호출부에서 연출이 끝난 뒤
    // 직접 spawner.NewTetromino()를 호출해야 한다.
    public void DeleteBlock(bool checkForLines = true, bool spawnNext = true)
    {
        if (checkForLines) CheckForLines();
        Destroy(ghostPiece);
        this.enabled = false;
        if (spawnNext) FindAnyObjectByType<Player2_TetrominoSpawner>().NewTetromino();
        tetrominoSpawner.usedHold = false;
        rowsDeleted = 0;
    }

    bool GroundCheck()
    {
        int lowestY = height, lowestX = 0;
        foreach (Transform children in transform)
        {
            int x = Mathf.RoundToInt(children.position.x), y = Mathf.RoundToInt(children.position.y);
            if (y < lowestY)
            {
                lowestX = x;
                lowestY = y;
            }
        }

        if (lowestY == 0) return true;
        if (grid_2[lowestX, lowestY - 1] != null) return true;
        return false;
    }

    void AddToGrid()
    {
        List<int> positionsX = new List<int>();
        List<int> positionsY = new List<int>();
        foreach (Transform children in transform)
        {
            int roundedX = Mathf.RoundToInt(children.transform.position.x);
            int roundedY = Mathf.RoundToInt(children.transform.position.y);
            positionsX.Add(roundedX); positionsY.Add(roundedY);
        }

        ApplyAddToGrid(positionsX.ToArray(), positionsY.ToArray());
        tetrominoSpawner.NotifyLocked(positionsX.ToArray(), positionsY.ToArray());
        OnAddToGridFunctionCalled?.Invoke();

        highestHeight = GetHighestY();
    }

    public int GetHighestY()
    {
        int highestY = 0;

        for (int x = leftMostXAxis; x <= width; x++)
        {
            for (int y = height; y >= bottomHeight; y--)
            {
                if (grid_2[x, y] != null)
                {
                    if (!grid_2[x, y].gameObject.CompareTag("Unremoveable"))
                    {
                        if (y > highestY)
                        {
                            highestY = y;
                        }
                    }
                    break;
                }
            }
        }
        return highestY;
    }

    void RPC_AddToGrid(int[] positionsX, int[] positionsY)
    {
        ApplyAddToGrid(positionsX, positionsY);
    }

    private void ApplyAddToGrid(int[] positionsX, int[] positionsY)
    {
        numberOfBlocksPlaced += 1;

        int index = 0;
        foreach (Transform child in transform)
        {
            if (index < positionsX.Length)
            {
                Vector2Int pos = new Vector2Int(positionsX[index], positionsY[index]);
                index++;
                grid_2[pos.x, pos.y] = child;
            }
        }
    }

    bool TSpinCheck()
    {
        int rotation = Mathf.RoundToInt(transform.rotation.eulerAngles.z), count = 0;

        for (int i = 1; i < transform.childCount - 1; ++i)
        {
            Transform child = transform.GetChild(i);
            int x = Mathf.RoundToInt(child.position.x), y = Mathf.RoundToInt(child.position.y);
            if (rotation == 0 || rotation == 180)
            {
                if (grid_2[x, y + 1] != null) count++;
                if (grid_2[x, y - 1] != null || y - 1 == 0) count++;
            }
            else if (rotation == 90 || rotation == 270)
            {
                if (grid_2[x + 1, y] != null) count++;
                if (grid_2[x - 1, y] != null || x < leftMostXAxis) count++;
            }
        }

        if (count >= 3) return true;
        return false;
    }

    #region 줄 삭제 관련 함수
    public void CheckForLines()
    {
        rowsDeleted = 0;
        int garbageCount = 0;
        for (int i = height - 1; i >= 2; i--)
        {
            if (HasLine(i))
            {
                if (HasGarbageLine(i)) garbageCount++;
                rowsDeleted++;
                StartCoroutine(DeleteLine(i));
            }
        }

        UpdateCombo(rowsDeleted);
        if (rowsDeleted > 0)
        {
            OnSendGarbageLinesToOpponent?.Invoke(rowsDeleted, "Player2");
        }
    }

    // 인형사 액티브로 채운 줄도 일반 줄삭제와 동일하게 왼쪽->오른쪽으로 사라지는 연출을 타도록
    // 즉시 파괴 대신 AnimateLineClearCell을 셀 단위로 순서대로 재생하는 코루틴으로 처리한다.
    public static IEnumerator ResolvePuppeteerCompletedLinesAnimated()
    {
        rowsDeleted = 0;
        for (int row = bottomHeight; row < height;)
        {
            if (!HasLine(row))
            {
                row++;
                continue;
            }

            if (!OnlineManager.IsLocalTestMode)
                OnlineManager.Instance?.Session?.RPC_TetrominoLineDeleted(2, row);
            if (HasAllTetrominoColors(row)) OnSpecialColorLineCleared?.Invoke(row);
            OnDeleteLineFunctionCalled?.Invoke();
            numberOfLinesDeleted += 1;

            for (int x = leftMostXAxis; x <= width; x++)
            {
                Transform block = grid_2[x, row];
                if (block == null) continue;
                yield return AnimateLineClearCell(block);
                if (grid_2[x, row] == block) grid_2[x, row] = null;
                Destroy(block.gameObject);
            }

            CollapseRowsAbove(row);
            rowsDeleted++;
        }

        UpdateCombo(rowsDeleted);
        if (rowsDeleted > 0) OnSendGarbageLinesToOpponent?.Invoke(rowsDeleted, "Player2");
    }

    static bool HasLine(int i)
    {
        for (int j = leftMostXAxis; j <= width; ++j)
        {
            if (grid_2[j, i] == null || (grid_2[j, i] != null && grid_2[j, i].gameObject.CompareTag("Unremoveable"))) return false;
        }

        return true;
    }

    static bool HasGarbageLine(int i)
    {
        for (int j = leftMostXAxis; j <= width; ++j)
        {
            if (grid_2[j, i].gameObject.CompareTag("Garbage")) return true;
        }

        return false;
    }

    IEnumerator DeleteLine(int i)
    {
        if (!OnlineManager.IsLocalTestMode) OnlineManager.Instance?.Session?.RPC_TetrominoLineDeleted(2, i);
        if (HasAllTetrominoColors(i)) OnSpecialColorLineCleared?.Invoke(i);
        OnDeleteLineFunctionCalled?.Invoke();
        numberOfLinesDeleted += 1;

        for (int j = leftMostXAxis; j <= width; ++j)
        {
            Transform block = grid_2[j, i];
            if (block == null) continue;
            yield return AnimateLineClearCell(block);
            if (grid_2[j, i] == block) grid_2[j, i] = null;
            Destroy(block.gameObject);
        }

        CollapseRowsAbove(i);
    }

    private static bool HasAllTetrominoColors(int row)
    {
        HashSet<string> colors = new HashSet<string>();
        string[] tags = { "L", "J", "Z", "S", "T", "O", "I" };
        for (int x = leftMostXAxis; x <= width; x++)
        {
            Transform block = grid_2[x, row];
            if (block == null) continue;
            foreach (string tag in tags) if (block.CompareTag(tag)) { colors.Add(tag); break; }
        }
        return colors.Count >= 5;
    }

    private static void CollapseRowsAbove(int i)
    {
        for (int y = i; y < height; ++y)
        {
            for (int j = leftMostXAxis; j <= width; ++j)
            {
                if (grid_2[j, y] != null)
                {
                    grid_2[j, y - 1] = grid_2[j, y];
                    grid_2[j, y] = null;
                    grid_2[j, y - 1].transform.position -= new Vector3(0, 1, 0);
                }
            }
        }
    }

    static void UpdateCombo(int rows)
    {
        if (rows > 0 && rows < 4)
        {
            if (comboCounter == 0 && isCombo == false)
            {
                comboCounter += 1;
                isCombo = true;
            }
            else if (comboCounter > 0 && isCombo)
            {
                comboCounter += 1;
                isCombo = true;
            }
        }
        else if (comboCounter > 0 && rows == 0 && isCombo)
        {
            comboCounter = 0;
            isCombo = false;
        }
        else if (rows == 4)
        {
            if (comboCounter == 0 && isCombo == false)
            {
                comboCounter += 1;
                isCombo = true;
            }
            else if (comboCounter > 0 && isCombo)
            {
                comboCounter += 1;
                isCombo = true;
            }
        }
        OnUpdateComboFunctionCalled?.Invoke();
    }
    #endregion

    private int GetClockwiseRotationTransition(int from, int to)
    {
        if (from == 0 && to == 270) return 0;
        if (from == 270 && to == 180) return 1;
        if (from == 180 && to == 90) return 2;
        if (from == 90 && to == 0) return 3;
        return -1;
    }

    bool ValidMove(GameObject piece)
    {
        foreach (Transform children in piece.transform)
        {
            int roundedX = Mathf.RoundToInt(children.transform.position.x);
            int roundedY = Mathf.RoundToInt(children.transform.position.y);

            if (roundedX < leftMostXAxis || roundedX > width ||
                roundedY < bottomHeight || roundedY >= height) return false;

            if (grid_2[roundedX, roundedY] != null) return false;
        }
        return true;
    }

    #region 고스트 피스 관련 함수
    public void InstantiateGhostPiece()
    {
        ghostPiece = Instantiate(ghostPrefab, transform.position, Quaternion.identity);
    }

    public void DestroyGhostPiece()
    {
        Destroy(ghostPiece);
    }

    void UpdateGhostPiecePosition()
    {
        if (ghostPiece == null) return;

        ghostPiece.transform.SetPositionAndRotation(transform.position, transform.rotation);

        while (ValidMove(ghostPiece))
        {
            ghostPiece.transform.position += new Vector3(0, -1, 0);
        }

        ghostPiece.transform.position -= new Vector3(0, -1, 0);
    }
    #endregion

    public void RestartGame()
    {
        isGameOver = false;
        OnGameOver?.Invoke();
        if (PvPLineController.P2_roundWon == 2)
        {
            tetrominoSpawner.enabled = false;
            if (ghostPiece != null) ghostPiece.SetActive(false);
            gameObject.SetActive(false);
            SceneManager.LoadScene("Game_GameOver");
        }
        else
        {
            RPC_ResetGrid();
            Reinstantiate();
        }
    }

    void RPC_ResetGrid()
    {
        for (int x = leftMostXAxis; x < width; ++x)
        {
            for (int y = 0; y < height; ++y)
            {
                if (grid_2[x, y] != null)
                {
                    Destroy(grid_2[x, y].gameObject);
                    grid_2[x, y] = null;
                }
            }
        }
    }

    void Reinstantiate()
    {
        this.enabled = false;
        FindAnyObjectByType<Player2_TetrominoSpawner>().NewTetromino();
        if (Object != null && Object.IsValid && Object.HasStateAuthority) Runner.Despawn(Object);
        else Destroy(this.gameObject);
    }
    bool IsGameOver()
    {
        for (int i = leftMostXAxis; i < width; i++)
        {
            if (grid_2[i, height] != null) return true;
        }
        return false;
    }
    private bool HasControlAuthority => OnlineManager.IsLocalTestMode || (OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient);
    private KeyCode PlayerLeftKey => KeyCode.LeftArrow;
    private KeyCode PlayerRightKey => KeyCode.RightArrow;
    private KeyCode PlayerRotateKey => KeyCode.UpArrow;
    private KeyCode PlayerSoftDropKey => KeyCode.DownArrow;
    private KeyCode PlayerHardDropKey => LocalTwoPlayerMode.IsActive ? KeyCode.Return : KeyCode.Space;
}
