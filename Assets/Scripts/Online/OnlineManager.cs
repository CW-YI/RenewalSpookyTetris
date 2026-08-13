using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

/// <summary>
/// Photon Fusion 2 NetworkRunner를 소유하고 세션 연결/매치메이킹을 담당하는 싱글턴입니다.
/// PUN2에서는 정적 클래스인 PhotonNetwork가 이 역할을 대신 해줬지만, Fusion은
/// NetworkRunner "인스턴스"를 직접 들고 있어야 하므로 이 클래스가 그 역할을 맡습니다.
///
/// 씬이 바뀌어도(로비 -> 캐릭터 선택 -> 게임) 살아있어야 하므로 DontDestroyOnLoad로 유지합니다.
/// 게임이 가장 먼저 로드되는 씬에 이 컴포넌트를 붙인 GameObject를 하나만 배치해주세요.
///
/// [에디터 설정 필요]
/// 빈 GameObject에 NetworkObject + SessionSync 컴포넌트를 붙여 프리팹으로 만든 뒤,
/// 아래 Session Sync Prefab 필드에 연결해주세요.
/// </summary>
public class OnlineManager : MonoBehaviour, INetworkRunnerCallbacks
{
    public static OnlineManager Instance { get; private set; }

    // 캐릭터 선택 씬(SelectCharacter.cs, 다음 단계에서 마이그레이션 예정)에서 로컬로 고른
    // 캐릭터 이름을 임시로 담아두는 곳입니다. PUN2에서는 PhotonNetwork.LocalPlayer.NickName을
    // 이 용도로 재사용했는데, Fusion에는 그런 자동 동기화 닉네임이 없어서 명시적으로 뒀습니다.
    public static string LocalSelectedCharacterName = "Random";

    public NetworkRunner Runner { get; private set; }

    [Tooltip("NetworkObject + SessionSync 컴포넌트가 붙은 프리팹을 연결하세요.")]
    [SerializeField] private NetworkPrefabRef sessionSyncPrefab;

    public SessionSync Session { get; private set; }

    [HideInInspector] public bool isReadyToStart = false;

    public event Action OnConnectedToSession;
    public event Action<string> OnConnectionFailed;
    public event Action OnDisconnectedEvent;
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
    /// - sessionName이 있고 mustExist=false면: 해당 이름의 세션에 참여하고, 없으면 그 이름으로 새로 생성합니다.
    /// - sessionName이 있고 mustExist=true면: 해당 이름의 세션이 없으면 실패로 처리합니다(방 코드 오입력 감지용).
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
            TrySpawnSessionSync();
            OnConnectedToSession?.Invoke();
        }
        else
        {
            Debug.Log($"[OnlineManager] Fusion 세션 시작 실패: {result.ShutdownReason}");
            OnConnectionFailed?.Invoke(result.ShutdownReason.ToString());
        }
    }

    private void TrySpawnSessionSync()
    {
        if (Session != null || !IsMasterClient || Runner == null) return;
        var obj = Runner.Spawn(sessionSyncPrefab, Vector3.zero, Quaternion.identity);
        Session = obj.GetComponent<SessionSync>();
    }

    public async void Disconnect()
    {
        if (Runner != null && Runner.IsRunning)
        {
            await Runner.Shutdown();
        }

        Session = null;
    }

    public void CloseSession()
    {
        if (Runner == null || !Runner.IsRunning) return;
        Runner.SessionInfo.IsOpen = false;
        Runner.SessionInfo.IsVisible = false;
    }

    public bool IsConnected => Runner != null && Runner.IsRunning;
    public bool IsMasterClient => Runner != null && Runner.IsSharedModeMasterClient;
    public int ActivePlayerCount => Runner != null ? Runner.ActivePlayers.Count() : 0;

    #region INetworkRunnerCallbacks
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        TrySpawnSessionSync(); // 마스터 입장에서 늦게 스폰됐을 경우를 대비한 안전장치
        OnPlayerJoinedSession?.Invoke(player);
    }
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) => OnPlayerLeftSession?.Invoke(player);
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) => OnDisconnectedEvent?.Invoke();
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) => OnDisconnectedEvent?.Invoke();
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
