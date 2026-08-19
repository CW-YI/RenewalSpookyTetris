using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Mummy : MonoBehaviour
{
    public static Mummy Instance { get; private set; }

    public GameObject unremoveable_Block;
    public GameObject warning_Block;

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

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;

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
        session.OnMummyShowWarning += HandleShowWarning;
        session.OnMummyCreateBlocks += HandleCreateBlocks;
        session.OnMummyDestroyBlocks += HandleDestroyBlocks;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnMummySetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnMummySetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnMummyBlockGrid -= HandleBlockGrid;
        subscribedSession.OnMummyActiveAbilityRequested -= HandleMummyActiveAbilityRequested;
        subscribedSession.OnMummyShowWarning -= HandleShowWarning;
        subscribedSession.OnMummyCreateBlocks -= HandleCreateBlocks;
        subscribedSession.OnMummyDestroyBlocks -= HandleDestroyBlocks;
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

        if (PvEMode.IsActive)
        {
            if (Input.GetKeyDown(KeyCode.A)
                && OnlineManager.LocalSelectedCharacterName == "Mummy"
                && gameCharacter.player1_currentSkillGauge >= gameCharacter.player1_maxSkillGauge
                && PvEPrototypeController.Instance?.TryBeginMummySeal() == true)
            {
                animator_p1.SetTrigger("Attack");
                gameCharacter.ConsumeSkillGauge(1);
                PvEPrototypeController.Instance?.NotifySkillGaugeChanged();
                Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
            }
            return;
        }

        if (LocalTwoPlayerMode.IsActive)
        {
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1)) && LocalTwoPlayerMode.IsCharacter(1, "Mummy") && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
            {
                Session?.RPC_Mummy_ActiveAbilityRequested(1);
                animator_p1.SetTrigger("Attack");
            }
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2)) && LocalTwoPlayerMode.IsCharacter(2, "Mummy") && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
            {
                Session?.RPC_Mummy_ActiveAbilityRequested(2);
                animator_p2.SetTrigger("Attack");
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
                    animator_p1.SetTrigger("Attack");
                }
            }
            else if (!OnlineManager.Instance.IsMasterClient && gameCharacter.player2_currentSkillGauge == gameCharacter.player2_maxSkillGauge)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Mummy")
                {
                    Session?.RPC_Mummy_ActiveAbilityRequested(2);
                    animator_p2.SetTrigger("Attack");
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
        StartCoroutine(Mummy_ActiveAbility(player));
    }

    private IEnumerator Mummy_ActiveAbility(int requestedPlayer)
    {
        if ((LocalTwoPlayerMode.IsActive ? requestedPlayer == 1 : OnlineManager.Instance.IsMasterClient) && gameCharacter.player1_currentSkillGauge == gameCharacter.player1_maxSkillGauge)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Mummy"))
            {
                Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
                gameCharacter.player1_currentSkillGauge = 0f;

                if (gameCharacter.player1_skill_4) gameCharacter.player1_skillGauge_4.fillAmount = 0;
                else if (gameCharacter.player1_skill_6) gameCharacter.player1_skillGauge_6.fillAmount = 0;

                Debug.Log("height:" + Player2_TetrisBlock.highestHeight);

                Session?.RPC_Mummy_ShowWarning(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.highestHeight);
                yield return new WaitForSeconds(2);
                Session?.RPC_Mummy_CreateBlocks(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.highestHeight);
                yield return new WaitForSeconds(5);
                Session?.RPC_Mummy_DestroyBlocks(Player2_TetrisBlock.leftMostXAxis, Player2_TetrisBlock.highestHeight);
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

                Session?.RPC_Mummy_ShowWarning(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.highestHeight);
                yield return new WaitForSeconds(2);
                Session?.RPC_Mummy_CreateBlocks(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.highestHeight);
                yield return new WaitForSeconds(5);
                Session?.RPC_Mummy_DestroyBlocks(Player1_TetrisBlock.leftMostXAxis, Player1_TetrisBlock.highestHeight);
            }
        }
    }

    void HandleShowWarning(int leftMostX, int highestY)
    {
        StartCoroutine(ShowWarning(leftMostX, highestY));
    }

    IEnumerator ShowWarning(int leftMostX, int highestY)
    {
        GameObject block1 = Instantiate(warning_Block, new Vector3(leftMostX + 2, highestY + 3, 0), Quaternion.identity);
        GameObject block2 = Instantiate(warning_Block, new Vector3(leftMostX + 5, highestY + 3, 0), Quaternion.identity);
        SpriteRenderer r1 = block1.GetComponent<SpriteRenderer>();
        SpriteRenderer r2 = block2.GetComponent<SpriteRenderer>();


        for (int i = 0; i < 10; ++i)
        {
            r1.color = Color.red; r2.color = Color.red;
            yield return new WaitForSeconds(0.2f);

            r1.color = Color.grey; r2.color = Color.grey;
            yield return new WaitForSeconds(0.2f);
        }

        Destroy(block1);
        Destroy(block2);
    }

    void HandleCreateBlocks(int leftMostX, int highestY)
    {
        int targetY = Mathf.Clamp(highestY + 3, 0, Player1_TetrisBlock.height);
        GameObject block1 = SpawnMummyBlock(new Vector3(leftMostX + 2, targetY, 0));
        GameObject block2 = SpawnMummyBlock(new Vector3(leftMostX + 5, targetY, 0));

        if (leftMostX < Player1_TetrisBlock.width)
        {
            Player1_TetrisBlock.grid_1[leftMostX + 2, targetY] = block1.transform;
            Player1_TetrisBlock.grid_1[leftMostX + 5, targetY] = block2.transform;
        }
        else if (leftMostX > Player1_TetrisBlock.width)
        {
            Player2_TetrisBlock.grid_2[leftMostX + 2, targetY] = block1.transform;
            Player2_TetrisBlock.grid_2[leftMostX + 5, targetY] = block2.transform;
        }
    }

    void HandleDestroyBlocks(int leftMostX, int highestY)
    {
        int targetY = Mathf.Clamp(highestY + 3, 0, Player1_TetrisBlock.height);
        if (leftMostX < Player1_TetrisBlock.width)
        {
            if (Player1_TetrisBlock.grid_1[leftMostX + 2, targetY] != null) Destroy(Player1_TetrisBlock.grid_1[leftMostX + 2, targetY].gameObject);
            if (Player1_TetrisBlock.grid_1[leftMostX + 5, targetY] != null) Destroy(Player1_TetrisBlock.grid_1[leftMostX + 5, targetY].gameObject);
            Player1_TetrisBlock.grid_1[leftMostX + 2, targetY] = null;
            Player1_TetrisBlock.grid_1[leftMostX + 5, targetY] = null;
        }
        else if (leftMostX > Player1_TetrisBlock.width)
        {
            if (Player2_TetrisBlock.grid_2[leftMostX + 2, targetY] != null) Destroy(Player2_TetrisBlock.grid_2[leftMostX + 2, targetY].gameObject);
            if (Player2_TetrisBlock.grid_2[leftMostX + 5, targetY] != null) Destroy(Player2_TetrisBlock.grid_2[leftMostX + 5, targetY].gameObject);
            Player2_TetrisBlock.grid_2[leftMostX + 2, targetY] = null;
            Player2_TetrisBlock.grid_2[leftMostX + 5, targetY] = null;
        }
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
