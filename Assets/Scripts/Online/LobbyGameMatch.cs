using EasyTransition;
using Fusion;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyGameMatch : MonoBehaviour
{
    #region button
    [SerializeField] private GameObject PauseScreen;
    [SerializeField] private GameObject MatchUI;
    [SerializeField] private GameObject CreateUI;
    [SerializeField] private GameObject EnterUI;
    [SerializeField] private GameObject CreateUI_P2;
    [SerializeField] private GameObject OptionUI;

    [SerializeField] private TextMeshProUGUI Player1_P2_ready;
    [SerializeField] private TextMeshProUGUI Player2_P2_ready;
    [SerializeField] private TextMeshProUGUI ReadyButtonText;
    [SerializeField] private TextMeshProUGUI Player2RoomName;

    [SerializeField] private GameObject WaitingText;
    [SerializeField] private GameObject MatchText;
    [SerializeField] private GameObject WrongCodeText;
    [SerializeField] private GameObject Player2UIForP1;
    [SerializeField] private TextMeshProUGUI RoomCodeText;
    [SerializeField] private Button StartRoomButton;
    private string roomNumberCode;
    #endregion

    [SerializeField] TMP_InputField roomNameInput;
    private string roomNameCreate = null;
    private int choice = 0;

    private bool isP2Ready = false;
    private bool isSceneTransitionScheduled = false;
    private OnlineManager boundManager;

    private const int RoomReadyMessage = 10;
    private const int RoomStartMessage = 11;

    public TransitionSettings transition;

    // ===== PUN2 코드에 있었지만 실제로 어디서도 호출되지 않던 죽은 코드
    // (cachedRoomList / CheckIfRoomExists / FindAvailableJoinRoom / PrintRoom / OnRoomListUpdate)는
    // 정리하면서 제거했습니다. 필요해지면 다시 알려주세요. =====

    private void OnEnable()
    {
        TryBindOnlineManager();
    }

    private void Start()
    {
        TryBindOnlineManager();
    }

    private void Update()
    {
        if (boundManager == null)
            TryBindOnlineManager();
    }

    private void TryBindOnlineManager()
    {
        if (boundManager != null || OnlineManager.Instance == null) return;

        boundManager = OnlineManager.Instance;
        boundManager.OnConnectedToSession += HandleConnectedToSession;
        boundManager.OnConnectionFailed += HandleConnectionFailed;
        boundManager.OnPlayerJoinedSession += HandlePlayerJoined;
        boundManager.OnPlayerLeftSession += HandlePlayerLeft;
        boundManager.OnSessionAvailable += SubscribeSession;
        boundManager.OnCharacterSelectState += HandleLobbyState;
        SubscribeSession();
        if (StartRoomButton != null) StartRoomButton.interactable = false;
        Debug.Log("[LobbyGameMatch] OnlineManager events bound.");
    }

    private void OnDisable()
    {
        if (boundManager == null) return;
        boundManager.OnConnectedToSession -= HandleConnectedToSession;
        boundManager.OnConnectionFailed -= HandleConnectionFailed;
        boundManager.OnPlayerJoinedSession -= HandlePlayerJoined;
        boundManager.OnPlayerLeftSession -= HandlePlayerLeft;
        boundManager.OnSessionAvailable -= SubscribeSession;
        boundManager.OnCharacterSelectState -= HandleLobbyState;
        UnsubscribeSession();
        boundManager = null;
    }

    private void SubscribeSession()
    {
        var session = OnlineManager.Instance.Session;
        if (session == null) return;
        session.OnReadyToggled -= HandleReadyToggled;
        session.OnMoveSceneRequested -= HandleMoveSceneRequested;
        session.OnReadyToggled += HandleReadyToggled;
        session.OnMoveSceneRequested += HandleMoveSceneRequested;
    }

    private void UnsubscribeSession()
    {
        var session = OnlineManager.Instance.Session;
        if (session == null) return;
        session.OnReadyToggled -= HandleReadyToggled;
        session.OnMoveSceneRequested -= HandleMoveSceneRequested;
    }

    public void RandomMatchButton()
    {
        choice = 3;
        PauseScreen.SetActive(true);
        MatchUI.SetActive(true);
        OnlineManager.Instance.StartSharedSession(null);
    }

    public void CreateRoomButton()
    {
        PauseScreen.SetActive(true);
        CreateUI.SetActive(true);
        choice = 1;

        int roomNumber = Random.Range(1, 100000);
        roomNumberCode = roomNumber.ToString("D5");
        RoomCodeText.text = roomNumberCode;

        OnlineManager.Instance.StartSharedSession(roomNumberCode);
    }

    public void EnterRoomButton()
    {
        PauseScreen.SetActive(true);
        EnterUI.SetActive(true);
        choice = 2;
        // PUN2 버전은 여기서 미리 마스터 서버에 연결해뒀지만, Fusion은 세션을 특정하지 않고
        // "일단 연결만" 하는 개념이 없어서, 방 코드를 실제로 입력했을 때(CheckRoomCode)
        // 연결을 시도하도록 바꿨습니다.
    }

    public void CheckRoomCode()
    {
        roomNameCreate = roomNameInput.text.Trim();
        if (string.IsNullOrEmpty(roomNameCreate))
        {
            HandleConnectionFailed("Empty room code");
            return;
        }
        OnlineManager.Instance.StartSharedSession(roomNameCreate, mustExist: true);
    }

    private void HandleConnectionFailed(string reason)
    {
        if (choice == 2)
        {
            roomNameInput.text = "";
            WrongCodeText.SetActive(true);
            Invoke(nameof(OffWarningText), 1.5f);
        }
    }

    public void ReadyRoomGameP2()
    {
        if (choice != 2 || OnlineManager.Instance.IsMasterClient) return;
        OnlineManager.Instance.SendCharacterSelectState(RoomReadyMessage, 2, isP2Ready ? 0 : 1);
    }

    private void HandleLobbyState(int messageType, int playerSlot, int value)
    {
        if (messageType == RoomReadyMessage && playerSlot == 2)
        {
            isP2Ready = value != 0;
            if (Player1_P2_ready != null) Player1_P2_ready.text = isP2Ready ? "Ready" : "Not Ready";
            if (Player2_P2_ready != null) Player2_P2_ready.text = isP2Ready ? "Ready" : "Not Ready";
            if (ReadyButtonText != null) ReadyButtonText.text = isP2Ready ? "Unready" : "Ready";
            if (StartRoomButton != null)
                StartRoomButton.interactable = OnlineManager.Instance.IsMasterClient && isP2Ready;
        }
        else if (messageType == RoomStartMessage && value == 1 && !isSceneTransitionScheduled)
        {
            isSceneTransitionScheduled = true;
            Invoke(nameof(MoveToScene_CharacterSelct), 0.2f);
        }
    }

    private void HandleReadyToggled()
    {
        if (!isP2Ready)
        {
            if (OnlineManager.Instance.IsMasterClient) Player1_P2_ready.text = "Ready";
            else Player2_P2_ready.text = "Ready";
            isP2Ready = true;
            ReadyButtonText.text = "Unready";
        }
        else
        {
            if (OnlineManager.Instance.IsMasterClient) Player1_P2_ready.text = "Not Ready";
            else Player2_P2_ready.text = "Not Ready";
            isP2Ready = false;
            ReadyButtonText.text = "Ready";
        }
    }

    public void GameStartInRoom()
    {
        if (choice != 1 || !OnlineManager.Instance.IsMasterClient ||
            OnlineManager.Instance.ActivePlayerCount != 2 || !isP2Ready) return;

        OnlineManager.Instance.SendCharacterSelectState(RoomStartMessage, 1, 1);
    }

    private void OffWarningText()
    {
        WrongCodeText.SetActive(false);
    }

    public void OptionButton()
    {
        PauseScreen.SetActive(true);
        OptionUI.SetActive(true);
    }

    public void QuitButton()
    {
        LocalTwoPlayerMode.End();
        PvEMode.End();
        if (OnlineManager.Instance != null) OnlineManager.Instance.Disconnect();
        SceneManager.LoadScene("TItleScreen");
    }

    public void CancelButton()
    {
        if (OnlineManager.Instance.IsConnected) OnlineManager.Instance.Disconnect();
        choice = 0;
        PauseScreen.SetActive(false);
        MatchUI.SetActive(false);
        EnterUI.SetActive(false);
        CreateUI.SetActive(false);
        CreateUI_P2.SetActive(false);
        Player2UIForP1.SetActive(false);
        WaitingText.SetActive(true);
        MatchText.SetActive(false);
        OptionUI.SetActive(false);
        MainLobbyMenu.Instance?.ReturnToMainMenu();
    }

    private void HandleConnectedToSession()
    {
        SubscribeSession();

        if (choice == 3 && !OnlineManager.Instance.IsMasterClient)
        {
            WaitingText.SetActive(false);
            MatchText.SetActive(true);
        }
        else if (choice == 2)
        {
            Player2RoomName.text = roomNameCreate;
            roomNameInput.text = "";
            EnterUI.SetActive(false);
            CreateUI_P2.SetActive(true);
        }
    }

    private void HandlePlayerJoined(PlayerRef newPlayer)
    {
        SubscribeSession();
        Debug.Log($"[LobbyGameMatch] Player joined: {newPlayer}, choice={choice}, count={OnlineManager.Instance.ActivePlayerCount}, master={OnlineManager.Instance.IsMasterClient}");

        if (OnlineManager.Instance.ActivePlayerCount != 2) return;

        if (choice == 3 && !isSceneTransitionScheduled)
        {
            WaitingText.SetActive(false);
            MatchText.SetActive(true);
            isSceneTransitionScheduled = true;
            Debug.Log($"[LobbyGameMatch] Match complete. Scheduling local scene transition. choice={choice}, master={OnlineManager.Instance.IsMasterClient}");
            Invoke(nameof(MoveToScene_CharacterSelct), 0.5f);
        }
        else if (choice == 1 && OnlineManager.Instance.IsMasterClient)
        {
            Player2UIForP1.SetActive(true);
            if (StartRoomButton != null) StartRoomButton.interactable = isP2Ready;
        }
    }

    private void HandlePlayerLeft(PlayerRef otherPlayer)
    {
        if (OnlineManager.Instance.IsMasterClient && choice == 1)
        {
            Player2UIForP1.SetActive(false);
        }
    }

    private void MoveToScene_CharacterSelct()
    {
        if (OnlineManager.Instance.ActivePlayerCount != 2)
        {
            isSceneTransitionScheduled = false;
            return;
        }

        if (OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.Instance.CloseSession();
        }

        HandleMoveSceneRequested();
    }

    private void HandleMoveSceneRequested()
    {
        if (OnlineManager.Instance.ActivePlayerCount == 2)
        {
            TransitionManager.Instance().Transition("CharacterSelect", transition, 0);
        }
        else
        {
            Debug.Log("상대 플레이어가 방을 떠났습니다");
            CancelButton();
        }
    }
}
