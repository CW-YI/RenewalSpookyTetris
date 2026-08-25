using EasyTransition;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SelectCharacter : MonoBehaviour
{
    #region before
    //private TextMeshPro Player1Character;
    //private TextMeshPro Player2Character;
    [SerializeField] private GameObject player1Ready;
    [SerializeField] private GameObject player2Ready;
    private bool player1_ready = false;
    private bool player2_ready = false;
    #endregion

    private bool sceneMove = false;

    [SerializeField] private TextMeshProUGUI TimerText;
    private float reaminTime = 60f;

    private string Player1Character = "Random";
    private string Player2Character = "Random";
    [SerializeField] private Button[] characterButtons;
    private int selectedP1 = -1;
    private int selectedP2 = -1;

    private string[] characterNames = { "Witch", "Puppeteer", "Mummy", "Ghost", "Goblin", "Dracula", "Zombie", "Random" };
    private int[] characterGauges = { 2, 6, 4, 6, 6, 8, 2, 0 };

    #region skillInfo
    private string[] characterActiveInfo = { "쓰레기 줄을 1줄 제거할 때마다 방어 게이지가 0.5 상승합니다. 방어 게이지는 최대 6까지 저장 가능합니다. 액티브 스킬 사용 시 방어 게이지를 모두 소모하여 방어 게이지 1당 피격 게이지를 1만큼 상쇄합니다.",
                                            "현재 선택된 블록을 분해하여 게임 판 가장 아래에서부터 빈 공간 4칸에 각각 채워 넣습니다.",
                                            "상대가 조작 중인 블록을 빼앗아 게임 판 위쪽에 방해 블록으로 고정합니다. 방해 블록은 상대가 블록을 3번 놓으면 사라집니다.",
                                            "상대방이 마지막으로 한 번에 제거한 줄 수만큼 상대에게 쓰레기 줄을 보냅니다." ,
                                            "Comming Soon",
                                            "자신의 쓰레기 줄 중에서 가장 아래에 있는 쓰레기 줄을 1줄 제거하고, 상대의 게임 판에 영구적인 쓰레기 줄을 1줄 생성합니다.",
                                            "Comming Soon",
                                            "랜덤으로 선택된 캐릭터의 액티브 스킬을 가집니다."
                                            };

    private string[] characterPassiveInfo = { "쓰레기 줄 10줄이 쌓인 상태로 게임을 시작합니다. 쓰레기 줄을 모두 제거하면 라운드에서 즉시 승리합니다.",
                                             "한 번에 서로 다른 색 블록 5종 이상을 포함하여 줄을 제거할 경우 상대에게 보내는 쓰레기 줄을 1줄 추가합니다.",
                                             "게임 판의 크기가 가로 8줄 x 세로 16줄 크기로 작아집니다.",
                                             "상대방이 마지막으로 한 번에 제거한 줄 수와 같은 수의 줄을 제거할 경우 상대에게 보내는 쓰레기 줄을 1줄 추가합니다.",
                                             "Comming Soon",
                                             "최초 1회 게임 오버 조건이 되었을 때 게임 오버가 되지 않고 맨 위에서부터 4줄의 블록을 모두 제거합니다.",
                                             "Comming Soon",
                                             "랜덤으로 선택된 캐릭터의 패시브 스킬을 가집니다."
                                             };

    private string[] pveCharacterActiveInfo = {
        "방어 게이지 1당 몬스터가 예약한 쓰레기 줄 1줄을 상쇄합니다. 상태이상은 막을 수 없습니다.",
        "현재 테트로미노를 4개 블록으로 분해해 아래쪽과 왼쪽 우선으로 빈칸을 메웁니다.",
        "2초 후 몬스터를 붕대로 봉인합니다. 일반몬은 5블록, 보스는 3블록 동안 공격이 멈춥니다.",
        "몬스터가 마지막으로 사용한 공격 위력 1~4와 같은 줄 피해를 되돌려줍니다.",
        "PvE 스킬 준비 중",
        "PvE 스킬 준비 중",
        "PvE 스킬 준비 중",
        "구현된 PvE 캐릭터 중 하나를 무작위로 선택합니다."
    };

    private string[] pveCharacterPassiveInfo = {
        "쓰레기 10줄을 모두 지우면 1회 대정화가 발동합니다. 일반몬은 즉시 처치, 보스는 최대 HP 25% 고정 피해를 받습니다.",
        "서로 다른 색 블록 5종 이상을 포함한 줄을 지우면 1줄 피해와 브레이크 1의 추가 타격이 발생합니다.",
        "8×16의 작은 판을 사용하며, 몬스터의 쓰레기 줄도 8칸 범위에 생성됩니다.",
        "마지막 몬스터 공격 위력과 같은 수의 줄을 지우면 1줄 추가 피해와 브레이크 1을 줍니다.",
        "PvE 스킬 준비 중",
        "PvE 스킬 준비 중",
        "PvE 스킬 준비 중",
        "구현된 PvE 캐릭터의 패시브를 가집니다."
    };
    #endregion
    private bool OpenInfo = false;


    #region playerImages
    [SerializeField] private Sprite[] characterNameImages;
    [SerializeField] private Sprite[] characterImages;
    [SerializeField] private Image P1Image;
    [SerializeField] private Image P2Image;
    [SerializeField] private Image P1NameImage;
    [SerializeField] private Image P2NameImage;
    #endregion

    [SerializeField] private TextMeshProUGUI readyButtonText;

    #region PvE background
    [SerializeField] private Image pveBackgroundImage;
    [SerializeField] private Sprite pveBackgroundSprite;
    #endregion

    [SerializeField] private GameObject LoadingScreen;
    [SerializeField] private GameObject CountDown;
    private bool timerOn = false;
    private bool hasSelectedChar = false;
    private bool buttonsInitialized = false;

    private const int SelectMessage = 1;
    private const int ReadyMessage = 2;

    #region info UI
    [SerializeField] private GameObject P1_infoUI;
    [SerializeField] TextMeshProUGUI P1_info_char_name;
    [SerializeField] TextMeshProUGUI P1_info_gauge;
    [SerializeField] TextMeshProUGUI P1_info_active;
    [SerializeField] TextMeshProUGUI P1_info_passive;

    [SerializeField] private GameObject P2_infoUI;
    [SerializeField] TextMeshProUGUI P2_info_char_name;
    [SerializeField] TextMeshProUGUI P2_info_gauge;
    [SerializeField] TextMeshProUGUI P2_info_active;
    [SerializeField] TextMeshProUGUI P2_info_passive;
    #endregion info UI

    public TransitionSettings transition;

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;

    void Awake()
    {
        // 배경 교체, Player2 UI 숨김, 타이머/준비 버튼 텍스트는 첫 프레임이 그려지기 전
        // (Start의 1초 지연보다 앞서)에 적용해야 PvP용 기본 화면이 잠깐 노출되는 것을 막을 수 있다.
        if (PvEMode.IsActive)
        {
            TimerText.text = "PvE";
            readyButtonText.text = "전투 시작";
            ConfigurePvECharacterSelect();
        }
    }

    void Start()
    {
        if (CountDown != null) CountDown.SetActive(false);
        Invoke(nameof(StartCharacterSelect), 1f);
    }

    private void OnEnable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnDisconnectedEvent += HandleDisconnected;
        OnlineManager.Instance.OnCharacterSelectState += HandleCharacterSelectState;
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnDisconnectedEvent -= HandleDisconnected;
        OnlineManager.Instance.OnCharacterSelectState -= HandleCharacterSelectState;
    }

    void HandleStartCharacterSelectRequested()
    {
        Invoke(nameof(StartCharacterSelect), 2f);
    }


    void StartCharacterSelect()
    {
        if (timerOn) return;
        timerOn = true;
        LoadingScreen.SetActive(false);
        if (PvEMode.IsActive) timerOn = false;
        else if (LocalTwoPlayerMode.IsActive) readyButtonText.text = "Player 1 Ready";
        CharacterButtonArray();
    }
    private void CharacterButtonArray()
    {
        if (buttonsInitialized) return;
        buttonsInitialized = true;
        for (int i = 0; i < characterButtons.Length; i++)
        {
            int index = i;
            characterButtons[i].onClick.AddListener(() => OnButtonClicked(index));
        }
    }

    void OnButtonClicked(int buttonIndex)
    {
        if (PvEMode.IsActive && !sceneMove)
        {
            HandlePlayer1Selected(buttonIndex);
            HandlePlayer1NameChange(buttonIndex);
            Player1Info(buttonIndex);
            return;
        }

        if (LocalTwoPlayerMode.IsActive && !sceneMove)
        {
            if (player2_ready) return;
            if (LocalTwoPlayerMode.SelectingPlayer == 1)
            {
                HandlePlayer1Selected(buttonIndex);
                HandlePlayer1NameChange(buttonIndex);
                Player1Info(buttonIndex);
            }
            else
            {
                HandlePlayer2Selected(buttonIndex);
                HandlePlayer2NameChange(buttonIndex);
                Player2Info(buttonIndex);
            }
            return;
        }

        if (OnlineManager.Instance == null) return;

        if (OnlineManager.Instance.IsMasterClient && !sceneMove)
        {
            OnlineManager.Instance.SendCharacterSelectState(SelectMessage, 1, buttonIndex);
            Player1Info(buttonIndex);
        }
        else if (!OnlineManager.Instance.IsMasterClient && !sceneMove)
        {
            OnlineManager.Instance.SendCharacterSelectState(SelectMessage, 2, buttonIndex);
            Player2Info(buttonIndex);
        }
    }

    private void HandleCharacterSelectState(int messageType, int playerSlot, int value)
    {
        if (messageType == SelectMessage && value >= 0 && value < characterButtons.Length)
        {
            if (playerSlot == 1)
            {
                HandlePlayer1Selected(value);
                HandlePlayer1NameChange(value);
            }
            else if (playerSlot == 2)
            {
                HandlePlayer2Selected(value);
                HandlePlayer2NameChange(value);
            }
        }
        else if (messageType == ReadyMessage)
        {
            if (playerSlot == 1) SetPlayer1Ready(value != 0);
            else if (playerSlot == 2) SetPlayer2Ready(value != 0);
        }
    }

    void Player1Info(int buttonIndex)
    {
        P1_info_char_name.text = Player1Character;
        P1_info_gauge.text = characterGauges[buttonIndex].ToString();
        P1_info_active.text = PvEMode.IsActive ? pveCharacterActiveInfo[buttonIndex] : characterActiveInfo[buttonIndex];
        P1_info_passive.text = PvEMode.IsActive ? pveCharacterPassiveInfo[buttonIndex] : characterPassiveInfo[buttonIndex];
    }
    void Player2Info(int buttonIndex)
    {
        P2_info_char_name.text = Player2Character;
        P2_info_gauge.text = characterGauges[buttonIndex].ToString();
        P2_info_active.text = characterActiveInfo[buttonIndex];
        P2_info_passive.text = characterPassiveInfo[buttonIndex];
    }

    void HandlePlayer1Selected(int buttonIndex)
    {
        if (selectedP1 != -1)
        {
            Outline[] previousOutlines = characterButtons[selectedP1].GetComponents<Outline>();
            previousOutlines[0].enabled = false;
        }

        Outline[] outlines = characterButtons[buttonIndex].GetComponents<Outline>();
        outlines[0].enabled = true;

        selectedP1 = buttonIndex;
    }

    void HandlePlayer2Selected(int buttonIndex)
    {
        if (selectedP2 != -1)
        {
            Outline[] previousOutlines = characterButtons[selectedP2].GetComponents<Outline>();
            previousOutlines[1].enabled = false;
        }

        Outline[] outlines = characterButtons[buttonIndex].GetComponents<Outline>();
        outlines[1].enabled = true;

        selectedP2 = buttonIndex;
    }

    void HandlePlayer1NameChange(int buttonIndex)
    {
        if (player1_ready)
        {
            player1Ready.SetActive(false);
            player1_ready = false;

            if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
            {
                if (player1_ready) readyButtonText.text = "Unready";
                else readyButtonText.text = "Ready";
            }
        }

        Player1Character = characterNames[buttonIndex];
        P1Image.sprite = characterImages[buttonIndex];
        P1NameImage.sprite = characterNameImages[buttonIndex];
    }

    void HandlePlayer2NameChange(int buttonIndex)
    {
        if (player2_ready)
        {
            player2Ready.SetActive(false);
            player2_ready = false;

            if (OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient)
            {
                if (player1_ready) readyButtonText.text = "Unready";
                else readyButtonText.text = "Ready";
            }
        }

        Player2Character = characterNames[buttonIndex];
        P2Image.sprite = characterImages[buttonIndex];
        P2NameImage.sprite = characterNameImages[buttonIndex];
    }
    void Update()
    {
        if (PvEMode.IsActive)
        {
            OpenInfo = Input.GetKey(KeyCode.Q);
            P1_infoUI.SetActive(OpenInfo);
            if (P2_infoUI != null) P2_infoUI.SetActive(false);
            return;
        }

        TryStartImmediately();

        if (timerOn)
        {
            if (reaminTime > 0)
            {
                reaminTime -= Time.deltaTime;
                TimerText.text = Mathf.CeilToInt(reaminTime).ToString();
            }
            else
            {
                TimerText.text = "0";
                timerOn = false;
                ChoiceRandomCharacter();
            }
        }

        if (OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
        {
            if (Input.GetKey(KeyCode.Q)) OpenInfo = true;
            else OpenInfo = false;

            if (LocalTwoPlayerMode.IsActive)
            {
                P1_infoUI.SetActive(OpenInfo && LocalTwoPlayerMode.SelectingPlayer == 1);
                P2_infoUI.SetActive(OpenInfo && LocalTwoPlayerMode.SelectingPlayer == 2);
            }
            else
            {
                if (OnlineManager.Instance.IsMasterClient) P1_infoUI.SetActive(OpenInfo);
                if (!OnlineManager.Instance.IsMasterClient) P2_infoUI.SetActive(OpenInfo);
            }
        }
    }

    public void ExitMatch()
    {
        OnlineManager.Instance?.Disconnect();
    }

    void HandleDisconnected()
    {
        // 네트워크가 끊길 때 호출되는 함수
        Debug.Log("Disconnected from Fusion session.");
    }


    public void readyButton()
    {
        if (PvEMode.IsActive)
        {
            if (selectedP1 < 0)
            {
                const int randomIndex = 7;
                HandlePlayer1Selected(randomIndex);
                HandlePlayer1NameChange(randomIndex);
                Player1Info(randomIndex);
            }

            ChoiceRandomCharacter();
            return;
        }

        if (LocalTwoPlayerMode.IsActive)
        {
            if (LocalTwoPlayerMode.SelectingPlayer == 1)
            {
                SetPlayer1Ready(true);
                LocalTwoPlayerMode.SelectingPlayer = 2;
                readyButtonText.text = "Player 2 Ready";
            }
            else if (!player2_ready)
            {
                SetPlayer2Ready(true);
                readyButtonText.text = "확정 완료";
            }
            return;
        }

        if (OnlineManager.Instance == null) return;

        if (OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.Instance.SendCharacterSelectState(ReadyMessage, 1, player1_ready ? 0 : 1);
        }
        else if (!OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.Instance.SendCharacterSelectState(ReadyMessage, 2, player2_ready ? 0 : 1);
        }
    }

    void HandlePlayer1ToReady()
    {
        SetPlayer1Ready(!player1_ready);
    }

    void HandlePlayer2ToReady()
    {
        SetPlayer2Ready(!player2_ready);
    }

    private void SetPlayer1Ready(bool ready)
    {
        player1_ready = ready;
        player1Ready.SetActive(ready);
        if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
            readyButtonText.text = ready ? "Unready" : "Ready";
        TryStartImmediately();
    }

    private void SetPlayer2Ready(bool ready)
    {
        player2_ready = ready;
        player2Ready.SetActive(ready);
        if (OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient)
            readyButtonText.text = ready ? "Unready" : "Ready";
        TryStartImmediately();
    }

    private void TryStartImmediately()
    {
        if (player1_ready && player2_ready && !sceneMove && !hasSelectedChar)
            ChoiceRandomCharacter();
    }


    private void MovetoNextScene()
    {
        // 참고: PhotonNetwork.AutomaticallySyncScene은 Fusion에서는 필요하지 않습니다.
        // 이 프로젝트는 각 클라이언트가 SessionSync RPC로 씬 전환을 알리고
        // 로컬에서 직접 씬을 로드하는 수동 방식을 사용합니다.
        string sceneName = PvEMode.IsActive
            ? PvEMode.GameScene
            : LocalTwoPlayerMode.IsActive ? LocalTwoPlayerMode.GameScene : "OnlineTetris";
        TransitionManager.Instance().Transition(sceneName, transition, 0);
        hasSelectedChar = true;
    }

    private void ChoiceRandomCharacter()
    {
        if (sceneMove) return;
        timerOn = false;
        sceneMove = true;
        StartCoroutine(ResolveRandomCharacters());
    }

    private IEnumerator ResolveRandomCharacters()
    {
        string[] characters = { "Ghost", "Mummy", "Puppeteer", "Witch", "Dracula" };
        bool pveSelection = PvEMode.IsActive;
        bool animatePlayer1 = IsRandomSelection(Player1Character);
        bool animatePlayer2 = !pveSelection && IsRandomSelection(Player2Character);
        string finalPlayer1 = Player1Character;
        string finalPlayer2 = Player2Character;

        if (animatePlayer1)
        {
            int index = GetDeterministicRandomIndex(1, characters.Length);
            finalPlayer1 = characters[index];
        }
        if (animatePlayer2)
        {
            int index = GetDeterministicRandomIndex(2, characters.Length);
            finalPlayer2 = characters[index];
        }

        // Fast swaps ease into slower ones, creating a roulette that resolves in under five seconds.
        if (animatePlayer1 || animatePlayer2)
        {
            const int previewSteps = 13;
            for (int step = 0; step < previewSteps; step++)
            {
                float progress = step / (previewSteps - 1f);
                // characters[]는 룰렛 후보 이름 목록의 로컬 인덱스이므로, SetCharacterPreview가
                // 기대하는 전역 characterNames[] 인덱스로 다시 매핑해야 한다. 과거엔 로컬 인덱스를
                // 그대로 넘겨서(0~4) 전역 배열의 0~4번(Witch~Goblin)을 가리키는 바람에 "Comming
                // Soon"인 Goblin이 섞여 나오고, 정작 후보에 있는 Dracula(전역 5번)는 미리보기에
                // 전혀 등장하지 않았다.
                if (animatePlayer1) SetCharacterPreview(1, ArrayIndexOfCharacter(characters[(step + 1) % characters.Length]));
                if (animatePlayer2) SetCharacterPreview(2, ArrayIndexOfCharacter(characters[(step + 3) % characters.Length]));

                float interval = Mathf.Lerp(0.06f, 0.38f, progress * progress);
                yield return new WaitForSecondsRealtime(interval);
            }
        }

        Player1Character = finalPlayer1;
        Player2Character = finalPlayer2;
        int finalPlayer1Index = ArrayIndexOfCharacter(finalPlayer1);
        int finalPlayer2Index = ArrayIndexOfCharacter(finalPlayer2);
        SetCharacterPreview(1, finalPlayer1Index);
        SetCharacterPreview(2, finalPlayer2Index);
        if (animatePlayer1) HandlePlayer1Selected(finalPlayer1Index);
        if (animatePlayer2) HandlePlayer2Selected(finalPlayer2Index);
        Debug.Log($"Random selection resolved: P1={Player1Character}, P2={Player2Character}");

        if (animatePlayer1 || animatePlayer2)
        {
            yield return StartCoroutine(PlaySelectionConfirmPulse(animatePlayer1, animatePlayer2));
            yield return new WaitForSecondsRealtime(0.35f);
        }

        if (pveSelection)
        {
            OnlineManager.LocalSelectedCharacterName = Player1Character;
        }
        else if (LocalTwoPlayerMode.IsActive)
        {
            LocalTwoPlayerMode.Player1Character = Player1Character;
            LocalTwoPlayerMode.Player2Character = Player2Character;
        }
        else if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.LocalSelectedCharacterName = Player1Character;
        }
        else if (OnlineManager.Instance != null && !OnlineManager.Instance.IsMasterClient)
        {
            OnlineManager.LocalSelectedCharacterName = Player2Character;
        }

        // 두 캐릭터 선택 결과를 모두에게 전파 -> 다음 씬의 StartGameMatch가 이 값을 구독해서 사용함
        MovetoNextScene();
    }

    private bool IsRandomSelection(string characterName)
    {
        if (characterName == "Random" || characterName == "Zombie" || characterName == "Goblin") return true;
        // 드라큘라는 온라인/오프라인 대전에서는 구현되어 있지만 보스 스테이지(PvE)에는 아직 없으므로,
        // PvE에서 선택된 경우에만 다른 캐릭터로 무작위 대체한다.
        if (characterName == "Dracula") return PvEMode.IsActive;
        return false;
    }

    private int ArrayIndexOfCharacter(string characterName)
    {
        for (int i = 0; i < characterNames.Length; i++)
            if (characterNames[i] == characterName) return i;
        return 7;
    }

    private void SetCharacterPreview(int player, int characterIndex)
    {
        if (characterIndex < 0 || characterIndex >= characterImages.Length ||
            characterIndex >= characterNameImages.Length) return;

        if (player == 1)
        {
            P1Image.sprite = characterImages[characterIndex];
            P1NameImage.sprite = characterNameImages[characterIndex];
        }
        else
        {
            P2Image.sprite = characterImages[characterIndex];
            P2NameImage.sprite = characterNameImages[characterIndex];
        }
    }

    private IEnumerator PlaySelectionConfirmPulse(bool pulsePlayer1, bool pulsePlayer2)
    {
        Vector3 player1Scale = P1Image.rectTransform.localScale;
        Vector3 player2Scale = P2Image.rectTransform.localScale;
        const float duration = 0.35f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float normalized = Mathf.Clamp01(elapsed / duration);
            float scale = 1f + Mathf.Sin(normalized * Mathf.PI) * 0.12f;
            if (pulsePlayer1) P1Image.rectTransform.localScale = player1Scale * scale;
            if (pulsePlayer2) P2Image.rectTransform.localScale = player2Scale * scale;
            yield return null;
        }

        if (pulsePlayer1) P1Image.rectTransform.localScale = player1Scale;
        if (pulsePlayer2) P2Image.rectTransform.localScale = player2Scale;
    }

    private int GetDeterministicRandomIndex(int playerSlot, int count)
    {
        string sessionName = OnlineManager.Instance?.Runner?.SessionInfo.Name ?? "offline";
        int hash = playerSlot * 397;
        for (int i = 0; i < sessionName.Length; i++)
            hash = unchecked(hash * 31 + sessionName[i]);
        return (hash & int.MaxValue) % count;
    }

    private void ConfigurePvECharacterSelect()
    {
        player2Ready.SetActive(false);
        P2Image.gameObject.SetActive(false);
        P2NameImage.gameObject.SetActive(false);
        P2_infoUI.SetActive(false);

        ApplyPvEBackground();

        string[] p2OnlyObjects =
        {
            "P2Background",
            "P2UI",
            "P2Select",
            "P2SkillExplain",
            "Player2UIName"
        };

        foreach (string objectName in p2OnlyObjects)
        {
            GameObject target = GameObject.Find(objectName);
            if (target != null) target.SetActive(false);
        }

        DisableDraculaForPvE();
    }

    // 캐릭터 선택 화면 배경을 PvE 전용 이미지로 교체하고, 전투 씬(PvEPrototypeController)에서도
    // 같은 이미지를 쓸 수 있도록 PvEMode에 전달한다.
    private void ApplyPvEBackground()
    {
        if (pveBackgroundSprite == null) return;

        if (pveBackgroundImage != null) pveBackgroundImage.sprite = pveBackgroundSprite;
        PvEMode.BackgroundSprite = pveBackgroundSprite;
    }

    // 드라큘라는 보스 스테이지(PvE)에는 아직 구현되어 있지 않으므로 선택 버튼을 잠근다.
    // 클릭/호버 확대를 막고, 버튼 모양 그대로 회색 오버레이를 덮어 비활성 상태임을 알린다.
    private void DisableDraculaForPvE()
    {
        int draculaIndex = ArrayIndexOfCharacter("Dracula");
        if (draculaIndex < 0 || draculaIndex >= characterButtons.Length) return;

        Button draculaButton = characterButtons[draculaIndex];
        if (draculaButton == null) return;

        draculaButton.interactable = false;

        LobbyButtonMotion motion = draculaButton.GetComponent<LobbyButtonMotion>();
        if (motion != null) motion.enabled = false;

        Image sourceImage = draculaButton.GetComponent<Image>();
        if (sourceImage == null) return;

        GameObject overlay = new GameObject("DraculaDisabledOverlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(draculaButton.transform, false);

        RectTransform overlayRect = (RectTransform)overlay.transform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayImage = overlay.GetComponent<Image>();
        overlayImage.sprite = sourceImage.sprite;
        overlayImage.type = sourceImage.type;
        overlayImage.preserveAspect = sourceImage.preserveAspect;
        overlayImage.color = new Color(0.3f, 0.3f, 0.3f, 0.85f);
        overlayImage.raycastTarget = true;

        overlay.transform.SetAsLastSibling();
    }
}
