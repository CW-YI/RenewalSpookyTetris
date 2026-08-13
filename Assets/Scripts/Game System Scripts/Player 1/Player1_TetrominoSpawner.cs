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

        // PUN2 버전은 PhotonNetwork.Instantiate에 리소스 경로 문자열을 넘겼지만,
        // Fusion은 프리팹에 붙은 NetworkObject를 직접 스폰합니다.
        // [에디터 설정 필요] Tetrominoes 배열의 모든 프리팹에 NetworkObject 컴포넌트가 있어야 합니다.
        NetworkObject spawned = OnlineManager.Instance.Runner.Spawn(
            Tetrominoes[currentIndex].GetComponent<NetworkObject>(), Vector3.zero, Quaternion.identity);
        GameObject nextTetromino = spawned.gameObject;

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
