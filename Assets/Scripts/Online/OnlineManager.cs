using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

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
///
/// [로컬 테스트 모드]
/// 상대방 없이 혼자 테스트하고 싶으면 Auto Start Local Test On Play를 체크한 뒤,
/// 테스트하려는 씬(보통 실제 게임 씬)을 에디터에서 직접 열고 Play를 누르세요.
/// Fusion의 GameMode.Single(오프라인, Photon 서버 연결 없음)로 세션을 시작하고,
/// StartGameMatch가 상대방 캐릭터 동기화 없이 바로 양쪽 보드를 시작합니다.
///
/// [디버그용 로그]
/// 로컬 테스트가 어디서 멈추는지 추적하기 위해 임시로 Debug.Log를 여러 곳에 심어뒀습니다.
/// 문제 해결되면 지워도 됩니다.
/// </summary>
public class OnlineManager : MonoBehaviour, INetworkRunnerCallbacks
{
    // 로컬 테스트 시작 시 SelectCharacter 씬을 거치지 않고 바로 이 캐릭터로 스킬을 테스트하기 위한 목록입니다.
    // StartGameMatch.characterNames와 이름이 정확히 일치해야 합니다.
    public enum TestCharacter { Witch, Puppeteer, Mummy, Ghost, Random, Dracula }

    public static OnlineManager Instance { get; private set; }

    // 캐릭터 선택 씬(SelectCharacter.cs)에서 로컬로 고른 캐릭터 이름을 담아두는 곳입니다.
    // PUN2에서는 PhotonNetwork.LocalPlayer.NickName을 이 용도로 재사용했는데, Fusion에는
    // 그런 자동 동기화 닉네임이 없어서 명시적으로 뒀습니다.
    public static string LocalSelectedCharacterName = "Random";

    [Header("로컬 테스트")]
    [Tooltip("체크한 상태로 씬을 재생하면 매칭 과정 없이 바로 혼자 테스트 세션(GameMode.Single)을 시작합니다.")]
    [SerializeField] private bool autoStartLocalTestOnPlay = false;
    [Tooltip("로컬 테스트를 시작할 때 캐릭터 선택 씬을 거치지 않고 바로 이 캐릭터로 시작합니다. 내 그리드(Player1)에 이 캐릭터의 스킬이 곧바로 세팅됩니다.")]
    [SerializeField] private TestCharacter localTestCharacter = TestCharacter.Random;

    public static bool IsLocalTestMode { get; private set; }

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
    public event Action OnSessionAvailable;
    public event Action<int, int, int> OnCharacterSelectState;
    public event Action<int, int> OnGarbageRowReliable;

