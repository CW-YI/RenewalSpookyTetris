using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Rebuilds the OnlineLobby entry menu without deleting the legacy art or room-flow UI.
/// The old image buttons are disabled; their LobbyGameMatch actions remain the source of truth.
/// </summary>
public sealed class MainLobbyMenu : MonoBehaviour
{
    private static readonly Color PanelColor = new Color(0.055f, 0.035f, 0.11f, 0.9f);
    private static readonly Color ButtonColor = new Color(0.22f, 0.105f, 0.34f, 0.98f);
    private static readonly Color ButtonHoverColor = new Color(0.42f, 0.2f, 0.58f, 1f);
    private static readonly Color AccentColor = new Color(0.78f, 0.44f, 1f, 1f);

    public static MainLobbyMenu Instance { get; private set; }

    [SerializeField] private LobbyGameMatch lobby;
    private TMP_FontAsset font;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject onlinePanel;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Button[] mainButtons;
    private bool isStartingLocal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallCurrentScene()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "OnlineLobby" || GameObject.Find("MainLobbyMenuRoot") != null) return;

        LocalTwoPlayerMode.End();
        Canvas canvas = FindAnyObjectByType<Canvas>();
        LobbyGameMatch lobbyController = FindAnyObjectByType<LobbyGameMatch>();
        if (canvas == null || lobbyController == null)
        {
            Debug.LogError("[MainLobbyMenu] OnlineLobby Canvas or LobbyGameMatch was not found.");
            return;
        }

        DisableLegacyEntryButtons(scene);
        GameObject root = new GameObject("MainLobbyMenuRoot", typeof(RectTransform), typeof(MainLobbyMenu));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        Stretch(rootRect);
        rootRect.SetAsLastSibling();

        MainLobbyMenu menu = root.GetComponent<MainLobbyMenu>();
        menu.lobby = lobbyController;
        menu.Build();
    }

    private static void DisableLegacyEntryButtons(Scene scene)
    {
        string[] names = { "CreateRoom", "EnterRoom", "RandomRoom", "Option", "Quit", "LocalTwoPlayerButton" };
        Button[] buttons = Resources.FindObjectsOfTypeAll<Button>();
        foreach (Button button in buttons)
        {
            if (button == null || button.gameObject.scene != scene) continue;
            foreach (string name in names)
            {
                if (button.gameObject.name != name) continue;
                button.gameObject.SetActive(false);
                break;
            }
        }
    }

    private void Awake()
    {
        Instance = this;
        ResolveSceneReferences();
    }

    private void ResolveSceneReferences()
    {
        if (lobby == null)
        {
            LobbyGameMatch[] lobbyControllers = Resources.FindObjectsOfTypeAll<LobbyGameMatch>();
            foreach (LobbyGameMatch controller in lobbyControllers)
            {
                if (controller == null || controller.gameObject.scene != gameObject.scene) continue;
                lobby = controller;
                break;
            }
        }

        if (mainPanel == null)
            mainPanel = FindDescendant("MainModePanel", "MainMenuPanel");
        if (onlinePanel == null)
            onlinePanel = FindDescendant("OnlineModePanel", "OnlineModeBlocker");
        if (statusText == null)
        {
            GameObject statusObject = FindDescendant("Status");
            if (statusObject != null) statusText = statusObject.GetComponent<TextMeshProUGUI>();
        }

        if (mainButtons == null || mainButtons.Length != 5 || HasMissingButton(mainButtons))
        {
            string[] sceneButtonNames =
            {
                "Online2PButton", "Offline2PButton", "BossModeButton", "OptionButton", "ExitButton"
            };
            Button[] recoveredButtons = new Button[sceneButtonNames.Length];
            for (int i = 0; i < sceneButtonNames.Length; i++)
            {
                GameObject buttonObject = FindDescendant(sceneButtonNames[i], "MenuButton_" + i);
                if (buttonObject != null) recoveredButtons[i] = buttonObject.GetComponent<Button>();
            }
            if (!HasMissingButton(recoveredButtons)) mainButtons = recoveredButtons;
        }
    }

    private GameObject FindDescendant(params string[] objectNames)
    {
        Transform[] descendants = GetComponentsInChildren<Transform>(true);
        foreach (Transform descendant in descendants)
        {
            foreach (string objectName in objectNames)
                if (descendant.name == objectName) return descendant.gameObject;
        }
        return null;
    }

    private static bool HasMissingButton(Button[] buttons)
    {
        if (buttons == null) return true;
        foreach (Button button in buttons)
            if (button == null) return true;
        return false;
    }

    private bool EnsureMenuUi()
    {
        ResolveSceneReferences();
        if (mainPanel != null && onlinePanel != null && statusText != null) return true;

        Debug.LogError(
            $"[MainLobbyMenu] Menu references are missing. mainPanel={mainPanel != null}, " +
            $"onlinePanel={onlinePanel != null}, statusText={statusText != null}", this);
        return false;
    }

    private bool EnsureLobby()
    {
        ResolveSceneReferences();
        if (lobby != null) return true;

        Debug.LogError("[MainLobbyMenu] LobbyGameMatch was not found in the OnlineLobby scene.", this);
        return false;
    }

    private void OnDestroy()
    {
        UnsubscribeLocalSession();
        if (Instance == this) Instance = null;
    }

    private void Build()
    {
        TextMeshProUGUI reference = FindAnyObjectByType<TextMeshProUGUI>();
        if (reference != null) font = reference.font;

        BuildMainPanel();
        BuildOnlinePanel();
        onlinePanel.SetActive(false);
    }

    private void BuildMainPanel()
    {
        mainPanel = CreatePanel("MainModePanel", transform, PanelColor);
        RectTransform panelRect = mainPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.68f, 0.5f);
        panelRect.anchorMax = new Vector2(0.68f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = new Vector2(0f, -8f);
        panelRect.sizeDelta = new Vector2(510f, 670f);

        TextMeshProUGUI title = CreateLabel("Title", mainPanel.transform, "SELECT MODE", 46f, AccentColor);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(470f, 70f));

        string[] labels = { "ONLINE 2P", "OFFLINE 2P", "BOSS MODE", "OPTIONS", "EXIT" };
        mainButtons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            Button button = CreateButton("MenuButton_" + i, mainPanel.transform, labels[i]);
            SetRect(button.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -160f - i * 88f), new Vector2(410f, 68f));
            mainButtons[i] = button;
        }

        mainButtons[0].onClick.AddListener(OpenOnlinePanel);
        mainButtons[1].onClick.AddListener(StartLocalMode);
        mainButtons[2].onClick.AddListener(ShowBossComingSoon);
        mainButtons[3].onClick.AddListener(OpenOptions);
        mainButtons[4].onClick.AddListener(QuitGame);

        statusText = CreateLabel("Status", mainPanel.transform, string.Empty, 24f, new Color(0.75f, 0.9f, 1f));
        SetRect(statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(450f, 48f));
    }

    private void BuildOnlinePanel()
    {
        onlinePanel = CreatePanel("OnlineModeBlocker", transform, new Color(0.015f, 0.008f, 0.025f, 0.76f));
        Stretch(onlinePanel.GetComponent<RectTransform>());
        onlinePanel.GetComponent<Image>().raycastTarget = true;

        GameObject card = CreatePanel("OnlineModeCard", onlinePanel.transform, new Color(0.095f, 0.055f, 0.16f, 0.99f));
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(640f, 540f);

        TextMeshProUGUI title = CreateLabel("Title", card.transform, "ONLINE MULTIPLAYER", 42f, AccentColor);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(560f, 70f));

        Button create = CreateButton("OnlineCreateRoom", card.transform, "CREATE ROOM");
        Button enter = CreateButton("OnlineEnterRoom", card.transform, "ENTER ROOM");
        Button quick = CreateButton("OnlineQuickMatch", card.transform, "QUICK MATCH");
        Button cancel = CreateButton("OnlineCancel", card.transform, "CANCEL");
        SetRect(create.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(450f, 72f));
        SetRect(enter.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(450f, 72f));
        SetRect(quick.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -348f), new Vector2(450f, 72f));
        SetRect(cancel.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -446f), new Vector2(230f, 58f));

        create.onClick.AddListener(CreateOnlineRoom);
        enter.onClick.AddListener(EnterOnlineRoom);
        quick.onClick.AddListener(StartQuickMatch);
        cancel.onClick.AddListener(CloseOnlinePanel);
    }

    public void OpenOnlinePanel()
    {
        if (!EnsureMenuUi()) return;
        statusText.text = string.Empty;
        mainPanel.SetActive(false);
        onlinePanel.SetActive(true);
        onlinePanel.transform.SetAsLastSibling();
    }

    public void CloseOnlinePanel()
    {
        if (!EnsureMenuUi()) return;
        onlinePanel.SetActive(false);
        mainPanel.SetActive(true);
    }

    public void CreateOnlineRoom()
    {
        if (!EnsureMenuUi() || !EnsureLobby()) return;
        OpenLegacyFlow(lobby.CreateRoomButton);
    }

    public void EnterOnlineRoom()
    {
        if (!EnsureMenuUi() || !EnsureLobby()) return;
        OpenLegacyFlow(lobby.EnterRoomButton);
    }

    public void StartQuickMatch()
    {
        if (!EnsureMenuUi() || !EnsureLobby()) return;
        OpenLegacyFlow(lobby.RandomMatchButton);
    }

    private void OpenLegacyFlow(UnityEngine.Events.UnityAction action)
    {
        onlinePanel.SetActive(false);
        mainPanel.SetActive(false);
        action?.Invoke();
    }

    public void OpenOptions()
    {
        if (!EnsureMenuUi() || !EnsureLobby()) return;
        mainPanel.SetActive(false);
        lobby.OptionButton();
    }

    public void ShowBossComingSoon()
    {
        if (!EnsureMenuUi()) return;
        statusText.text = "BOSS MODE  •  COMING SOON";
    }

    public void QuitGame()
    {
        if (OnlineManager.Instance != null)
        {
            if (!EnsureLobby()) return;
            lobby.QuitButton();
        }
        else Application.Quit();
    }

    public void ReturnToMainMenu()
    {
        if (!EnsureMenuUi()) return;
        onlinePanel.SetActive(false);
        mainPanel.SetActive(true);
        statusText.text = string.Empty;
        SetMainButtonsInteractable(true);
        isStartingLocal = false;
    }

    public void StartLocalMode()
    {
        if (!EnsureMenuUi()) return;
        if (isStartingLocal) return;
        if (OnlineManager.Instance == null)
        {
            statusText.text = "LOCAL SESSION MANAGER NOT FOUND";
            return;
        }

        isStartingLocal = true;
        SetMainButtonsInteractable(false);
        statusText.text = "PREPARING LOCAL 2P...";
        LocalTwoPlayerMode.Begin();
        OnlineManager.Instance.OnConnectedToSession += HandleLocalConnected;
        OnlineManager.Instance.OnConnectionFailed += HandleLocalConnectionFailed;
        OnlineManager.Instance.StartLocalTestSession();
    }

    private void HandleLocalConnected()
    {
        UnsubscribeLocalSession();
        SceneManager.LoadScene(LocalTwoPlayerMode.CharacterSelectScene);
    }

    private void HandleLocalConnectionFailed(string message)
    {
        UnsubscribeLocalSession();
        LocalTwoPlayerMode.End();
        isStartingLocal = false;
        SetMainButtonsInteractable(true);
        statusText.text = "FAILED TO START LOCAL 2P";
        Debug.LogError("[MainLobbyMenu] Failed to start local two-player mode: " + message);
    }

    private void UnsubscribeLocalSession()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= HandleLocalConnected;
        OnlineManager.Instance.OnConnectionFailed -= HandleLocalConnectionFailed;
    }

    private void SetMainButtonsInteractable(bool interactable)
    {
        if (mainButtons == null) return;
        foreach (Button button in mainButtons)
            if (button != null) button.interactable = interactable;
    }

    private GameObject CreatePanel(string objectName, Transform parent, Color color)
    {
        GameObject panel = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        Image image = panel.GetComponent<Image>();
        image.color = color;
        return panel;
    }

    private Button CreateButton(string objectName, Transform parent, string label)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        Image image = buttonObject.GetComponent<Image>();
        image.color = Color.white;

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = ButtonHoverColor;
        colors.pressedColor = new Color(0.15f, 0.07f, 0.24f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.42f, 0.42f, 0.48f, 0.65f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        button.colors = colors;

        TextMeshProUGUI text = CreateLabel("Label", buttonObject.transform, label, 29f, Color.white);
        Stretch(text.rectTransform);
        return button;
    }

    private TextMeshProUGUI CreateLabel(string objectName, Transform parent, string content, float size, Color color)
    {
        GameObject label = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(parent, false);
        TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
