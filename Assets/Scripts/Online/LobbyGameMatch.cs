using EasyTransition;
using Fusion;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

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
    private string roomNumberCode;
    #endregion

    [SerializeField] TMP_InputField roomNameInput;
    private string roomNameCreate = null;
    private int choice = 0;

    private bool isP2Ready = false;

    public TransitionSettings transition;

    // ===== PUN2 코드에 있었지만 실제로 어디서도 호출되지 않던 죽은 코드
    // (cachedRoomList / CheckIfRoomExists / FindAvailableJoinRoom / PrintRoom / OnRoomListUpdate)는
    // 정리하면서 제거했습니다. 필요해지면 다시 알려주세요. =====

    private void OnEnable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession += HandleConnectedToSession;
        OnlineManager.Instance.OnConnectionFailed += HandleConnectionFailed;
        OnlineManager.Instance.OnPlayerJoinedSession += HandlePlayerJoined;
        OnlineManager.Instance.OnPlayerLeftSession += HandlePlayerLeft;
        OnlineManager.Instance.OnSessionAvailable += SubscribeSession;
        SubscribeSession();
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= HandleConnectedToSession;
        OnlineManager.Instance.OnConnectionFailed -= HandleConnectionFailed;
        OnlineManager.Instance.OnPlayerJoinedSession -= HandlePlayerJoined;
        OnlineManager.Instance.OnPlayerLeftSession -= HandlePlayerLeft;
        OnlineManager.Instance.OnSessionAvailable -= SubscribeSession;
        UnsubscribeSession();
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
        if (OnlineManager.Instance.Session != null)
            OnlineManager.Instance.Session.RPC_ToggleReady();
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
        if (isP2Ready)
        {
            Invoke(nameof(MoveToScene_CharacterSelct), 1.5f);
        }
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
        OnlineManager.Instance.Disconnect();
        Application.Quit();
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

        if (OnlineManager.Instance.IsMasterClient && choice == 1)
        {
            Player2UIForP1.SetActive(true);
        }
        else if (OnlineManager.Instance.IsMasterClient && choice == 3)
        {
            WaitingText.SetActive(false);
            MatchText.SetActive(true);
            Invoke(nameof(MoveToScene_CharacterSelct), 1.5f);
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
        if (OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.Instance.CloseSession();
        }
        if (OnlineManager.Instance.Session != null)
            OnlineManager.Instance.Session.RPC_MoveScene();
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