    private int startRequestVersion;
    private int reliableMessageSequence;
    private readonly Dictionary<int, int> reliableStateCache = new Dictionary<int, int>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleUnitySceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= HandleUnitySceneLoaded;
    }

    private void HandleUnitySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Runner != null && Runner.IsRunning) StartCoroutine(EnsureSessionAfterSceneLoad());
    }

    private System.Collections.IEnumerator EnsureSessionAfterSceneLoad()
    {
        yield return null;
        TrySpawnSessionSync();
    }

    private void Start()
    {
        Debug.Log($"[OnlineManager] Start() 호출됨. autoStartLocalTestOnPlay={autoStartLocalTestOnPlay}, Runner={(Runner == null ? "null" : "있음")}");
        if (autoStartLocalTestOnPlay && (Runner == null || !Runner.IsRunning))
        {
            LocalSelectedCharacterName = localTestCharacter.ToString();
            Debug.Log($"[OnlineManager] StartLocalTestSession() 호출 시작 (테스트 캐릭터: {LocalSelectedCharacterName})");
            StartLocalTestSession();
        }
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
        int requestVersion = ++startRequestVersion;
        bool isQuickMatch = string.IsNullOrWhiteSpace(sessionName);
        IsLocalTestMode = false;

        if (Runner != null)
        {
            if (Runner.IsRunning) await Runner.Shutdown();
            if (requestVersion != startRequestVersion || this == null) return;
        }

        Session = null;
        reliableStateCache.Clear();
        NetworkRunner runner = CreateRunner();

        var args = new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = string.IsNullOrEmpty(sessionName) ? null : sessionName,
            PlayerCount = 2,
            EnableClientSessionCreation = !mustExist,
            Config = GetNetworkConfig(),
        };

        Debug.Log($"[OnlineManager] 세션 요청: mode={(isQuickMatch ? "QuickMatch" : mustExist ? "JoinByCode" : "CreateByCode")}, name={args.SessionName ?? "<random>"}");
        var result = await runner.StartGame(args);
        if (requestVersion != startRequestVersion || this == null) return;

        // Shared mode's random join returns GameNotFound when there is no waiting
        // session. Quick Match must then create a visible session and wait for the
        // next random-join player. Named room entry must never use this fallback.
        if (!result.Ok && isQuickMatch && result.ShutdownReason == ShutdownReason.GameNotFound)
        {
            Session = null;
            runner = CreateRunner();
            args.SessionName = $"quick-{Guid.NewGuid():N}";
            args.EnableClientSessionCreation = true;

            Debug.Log($"[OnlineManager] Quick Match 대기 방 생성: {args.SessionName}");
            result = await runner.StartGame(args);
            if (requestVersion != startRequestVersion || this == null) return;
        }

        if (result.Ok)
        {
            Debug.Log($"[OnlineManager] 세션 연결 성공: name={runner.SessionInfo.Name}, region={runner.SessionInfo.Region}, master={runner.IsSharedModeMasterClient}");
            TrySpawnSessionSync();
            OnConnectedToSession?.Invoke();
        }
        else
        {
            Debug.Log($"[OnlineManager] Fusion 세션 시작 실패: {result.ShutdownReason}");
            OnConnectionFailed?.Invoke(result.ShutdownReason.ToString());
        }
    }

    /// <summary>
    /// 매칭 없이 혼자 테스트할 때 쓰는 진입점입니다. Photon 서버에 연결하지 않는
    /// Fusion GameMode.Single로 세션을 시작합니다. 이 모드에서는 스폰한 모든 오브젝트에
    /// 대해 HasStateAuthority가 항상 true이기 때문에, 기존에 짜둔
    /// "Object.HasStateAuthority면 움직인다" 같은 코드가 그대로 동작합니다.
    /// </summary>
    public async void StartLocalTestSession()
    {
        int requestVersion = ++startRequestVersion;
        Debug.Log("[OnlineManager] StartLocalTestSession() 진입");
        IsLocalTestMode = true;

        // 온라인 매치의 캐릭터 선택 캐시가 로컬 게임 시작 흐름에 섞이지 않게 한다.
        // 이 값이 남아 있으면 로컬 씬에서 온라인/로컬 카운트다운이 각각 예약될 수 있다.
        reliableStateCache.Clear();
        reliableMessageSequence = 0;

        if (Runner != null)
        {
            if (Runner.IsRunning)
            {
                Debug.Log("[OnlineManager] 기존 Runner 종료 대기(Shutdown) 중...");
                await Runner.Shutdown();
            }
            if (requestVersion != startRequestVersion || this == null) return;
        }

        Session = null;
        NetworkRunner runner = CreateRunner();

        var args = new StartGameArgs
        {
            GameMode = GameMode.Single,
        };

        Debug.Log("[OnlineManager] Runner.StartGame(Single) 호출 직전");
        var result = await runner.StartGame(args);
        if (requestVersion != startRequestVersion || this == null) return;
        Debug.Log($"[OnlineManager] Runner.StartGame 완료. Ok={result.Ok}, ShutdownReason={result.ShutdownReason}");

        if (result.Ok)
        {
            Debug.Log("[OnlineManager] 로컬 테스트 세션 시작 성공. TrySpawnSessionSync 호출");
            TrySpawnSessionSync();
            Debug.Log("[OnlineManager] OnConnectedToSession 이벤트 Invoke 직전 (구독자 수: " + (OnConnectedToSession?.GetInvocationList().Length ?? 0) + ")");
            OnConnectedToSession?.Invoke();
            Debug.Log("[OnlineManager] OnConnectedToSession 이벤트 Invoke 완료");
        }
        else
        {
            Debug.LogError($"[OnlineManager] 로컬 테스트 세션 시작 실패: {result.ShutdownReason}");
            OnConnectionFailed?.Invoke(result.ShutdownReason.ToString());
        }
    }

    private void TrySpawnSessionSync()
    {
        Debug.Log($"[OnlineManager] TrySpawnSessionSync 호출. Session={(Session == null ? "null" : "이미 있음")}, Runner={(Runner == null ? "null" : "있음")}, IsLocalTestMode={IsLocalTestMode}, IsMasterClient={IsMasterClient}, sessionSyncPrefab={sessionSyncPrefab}");
        if (Session != null || Runner == null) return;
        if (!IsLocalTestMode && !IsMasterClient) return; // Shared 모드에서는 마스터만 스폰

        var obj = Runner.Spawn(sessionSyncPrefab, Vector3.zero, Quaternion.identity);
        Debug.Log($"[OnlineManager] Runner.Spawn 결과: obj={(obj == null ? "null!! (sessionSyncPrefab이 비어있거나 스폰 실패)" : obj.name)}");

        if (obj == null)
        {
            Debug.LogError("[OnlineManager] SessionSync 스폰 실패 - OnlineManager 인스펙터의 'Session Sync Prefab' 필드를 확인하세요.");
            return;
        }

        RegisterSession(obj.GetComponent<SessionSync>());
        Debug.Log($"[OnlineManager] Session 컴포넌트 할당 결과: {(Session == null ? "null!! (프리팹에 SessionSync 컴포넌트가 없음)" : "정상")}");
    }

    private NetworkRunner CreateRunner()
    {
        var runnerObject = new GameObject("NetworkRunner");
        DontDestroyOnLoad(runnerObject);
        Runner = runnerObject.AddComponent<NetworkRunner>();
        Runner.ProvideInput = true;
        Runner.AddCallbacks(this);
        return Runner;
    }

    private NetworkProjectConfig GetNetworkConfig()
    {
        // Load the imported .fusion asset directly so the main editor and every MPPM
        // virtual player use the exact same prefab catalogue and prefab IDs.
        var configAsset = Resources.Load<NetworkProjectConfigAsset>("NetworkProjectConfigRuntime");
        if (configAsset == null)
            configAsset = Resources.Load<NetworkProjectConfigAsset>("NetworkProjectConfig");
        if (configAsset == null)
            throw new InvalidOperationException("Fusion NetworkProjectConfig 리소스를 로드할 수 없습니다.");

        return configAsset.Config;
    }

    public void RegisterSession(SessionSync session)
    {
        if (session == null || Session == session) return;
        Session = session;
        OnSessionAvailable?.Invoke();
    }

    public void UnregisterSession(SessionSync session)
    {
        if (Session == session) Session = null;
    }

    public async void Disconnect()
    {
        ++startRequestVersion;
        if (Runner != null && Runner.IsRunning)
        {
            await Runner.Shutdown();
        }

        Runner = null;
        Session = null;
        IsLocalTestMode = false;
    }

    public void CloseSession()
    {
        if (Runner == null || !Runner.IsRunning || IsLocalTestMode) return;
        Runner.SessionInfo.IsOpen = false;
        Runner.SessionInfo.IsVisible = false;
    }

    public bool IsConnected => Runner != null && Runner.IsRunning;

    // Single(로컬 테스트) 모드에서는 "마스터"라는 개념이 의미가 없어서 항상 true로 취급합니다.
    // (아래 CountDownToStartGame 등 일부 로직은 IsLocalTestMode를 따로 확인합니다.)
    public bool IsMasterClient => IsLocalTestMode || (Runner != null && Runner.IsSharedModeMasterClient);
    public int ActivePlayerCount => Runner != null ? Runner.ActivePlayers.Count() : 0;

    public void SendCharacterSelectState(int messageType, int playerSlot, int value)
    {
        if (Runner == null || !Runner.IsRunning) return;

        reliableStateCache[messageType * 10 + playerSlot] = value;
        OnCharacterSelectState?.Invoke(messageType, playerSlot, value);

        byte[] payload = { 1, (byte)messageType, (byte)playerSlot, (byte)value };
        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            if (player == Runner.LocalPlayer) continue;
            var key = ReliableKey.FromInts(0x4353454C, ++reliableMessageSequence, messageType, playerSlot);
            Runner.SendReliableDataToPlayer(player, key, payload);
        }
    }

    public bool TryGetReliableState(int messageType, int playerSlot, out int value)
    {
        return reliableStateCache.TryGetValue(messageType * 10 + playerSlot, out value);
    }

    public void SendGarbageRowReliable(int playerSlot, int emptyX)
    {
        if (Runner == null || !Runner.IsRunning) return;
        byte[] payload = { 2, (byte)playerSlot, (byte)emptyX, 0 };
        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            if (player == Runner.LocalPlayer) continue;
            var key = ReliableKey.FromInts(0x47415242, ++reliableMessageSequence, playerSlot, emptyX);
            Runner.SendReliableDataToPlayer(player, key, payload);
        }
    }

    #region INetworkRunnerCallbacks
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        TrySpawnSessionSync();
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
    public void OnSceneLoadDone(NetworkRunner runner) => TrySpawnSessionSync();
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
    {
        if (data.Length != 4) return;
        if (data[0] == 1)
        {
            reliableStateCache[data[1] * 10 + data[2]] = data[3];
            OnCharacterSelectState?.Invoke(data[1], data[2], data[3]);
        }
        else if (data[0] == 2)
        {
            OnGarbageRowReliable?.Invoke(data[1], data[2]);
        }
    }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    #endregion
}
