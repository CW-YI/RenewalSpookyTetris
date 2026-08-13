using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

/// <summary>
/// Photon Fusion 2 NetworkRunner를 소유하고 세션 연결/매치메이킹을 담당하는 싱글턴입니다.
/// PUN2에서는 정적 클래스인 PhotonNetwork가 이 역할을 대신 해줬지만, Fusion은
/// NetworkRunner "인스턴스"를 직접 들고 있어야 하므로 이 클래스가 그 역할을 맡습니다.
///
/// 씬이 바뀌어도(로비 -> 캐릭터 선택 -> 게임) 살아있어야 하므로 DontDestroyOnLoad로 유지합니다.
/// 씬에 미리 배치해두거나, 게임 시작 시 가장 먼저 로드되는 씬에서 한 번만 존재하도록 해주세요.
/// </summary>
public class OnlineManager : MonoBehaviour, INetworkRunnerCallbacks
{
    public static OnlineManager Instance { get; private set; }

    public NetworkRunner Runner { get; private set; }

    [HideInInspector] public bool isReadyToStart = false;

    // LobbyGameMatch 등 다른 스크립트가 구독해서 UI를 갱신할 수 있도록 이벤트로 노출합니다.
    public event Action OnConnectedToSession;
    public event Action<string> OnConnectionFailed; // 방 코드가 잘못됐을 때 등
    public event Action<PlayerRef> OnPlayerJoinedSession;
    public event Action<PlayerRef> OnPlayerLeftSession;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// PUN2의 ConnectUsingSettings() + JoinLobby() + CreateRoom/JoinRoom/JoinRandomOrCreateRoom을
    /// 한 번의 호출로 대체합니다.
    ///
    /// - sessionName이 비어있으면: 열려있는 아무 세션에나 참여하고, 없으면 새로 생성합니다.
    ///   (기존 RandomMatchButton과 동일한 동작)
    /// - sessionName이 있고 mustExist=false면: 해당 이름의 세션에 참여하고, 없으면 그 이름으로 새로 생성합니다.
    ///   (기존 CreateRoomButton과 동일한 동작 - 방 코드를 만들어서 대기하는 쪽)
    /// - sessionName이 있고 mustExist=true면: 해당 이름의 세션이 없으면 실패로 처리합니다.
    ///   (기존 EnterRoomButton/CheckRoomCode의 "잘못된 코드" 감지와 동일한 동작)
    /// </summary>
    public async void StartSharedSession(string sessionName, bool mustExist = false)
    {
        if (Runner != null && Runner.IsRunning)
        {
            await Runner.Shutdown();
        }

        Runner = GetComponent<NetworkRunner>();
        if (Runner == null) Runner = gameObject.AddComponent<NetworkRunner>();
        Runner.ProvideInput = true;

        var args = new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = string.IsNullOrEmpty(sessionName) ? null : sessionName,
            PlayerCount = 2,
            EnableClientSessionCreation = !mustExist,
        };

        var result = await Runner.StartGame(args);

        if (result.Ok)
        {
            OnConnectedToSession?.Invoke();
        }
        else
        {
            Debug.Log($"[OnlineManager] Fusion 세션 시작 실패: {result.ShutdownReason}");
            OnConnectionFailed?.Invoke(result.ShutdownReason.ToString());
        }
    }

    public async void Disconnect()
    {
        if (Runner != null && Runner.IsRunning)
        {
            await Runner.Shutdown();
        }
    }

    public bool IsConnected => Runner != null && Runner.IsRunning;
    public bool IsMasterClient => Runner != null && Runner.IsSharedModeMasterClient;

    #region INetworkRunnerCallbacks
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) => OnPlayerJoinedSession?.Invoke(player);
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) => OnPlayerLeftSession?.Invoke(player);
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) => OnConnectionFailed?.Invoke(reason.ToString());
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    #endregion
}
