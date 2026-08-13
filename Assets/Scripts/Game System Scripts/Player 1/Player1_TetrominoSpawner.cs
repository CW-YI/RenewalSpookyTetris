using Fusion;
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
    private GameObject holdTetromino = null;
    private GameObject tempTetromino = null;
    #endregion

    int[] tetrominoesArray = { 0, 1, 2, 3, 4, 5, 6 };
    private int currentIndex = 0;
    private int spawnCount;

    private bool firstBlock = true;
    [HideInInspector] public bool usedHold = false;

    private bool startGame = false;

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
    }

    public void NewTetromino()
    {
        if (nextTetrominoes.Count > 0)
        {
            currentTetromino = nextTetrominoes[0];
            currentTetromino.transform.position = transform.position;
            currentTetromino.transform.localScale = new Vector3(1f, 1f, 1f);
            currentTetromino.GetComponent<Player1_TetrisBlock>().enabled = true;
            nextTetrominoes.RemoveAt(0);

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

        GameObject nextTetromino;

        // Single 모드는 네트워크 복제가 필요 없다. 이 프리팹들에는 예전 PUN 컴포넌트가
        // 남아 있어 Fusion의 Runner.Spawn 대상으로 사용할 수 없으므로 로컬 생성한다.
        if (OnlineManager.IsLocalTestMode)
        {
            nextTetromino = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        }
        else
        {
            NetworkObject prefabNetworkObject = prefab.GetComponent<NetworkObject>();
            if (prefabNetworkObject == null)
            {
                Debug.LogError($"[Player1_TetrominoSpawner] '{prefab.name}' (index {currentIndex}) 프리팹에 Fusion NetworkObject 컴포넌트가 없습니다.");
                return;
            }

            if (OnlineManager.Instance == null || OnlineManager.Instance.Runner == null)
            {
                Debug.LogError("[Player1_TetrominoSpawner] OnlineManager 또는 Runner가 아직 준비되지 않았습니다.");
                return;
            }

            NetworkObject spawned = OnlineManager.Instance.Runner.Spawn(
                prefabNetworkObject, Vector3.zero, Quaternion.identity);
            if (spawned == null)
            {
                Debug.LogError($"[Player1_TetrominoSpawner] '{prefab.name}' 스폰에 실패했습니다 (Runner.Spawn이 null 반환).");
                return;
            }

            nextTetromino = spawned.gameObject;
        }

        nextTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        nextTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
        nextTetrominoes.Add(nextTetromino);
        spawnCount++;

        UpdateNextTetrominoPositions();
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
        if (Input.GetKeyDown(KeyCode.C) && usedHold == false)
        {
            if (holdTetromino == null)
            {
                currentTetromino.transform.rotation = Quaternion.identity;

                holdTetromino = currentTetromino;
                holdTetromino.GetComponent<Player1_TetrisBlock>().DestroyGhostPiece();
                holdTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
                holdTetromino.transform.position = holdTetrominoLocation.transform.position;
                holdTetromino.transform.rotation = Quaternion.identity;
                holdTetromino.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                NewTetromino();
            }
            else
            {
                currentTetromino.GetComponent<Player1_TetrisBlock>().DestroyGhostPiece();
                currentTetromino.GetComponent<Player1_TetrisBlock>().enabled = false;
                currentTetromino.transform.rotation = Quaternion.identity;
                currentTetromino.transform.position = holdTetrominoLocation.transform.position;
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
}
