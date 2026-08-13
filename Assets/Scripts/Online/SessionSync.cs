using System;
using Fusion;

/// <summary>
/// 로비/캐릭터 선택 화면에서 두 플레이어 사이에 오가는 "한 번성" 신호(레디 토글, 씬 전환,
/// 캐릭터 선택 결과, 게임 시작 카운트다운 트리거)를 방송하는 작은 네트워크 오브젝트입니다.
///
/// PUN2에서는 씬에 미리 박아둔 PhotonView로 RPC를 쐈지만, Fusion에서는 RPC를 보내려면
/// NetworkObject가 실제로 스폰되어 있어야 합니다. 세션이 시작되면 OnlineManager가
/// 이 오브젝트를 한 번 Runner.Spawn으로 만들어주고, 다른 스크립트는
/// OnlineManager.Instance.Session을 통해 이 오브젝트에 접근합니다.
///
/// [에디터 설정 필요]
/// 빈 GameObject를 만들어 NetworkObject + 이 컴포넌트를 붙이고 프리팹으로 저장한 뒤,
/// OnlineManager의 Session Sync Prefab 필드에 연결해주세요.
/// </summary>
public class SessionSync : NetworkBehaviour
{
    public event Action OnReadyToggled;
    public event Action OnMoveSceneRequested;
    public event Action<string> OnPlayer1CharacterSet;
    public event Action<string> OnPlayer2CharacterSet;
    public event Action OnCreateGridRequested;

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_ToggleReady()
    {
        OnReadyToggled?.Invoke();
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_MoveScene()
    {
        OnMoveSceneRequested?.Invoke();
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SetPlayer1Character(string nickName)
    {
        OnPlayer1CharacterSet?.Invoke(nickName);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_SetPlayer2Character(string nickName)
    {
        OnPlayer2CharacterSet?.Invoke(nickName);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_CreateGrid()
    {
        OnCreateGridRequested?.Invoke();
    }
}
