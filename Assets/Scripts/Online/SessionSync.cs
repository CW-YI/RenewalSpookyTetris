using System;
using Fusion;
using UnityEngine;

public class SessionSync : NetworkBehaviour
{
    public override void Spawned()
    {
        DontDestroyOnLoad(gameObject);
        OnlineManager.Instance?.RegisterSession(this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        OnlineManager.Instance?.UnregisterSession(this);
    }

    #region 로비 / 캐릭터 선택
    public event Action OnReadyToggled;
    public event Action OnMoveSceneRequested;
    public event Action<string> OnPlayer1CharacterSet;
    public event Action<string> OnPlayer2CharacterSet;
    public event Action OnCreateGridRequested;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_ToggleReady() => OnReadyToggled?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_MoveScene() => OnMoveSceneRequested?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SetPlayer1Character(string nickName) => OnPlayer1CharacterSet?.Invoke(nickName);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SetPlayer2Character(string nickName) => OnPlayer2CharacterSet?.Invoke(nickName);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_CreateGrid() => OnCreateGridRequested?.Invoke();
    #endregion

    #region 게임 플레이 (PvPLineController)
    public event Action<int> OnGarbageLinePlusFromPlayer2;
    public event Action<int> OnGarbageLinePlusFromPlayer1;
    public event Action<int> OnPlayer1RowUp;
    public event Action<int> OnPlayer2RowUp;
    public event Action<int, int> OnPlayer1InputOnGrid;
    public event Action<int, int> OnPlayer2InputOnGrid;
    public event Action<int, int> OnTetrominoSpawned;
    public event Action<int, int, float, float, float> OnTetrominoMoved;
    public event Action<int, int, int, int, int> OnTetrominoLockedCell;
    public event Action<int, int> OnTetrominoLineDeleted;
    public event Action<int, int> OnTetrominoLineDeletedImmediate;
    public event Action<int, int> OnGarbageRowAdded;
    public event Action<int> OnP1UpdateTrashGauge;
    public event Action<int> OnP2UpdateTrashGauge;
    public event Action<string> OnShowResult;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_GarbageLinePlusFromPlayer2(int rows) => OnGarbageLinePlusFromPlayer2?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_GarbageLinePlusFromPlayer1(int rows) => OnGarbageLinePlusFromPlayer1?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player1RowUp(int rows) => OnPlayer1RowUp?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player2RowUp(int rows) => OnPlayer2RowUp?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player1InputOnGrid(int x, int y) => OnPlayer1InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player2InputOnGrid(int x, int y) => OnPlayer2InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_TetrominoSpawned(int player, int index) => OnTetrominoSpawned?.Invoke(player, index);
    [Rpc(RpcSources.All, RpcTargets.All, Channel = RpcChannel.Unreliable)]
    public void RPC_TetrominoMoved(int player, int index, float x, float y, float rotation) => OnTetrominoMoved?.Invoke(player, index, x, y, rotation);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_TetrominoLockedCell(int player, int index, int cell, int x, int y) => OnTetrominoLockedCell?.Invoke(player, index, cell, x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_TetrominoLineDeleted(int player, int row) => OnTetrominoLineDeleted?.Invoke(player, row);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_TetrominoLineDeletedImmediate(int player, int row) => OnTetrominoLineDeletedImmediate?.Invoke(player, row);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_GarbageRowAdded(int player, int emptyX) => OnGarbageRowAdded?.Invoke(player, emptyX);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_P1UpdateTrashGauge(int rows) => OnP1UpdateTrashGauge?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_P2UpdateTrashGauge(int rows) => OnP2UpdateTrashGauge?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_ShowResult(string player) => OnShowResult?.Invoke(player);
    #endregion

    #region 캐릭터 공통 (GameCharacter)
    public event Action<float> OnUpdateGaugePlayer1;
    public event Action<float> OnUpdateGaugePlayer2;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_UpdateGaugePlayer1(float gauge) => OnUpdateGaugePlayer1?.Invoke(gauge);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_UpdateGaugePlayer2(float gauge) => OnUpdateGaugePlayer2?.Invoke(gauge);
    #endregion

    #region 캐릭터: Ghost
    public event Action OnGhostSetBoolAsTrueP1;
    public event Action OnGhostSetBoolAsTrueP2;
    public event Action<int> OnGhostSetNumberOfLinesP1;
    public event Action<int> OnGhostSetNumberOfLinesP2;
    public event Action OnGhostAddRowToPlayer1;
    public event Action OnGhostAddRowToPlayer2;
    public event Action<int> OnGhostUseSkillOnPlayer1;
    public event Action<int> OnGhostUseSkillOnPlayer2;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_SetBoolAsTrueP1() => OnGhostSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_SetBoolAsTrueP2() => OnGhostSetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_SetNumberOfLinesP1(int rows) => OnGhostSetNumberOfLinesP1?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_SetNumberOfLinesP2(int rows) => OnGhostSetNumberOfLinesP2?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_AddRowToPlayer1() => OnGhostAddRowToPlayer1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_AddRowToPlayer2() => OnGhostAddRowToPlayer2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_UseSkillOnPlayer1(int rows) => OnGhostUseSkillOnPlayer1?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Ghost_UseSkillOnPlayer2(int rows) => OnGhostUseSkillOnPlayer2?.Invoke(rows);
    #endregion

    #region 캐릭터: Mummy
    public event Action OnMummySetBoolAsTrueP1;
    public event Action OnMummySetBoolAsTrueP2;
    public event Action<int> OnMummyBlockGrid;
    public event Action<int> OnMummyActiveAbilityRequested;
    public event Action<int, int> OnMummyCaptureBlock;
    public event Action<int, int, int, int, int, int, int, int, int> OnMummyDecorateInstalled;
    public event Action<int, int, int, int, int, int, int, int, int> OnMummyActiveWarning;
    public event Action<int, int, int, int, int, int, int, int, int> OnMummyActiveExpired;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_SetBoolAsTrueP1() => OnMummySetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_SetBoolAsTrueP2() => OnMummySetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_BlockGrid(int player) => OnMummyBlockGrid?.Invoke(player);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_ActiveAbilityRequested(int player) => OnMummyActiveAbilityRequested?.Invoke(player);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_CaptureBlock(int attacker, int target) => OnMummyCaptureBlock?.Invoke(attacker, target);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_DecorateInstalled(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3) => OnMummyDecorateInstalled?.Invoke(target, x0, y0, x1, y1, x2, y2, x3, y3);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_ActiveWarning(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3) => OnMummyActiveWarning?.Invoke(target, x0, y0, x1, y1, x2, y2, x3, y3);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_ActiveExpired(int target, int x0, int y0, int x1, int y1, int x2, int y2, int x3, int y3) => OnMummyActiveExpired?.Invoke(target, x0, y0, x1, y1, x2, y2, x3, y3);
    #endregion

    #region 캐릭터: Puppeteer
    public delegate void PuppeteerActiveVisualHandler(
        int player,
        float sx0, float sy0, float sx1, float sy1, float sx2, float sy2, float sx3, float sy3,
        int dx0, int dy0, int dx1, int dy1, int dx2, int dy2, int dx3, int dy3);

    public event Action OnPuppeteerSetBoolAsTrueP1;
    public event Action OnPuppeteerSetBoolAsTrueP2;
    public event PuppeteerActiveVisualHandler OnPuppeteerActiveVisual;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Puppeteer_SetBoolAsTrueP1() => OnPuppeteerSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Puppeteer_SetBoolAsTrueP2() => OnPuppeteerSetBoolAsTrueP2?.Invoke();
    // 실제 그리드 재배치/줄삭제는 기존 RPC_TetrominoLockedCell/RPC_TetrominoLineDeleted로 이미
    // 양쪽에 동기화된다. 이 RPC는 그 결과에 맞춰 상대방 화면에서도 마리오네트 막대/붉은 실 연출을
    // 재생하기 위한 것으로, 소스(4개)와 목적지(4개) 좌표만 담아 순수하게 시각 연출만 트리거한다.
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Puppeteer_ActiveVisual(
        int player,
        float sx0, float sy0, float sx1, float sy1, float sx2, float sy2, float sx3, float sy3,
        int dx0, int dy0, int dx1, int dy1, int dx2, int dy2, int dx3, int dy3)
        => OnPuppeteerActiveVisual?.Invoke(player, sx0, sy0, sx1, sy1, sx2, sy2, sx3, sy3, dx0, dy0, dx1, dy1, dx2, dy2, dx3, dy3);
    #endregion

    #region 캐릭터: Witch
    public event Action OnWitchSetBoolAsTrueP1;
    public event Action OnWitchSetBoolAsTrueP2;
    public event Action<int, int> OnWitchPlayer1InputOnGrid;
    public event Action<int, int> OnWitchPlayer2InputOnGrid;
    public event Action<int, int> OnWitchActiveSweep;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_SetBoolAsTrueP1() => OnWitchSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_SetBoolAsTrueP2() => OnWitchSetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_Player1InputOnGrid(int x, int y) => OnWitchPlayer1InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_Player2InputOnGrid(int x, int y) => OnWitchPlayer2InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_ActiveSweep(int player, int blockedRows) => OnWitchActiveSweep?.Invoke(player, blockedRows);
    #endregion

    #region 캐릭터: Dracula
    public event Action OnDraculaSetBoolAsTrueP1;
    public event Action OnDraculaSetBoolAsTrueP2;
    public event Action<int, int, int> OnDraculaUseSkill;
    public event Action<int> OnDraculaPassiveTriggered;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Dracula_SetBoolAsTrueP1() => OnDraculaSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Dracula_SetBoolAsTrueP2() => OnDraculaSetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Dracula_UseSkill(int player, int targetRow, int emptyX) => OnDraculaUseSkill?.Invoke(player, targetRow, emptyX);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Dracula_PassiveTriggered(int player) => OnDraculaPassiveTriggered?.Invoke(player);
    #endregion

    #region 캐릭터 선택 (SelectCharacter)
    public event Action OnSelectCharStartRequested;
    public event Action<int> OnSelectCharPlayer1Selected;
    public event Action<int> OnSelectCharPlayer2Selected;
    public event Action<int> OnSelectCharPlayer1NameChanged;
    public event Action<int> OnSelectCharPlayer2NameChanged;
    public event Action OnSelectCharPlayer1ToReady;
    public event Action OnSelectCharPlayer2ToReady;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Start() => OnSelectCharStartRequested?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player1Selected(int buttonIndex) => OnSelectCharPlayer1Selected?.Invoke(buttonIndex);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player2Selected(int buttonIndex) => OnSelectCharPlayer2Selected?.Invoke(buttonIndex);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player1NameChange(int buttonIndex) => OnSelectCharPlayer1NameChanged?.Invoke(buttonIndex);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player2NameChange(int buttonIndex) => OnSelectCharPlayer2NameChanged?.Invoke(buttonIndex);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player1ToReady() => OnSelectCharPlayer1ToReady?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SelectChar_Player2ToReady() => OnSelectCharPlayer2ToReady?.Invoke();
    #endregion

    #region 결과 화면 (ResultScreen)
    public event Action<int, int, int, float, float> OnSyncP1Values;
    public event Action<int, int, int, float, float> OnSyncP2Values;
    public bool HasP1Result { get; private set; }
    public bool HasP2Result { get; private set; }
    public int P1Pieces { get; private set; } public int P1Lines { get; private set; } public int P1Skills { get; private set; }
    public int P2Pieces { get; private set; } public int P2Lines { get; private set; } public int P2Skills { get; private set; }
    public float P1Pps { get; private set; } public float P1Lpm { get; private set; }
    public float P2Pps { get; private set; } public float P2Lpm { get; private set; }

    public void ResetResultCache()
    {
        HasP1Result = false;
        HasP2Result = false;
        P1Pieces = P1Lines = P1Skills = 0;
        P2Pieces = P2Lines = P2Skills = 0;
        P1Pps = P1Lpm = 0f;
        P2Pps = P2Lpm = 0f;
    }

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SyncP1Values(int pieces, int lines, int skills, float piecesPerSecond, float linesPerMinute) { HasP1Result = true; P1Pieces = pieces; P1Lines = lines; P1Skills = skills; P1Pps = piecesPerSecond; P1Lpm = linesPerMinute; OnSyncP1Values?.Invoke(pieces, lines, skills, piecesPerSecond, linesPerMinute); }
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SyncP2Values(int pieces, int lines, int skills, float piecesPerSecond, float linesPerMinute) { HasP2Result = true; P2Pieces = pieces; P2Lines = lines; P2Skills = skills; P2Pps = piecesPerSecond; P2Lpm = linesPerMinute; OnSyncP2Values?.Invoke(pieces, lines, skills, piecesPerSecond, linesPerMinute); }
    #endregion
}
