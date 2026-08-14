using System;
using Fusion;

public class SessionSync : NetworkBehaviour
{
    public override void Spawned()
    {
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
    public event Action<int> OnP1UpdateTrashGauge;
    public event Action<int> OnP2UpdateTrashGauge;
    public event Action<string> OnShowResult;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_GarbageLinePlusFromPlayer2(int rows) => OnGarbageLinePlusFromPlayer2?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_GarbageLinePlusFromPlayer1(int rows) => OnGarbageLinePlusFromPlayer1?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player1RowUp(int rows) => OnPlayer1RowUp?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player2RowUp(int rows) => OnPlayer2RowUp?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player1InputOnGrid(int x, int y) => OnPlayer1InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Player2InputOnGrid(int x, int y) => OnPlayer2InputOnGrid?.Invoke(x, y);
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
    public event Action OnMummyActiveAbilityRequested;
    public event Action<int, int> OnMummyShowWarning;
    public event Action<int, int> OnMummyCreateBlocks;
    public event Action<int, int> OnMummyDestroyBlocks;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_SetBoolAsTrueP1() => OnMummySetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_SetBoolAsTrueP2() => OnMummySetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_BlockGrid(int player) => OnMummyBlockGrid?.Invoke(player);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_ActiveAbilityRequested() => OnMummyActiveAbilityRequested?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_ShowWarning(int leftMostX, int highestY) => OnMummyShowWarning?.Invoke(leftMostX, highestY);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_CreateBlocks(int leftMostX, int highestY) => OnMummyCreateBlocks?.Invoke(leftMostX, highestY);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Mummy_DestroyBlocks(int leftMostX, int highestY) => OnMummyDestroyBlocks?.Invoke(leftMostX, highestY);
    #endregion

    #region 캐릭터: Puppeteer
    public event Action OnPuppeteerSetBoolAsTrueP1;
    public event Action OnPuppeteerSetBoolAsTrueP2;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Puppeteer_SetBoolAsTrueP1() => OnPuppeteerSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Puppeteer_SetBoolAsTrueP2() => OnPuppeteerSetBoolAsTrueP2?.Invoke();
    #endregion

    #region 캐릭터: Witch
    public event Action OnWitchSetBoolAsTrueP1;
    public event Action OnWitchSetBoolAsTrueP2;
    public event Action<int, int> OnWitchPlayer1InputOnGrid;
    public event Action<int, int> OnWitchPlayer2InputOnGrid;
    public event Action<int> OnWitchP1CheckGarbageLine;
    public event Action<int> OnWitchP2CheckGarbageLine;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_SetBoolAsTrueP1() => OnWitchSetBoolAsTrueP1?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_SetBoolAsTrueP2() => OnWitchSetBoolAsTrueP2?.Invoke();
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_Player1InputOnGrid(int x, int y) => OnWitchPlayer1InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_Player2InputOnGrid(int x, int y) => OnWitchPlayer2InputOnGrid?.Invoke(x, y);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_P1CheckGarbageLine(int rows) => OnWitchP1CheckGarbageLine?.Invoke(rows);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_Witch_P2CheckGarbageLine(int rows) => OnWitchP2CheckGarbageLine?.Invoke(rows);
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
    public event Action<float, float> OnSyncP1Values;
    public event Action<float, float> OnSyncP2Values;

    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SyncP1Values(float piecesPerSecond, float linesPerMinute) => OnSyncP1Values?.Invoke(piecesPerSecond, linesPerMinute);
    [Rpc(RpcSources.All, RpcTargets.All)] public void RPC_SyncP2Values(float piecesPerSecond, float linesPerMinute) => OnSyncP2Values?.Invoke(piecesPerSecond, linesPerMinute);
    #endregion
}
