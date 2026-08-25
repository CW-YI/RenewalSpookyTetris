using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Dracula : MonoBehaviour
{
    private PvPLineController pvpLineController;

    public GameCharacter gameCharacter;
    public Animator animator_p1;
    public Animator animator_p2;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;
    private SessionSync subscribedSession;
    private bool initialized;
    private DraculaBatSkillVFX skillVfx;

    private static bool player1PassiveUsed;
    private static bool player2PassiveUsed;

    private void Awake()
    {
        skillVfx = GetComponent<DraculaBatSkillVFX>();
        if (skillVfx == null) skillVfx = gameObject.AddComponent<DraculaBatSkillVFX>();

        gameCharacter.player1_currentSkillGauge = 0f;
        gameCharacter.player2_currentSkillGauge = 0f;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start()
    {
        pvpLineController = FindAnyObjectByType<PvPLineController>();

        PvPLineController.OnGarbageLinesAddedToPlayer1 += HandleDamageP1;
        PvPLineController.OnGarbageLinesAddedToPlayer2 += HandleDamageP2;
        Player1_TetrisBlock.OnGameOver += HandlePlayer1GameOver;
        Player2_TetrisBlock.OnGameOver += HandlePlayer2GameOver;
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
        session.OnDraculaSetBoolAsTrueP1 += HandleSetBoolAsTrueP1;
        session.OnDraculaSetBoolAsTrueP2 += HandleSetBoolAsTrueP2;
        session.OnDraculaUseSkill += HandleUseSkill;
        session.OnDraculaPassiveTriggered += HandlePassiveTriggered;
    }

    private void UnsubscribeSession()
    {
        if (subscribedSession == null) return;
        subscribedSession.OnDraculaSetBoolAsTrueP1 -= HandleSetBoolAsTrueP1;
        subscribedSession.OnDraculaSetBoolAsTrueP2 -= HandleSetBoolAsTrueP2;
        subscribedSession.OnDraculaUseSkill -= HandleUseSkill;
        subscribedSession.OnDraculaPassiveTriggered -= HandlePassiveTriggered;
        subscribedSession = null;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        PvPLineController.OnGarbageLinesAddedToPlayer1 -= HandleDamageP1;
        PvPLineController.OnGarbageLinesAddedToPlayer2 -= HandleDamageP2;
        Player1_TetrisBlock.OnGameOver -= HandlePlayer1GameOver;
        Player2_TetrisBlock.OnGameOver -= HandlePlayer2GameOver;
        gameCharacter.player1_skill_8 = false;
        gameCharacter.player2_skill_8 = false;
        gameCharacter.player1_currentSkillGauge = 0f;
        gameCharacter.player2_currentSkillGauge = 0f;
    }

    // 쓰레기 줄을 받아 판이 실제로 밀려 올라간 시점(줄 수 무관 1회)에 피격 모션을 재생한다.
    private void HandleDamageP1(int numberOfLines) { if (animator_p1 != null) animator_p1.SetTrigger("Damage"); }
    private void HandleDamageP2(int numberOfLines) { if (animator_p2 != null) animator_p2.SetTrigger("Damage"); }

    // Player1이 게임오버되면 Player2가 승리, 그 반대도 마찬가지다.
    private void HandlePlayer1GameOver() { if (animator_p2 != null) animator_p2.SetTrigger("Win"); }
    private void HandlePlayer2GameOver() { if (animator_p1 != null) animator_p1.SetTrigger("Win"); }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "OnlineTetris" && scene.name != LocalTwoPlayerMode.GameScene) return;
        initialized = false;
        player1PassiveUsed = false;
        player2PassiveUsed = false;
    }

    private void Initialize()
    {
        if (OnlineManager.Instance == null) return;

        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.IsCharacter(1, "Dracula")) Session?.RPC_Dracula_SetBoolAsTrueP1();
            if (LocalTwoPlayerMode.IsCharacter(2, "Dracula")) Session?.RPC_Dracula_SetBoolAsTrueP2();
            pvpLineController = FindAnyObjectByType<PvPLineController>();
            return;
        }

        if (OnlineManager.Instance.IsMasterClient)
        {
            if (OnlineManager.LocalSelectedCharacterName == "Dracula") Session?.RPC_Dracula_SetBoolAsTrueP1();
        }
        else
        {
            if (OnlineManager.LocalSelectedCharacterName == "Dracula") Session?.RPC_Dracula_SetBoolAsTrueP2();
        }

        pvpLineController = FindAnyObjectByType<PvPLineController>();
    }

    public void PreparePassiveForIntro()
    {
        if (initialized) return;
        Initialize();
        initialized = true;
    }

    void HandleSetBoolAsTrueP1() => gameCharacter.ConfigureSkill(1, 8f, 8);
    void HandleSetBoolAsTrueP2() => gameCharacter.ConfigureSkill(2, 8f, 8);

    void Update()
    {
        if (subscribedSession == null) SubscribeSession();
        StartGameMatch match = FindAnyObjectByType<StartGameMatch>();
        if (match?.gameStarted == true) PreparePassiveForIntro();
        if (match == null || !match.gameStarted) return;
        Dracula_ActiveAbility();
    }

    #region 액티브 스킬: 자신의 최하단 쓰레기 줄 제거 + 상대에게 영구 쓰레기 줄 생성
    private void Dracula_ActiveAbility()
    {
        if (OnlineManager.Instance == null) return;

        if (LocalTwoPlayerMode.IsActive)
        {
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(1))) TryUseLocalActive(1);
            if (Input.GetKeyDown(LocalTwoPlayerMode.ActiveSkillKey(2))) TryUseLocalActive(2);
            return;
        }

        if (Input.GetKeyDown(KeyCode.A))
        {
            if (OnlineManager.Instance.IsMasterClient)
            {
                if (OnlineManager.LocalSelectedCharacterName == "Dracula") TryUseActive(1);
            }
            else
            {
                if (OnlineManager.LocalSelectedCharacterName == "Dracula") TryUseActive(2);
            }
        }
    }

    private void TryUseLocalActive(int player)
    {
        if (!LocalTwoPlayerMode.IsCharacter(player, "Dracula")) return;
        TryUseActive(player);
    }

    private void TryUseActive(int player)
    {
        float current = player == 1 ? gameCharacter.player1_currentSkillGauge : gameCharacter.player2_currentSkillGauge;
        float maximum = player == 1 ? gameCharacter.player1_maxSkillGauge : gameCharacter.player2_maxSkillGauge;
        if (current < maximum)
        {
            Debug.Log($"Dracula P{player}: Not enough skill gauge");
            return;
        }

        int targetRow = FindBottomGarbageRow(player);
        if (targetRow < 0)
        {
            Debug.Log($"Dracula P{player}: No garbage row to remove");
            return;
        }

        if (player == 1) Player1_TetrisBlock.numberOfActiveSkillUsed += 1;
        else Player2_TetrisBlock.numberOfActiveSkillUsed += 1;

        Session?.RPC_Dracula_UseSkill(player, targetRow);
    }

    private void HandleUseSkill(int player, int targetRow)
    {
        int opponent = player == 1 ? 2 : 1;
        if (pvpLineController == null) pvpLineController = FindAnyObjectByType<PvPLineController>();

        List<Vector3> sourcePositions = CollectRowPositions(player, targetRow);
        List<Vector3> targetPositions = CollectFullRowLandingPositions(opponent);
        gameCharacter.ConsumeSkillGauge(player);

        Animator animator = player == 1 ? animator_p1 : animator_p2;
        if (animator != null) animator.SetTrigger("Attack");

        // 자신의 쓰레기 줄이 박쥐떼로 흩어져 상대 판으로 날아간 뒤 그 자리에서 다시 줄로 뭉치는 연출.
        // 실제 그리드 변경(줄 제거/생성)은 연출 타이밍에 맞춰 콜백으로 호출된다.
        skillVfx.PlayActive(
            player,
            opponent,
            sourcePositions,
            targetPositions,
            () => RemoveGarbageRow(player, targetRow),
            () =>
            {
                // 상대 판에는 빈 칸 없이 완전히 채워진 영구 쓰레기 줄을 생성한다 (일반 공격 쓰레기 줄과 구분).
                pvpLineController?.ApplyFullGarbageRow(opponent);
            },
            animator != null ? animator.transform : null);
    }

    private static List<Vector3> CollectRowPositions(int player, int row)
    {
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        List<Vector3> positions = new List<Vector3>();
        if (grid == null || row < 0) return positions;

        for (int x = left; x <= right; x++)
            if (grid[x, row] != null) positions.Add(grid[x, row].position);
        return positions;
    }

    private static List<Vector3> CollectFullRowLandingPositions(int player)
    {
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        List<Vector3> positions = new List<Vector3>();
        for (int x = left; x <= right; x++) positions.Add(new Vector3(x, bottom, 0f));
        return positions;
    }

    private static int FindBottomGarbageRow(int player)
    {
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int bottom = player == 1 ? Player1_TetrisBlock.bottomHeight : Player2_TetrisBlock.bottomHeight;
        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        if (grid == null) return -1;

        for (int y = bottom; y < top; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (grid[x, y] != null && grid[x, y].gameObject.CompareTag("Garbage")) return y;
            }
        }
        return -1;
    }

    private static void RemoveGarbageRow(int player, int row)
    {
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        if (grid == null || row < 0) return;

        for (int x = left; x <= right; x++)
        {
            if (grid[x, row] != null)
            {
                Destroy(grid[x, row].gameObject);
                grid[x, row] = null;
            }
        }

        for (int y = row; y < top; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (grid[x, y + 1] != null)
                {
                    grid[x, y] = grid[x, y + 1];
                    grid[x, y + 1] = null;
                    grid[x, y].position -= Vector3.up;
                }
            }
        }
    }
    #endregion

    #region 패시브: 최초 1회 게임오버 무효화 + 상단 4줄 제거
    // Player1_TetrisBlock/Player2_TetrisBlock의 Update()에서 게임오버를 확정 짓기 직전에 호출된다.
    // true를 반환하면 그 프레임의 게임오버 처리가 취소된다.
    // currentPiece: 지금 조작 중이던(아직 그리드에 잠기지 않은) 조각. 연출에 함께 포함시키고
    //               제거해야 "블록 흔적"이 남지 않는다.
    // onRevivalComplete: 연출이 끝난 뒤 호출된다 (새 조각 스폰 등 후속 처리용).
    public static bool TryConsumePassive(int player, GameObject currentPiece, Action onRevivalComplete)
    {
        if (player == 1)
        {
            if (player1PassiveUsed || !LocalTwoPlayerMode.IsCharacter(1, "Dracula")) return false;
            player1PassiveUsed = true;
        }
        else
        {
            if (player2PassiveUsed || !LocalTwoPlayerMode.IsCharacter(2, "Dracula")) return false;
            player2PassiveUsed = true;
        }

        Debug.Log($"[Dracula] P{player} 패시브(부활) 발동 - 상단 4줄 제거 후 게임 계속");

        Dracula instance = FindAnyObjectByType<Dracula>();
        List<DraculaBatSkillVFX.MeltGroup> groups = BuildRevivalMeltGroups(player, currentPiece);

        if (instance != null && instance.skillVfx != null)
        {
            instance.skillVfx.PlayRevivalVfx(player, groups, onRevivalComplete);
        }
        else
        {
            foreach (var group in groups) group.OnCleared?.Invoke();
            onRevivalComplete?.Invoke();
        }

        OnlineManager.Instance?.Session?.RPC_Dracula_PassiveTriggered(player);
        return true;
    }

    private void HandlePassiveTriggered(int player)
    {
        if (!IsRemoteGrid(player)) return;
        if (player == 1) player1PassiveUsed = true;
        else player2PassiveUsed = true;

        List<DraculaBatSkillVFX.MeltGroup> groups = BuildRevivalMeltGroups(player, null);
        if (skillVfx != null)
        {
            skillVfx.PlayRevivalVfx(player, groups, null);
        }
        else
        {
            foreach (var group in groups) group.OnCleared?.Invoke();
        }
    }

    private static bool IsRemoteGrid(int player)
    {
        if (LocalTwoPlayerMode.IsActive) return false;
        if (OnlineManager.Instance == null) return false;
        return player == 1 ? !OnlineManager.Instance.IsMasterClient : OnlineManager.Instance.IsMasterClient;
    }

    // top(height)은 화면에 보이지 않는 게임오버 판정용 오버플로우 줄이라 "위에서 4줄"에는 포함하지 않는다.
    // 실제로 눈에 보이는 맨 위 4줄(top-1 ~ top-4)을 대상으로 하되, 게임오버 판정을 실제로 해제하기 위해
    // 오버플로우 줄(top)도 함께 다룬다.
    // 그룹 순서: (조작 중이던 조각) -> top -> top-1 -> ... -> top-4. 연출에서 이 순서대로 위에서 아래로
    // 흘러내리며, 각 그룹이 화면에서 사라지는 순간에 맞춰 실제 그리드도 그 그룹만큼만 정리된다.
    private static List<DraculaBatSkillVFX.MeltGroup> BuildRevivalMeltGroups(int player, GameObject currentPiece)
    {
        List<DraculaBatSkillVFX.MeltGroup> groups = new List<DraculaBatSkillVFX.MeltGroup>();

        if (currentPiece != null)
        {
            List<Vector3> piecePositions = new List<Vector3>();
            foreach (Transform child in currentPiece.transform) piecePositions.Add(child.position);
            if (piecePositions.Count > 0)
            {
                groups.Add(new DraculaBatSkillVFX.MeltGroup
                {
                    Positions = piecePositions,
                    OnCleared = () => Destroy(currentPiece)
                });
            }
        }

        int top = player == 1 ? Player1_TetrisBlock.height : Player2_TetrisBlock.height;
        for (int row = top; row >= top - 4; row--)
        {
            int capturedRow = row;
            List<Vector3> rowPositions = CollectRowPositions(player, row);
            if (rowPositions.Count == 0) continue;
            groups.Add(new DraculaBatSkillVFX.MeltGroup
            {
                Positions = rowPositions,
                OnCleared = () => ClearSingleRow(player, capturedRow)
            });
        }

        return groups;
    }

    private static void ClearSingleRow(int player, int row)
    {
        Transform[,] grid = player == 1 ? Player1_TetrisBlock.grid_1 : Player2_TetrisBlock.grid_2;
        int left = player == 1 ? Player1_TetrisBlock.leftMostXAxis : Player2_TetrisBlock.leftMostXAxis;
        int right = player == 1 ? Player1_TetrisBlock.width : Player2_TetrisBlock.width;
        if (grid == null) return;

        for (int x = left; x <= right; x++)
        {
            if (grid[x, row] != null)
            {
                Destroy(grid[x, row].gameObject);
                grid[x, row] = null;
            }
        }
    }

    // 매치/라운드가 새로 시작될 때 StartGameMatch.ResetMatchValues()에서 호출된다.
    // 씬을 다시 로드하지 않고 같은 씬 안에서 라운드만 재시작하는 경우에도 패시브를 다시 쓸 수 있어야 한다.
    public static void ResetPassiveState()
    {
        player1PassiveUsed = false;
        player2PassiveUsed = false;
    }
    #endregion
}
