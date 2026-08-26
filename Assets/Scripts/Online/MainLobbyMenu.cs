using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Drives the OnlineLobby entry menu that is baked into the scene (MainLobbyMenuRoot).
/// Clicking "Online 2P" slides Offline/BossMode out to the left and Setting/Quit out to
/// the right, while Create/Enter/Quick Match slide in together as a column on the right;
/// clicking it again (or returning from a room flow) reverses the exact same animation.
/// </summary>
public sealed class MainLobbyMenu : MonoBehaviour
{
    private static readonly Color OnlineActiveColor = new Color(1f, 0.85f, 0.5f, 1f);
    private const float SlideDistance = 1400f;
    private const float SlideDuration = 0.32f;
    private const float RightColumnSpacing = 320f;

    public static MainLobbyMenu Instance { get; private set; }

    [SerializeField] private LobbyGameMatch lobby;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Button[] mainButtons;
    [SerializeField] private Button onlineCreateRoomButton;
    [SerializeField] private Button onlineEnterRoomButton;
    [SerializeField] private Button onlineQuickMatchButton;
    [SerializeField] private GameGuidePanel guidePanel;

    private bool isStartingLocal;
    private bool isStartingBoss;
    private bool onlineModeActive;
    private bool transitionCached;
    private Coroutine transitionRoutine;

    private RectTransform offlineRT, bossRT, guideRT, optionRT, exitRT, createRT, enterRT, quickRT;
    private CanvasGroup offlineCG, bossCG, guideCG, optionCG, exitCG, createCG, enterCG, quickCG;
    private Vector2 offlineHome, bossHome, guideHome, optionHome, exitHome, createHome, enterHome, quickHome;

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
        if (scene.name != "OnlineLobby") return;

        LocalTwoPlayerMode.End();
        DisableLegacyEntryButtons(scene);

        if (GameObject.Find("MainLobbyMenuRoot") == null)
            Debug.LogError("[MainLobbyMenu] MainLobbyMenuRoot was not found in the OnlineLobby scene.");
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
        EnsureTransitionCache();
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
        if (statusText == null)
        {
            GameObject statusObject = FindDescendant("Status");
            if (statusObject != null) statusText = statusObject.GetComponent<TextMeshProUGUI>();
        }

        if (mainButtons == null || mainButtons.Length != 6 || HasMissingButton(mainButtons))
        {
            string[] sceneButtonNames =
            {
                "Online2PButton", "Offline2PButton", "BossModeButton", "GuideButton", "OptionButton", "ExitButton"
            };
            Button[] recoveredButtons = new Button[sceneButtonNames.Length];
            for (int i = 0; i < sceneButtonNames.Length; i++)
            {
                GameObject buttonObject = FindDescendant(sceneButtonNames[i]);
                if (buttonObject != null) recoveredButtons[i] = buttonObject.GetComponent<Button>();
            }
            if (!HasMissingButton(recoveredButtons)) mainButtons = recoveredButtons;
        }

        if (guidePanel == null)
        {
            GameObject go = FindDescendant("GameGuidePanel");
            if (go != null) guidePanel = go.GetComponent<GameGuidePanel>();
        }

        if (onlineCreateRoomButton == null)
        {
            GameObject go = FindDescendant("CreateRoomButton");
            if (go != null) onlineCreateRoomButton = go.GetComponent<Button>();
        }
        if (onlineEnterRoomButton == null)
        {
            GameObject go = FindDescendant("EnterRoomButton");
            if (go != null) onlineEnterRoomButton = go.GetComponent<Button>();
        }
        if (onlineQuickMatchButton == null)
        {
            GameObject go = FindDescendant("QuickMatchButton");
            if (go != null) onlineQuickMatchButton = go.GetComponent<Button>();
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

    private void EnsureTransitionCache()
    {
        if (transitionCached) return;
        if (mainButtons == null || mainButtons.Length != 6) return;
        if (onlineCreateRoomButton == null || onlineEnterRoomButton == null || onlineQuickMatchButton == null) return;

        offlineRT = (RectTransform)mainButtons[1].transform;
        bossRT = (RectTransform)mainButtons[2].transform;
        guideRT = (RectTransform)mainButtons[3].transform;
        optionRT = (RectTransform)mainButtons[4].transform;
        exitRT = (RectTransform)mainButtons[5].transform;
        createRT = (RectTransform)onlineCreateRoomButton.transform;
        enterRT = (RectTransform)onlineEnterRoomButton.transform;
        quickRT = (RectTransform)onlineQuickMatchButton.transform;

        offlineCG = GetOrAddCanvasGroup(mainButtons[1].gameObject);
        bossCG = GetOrAddCanvasGroup(mainButtons[2].gameObject);
        guideCG = GetOrAddCanvasGroup(mainButtons[3].gameObject);
        optionCG = GetOrAddCanvasGroup(mainButtons[4].gameObject);
        exitCG = GetOrAddCanvasGroup(mainButtons[5].gameObject);
        createCG = GetOrAddCanvasGroup(onlineCreateRoomButton.gameObject);
        enterCG = GetOrAddCanvasGroup(onlineEnterRoomButton.gameObject);
        quickCG = GetOrAddCanvasGroup(onlineQuickMatchButton.gameObject);

        offlineHome = offlineRT.anchoredPosition;
        bossHome = bossRT.anchoredPosition;
        guideHome = guideRT.anchoredPosition;
        optionHome = optionRT.anchoredPosition;
        exitHome = exitRT.anchoredPosition;

        Vector2 rightAnchor = (optionHome + exitHome) * 0.5f;
        createHome = rightAnchor + Vector2.up * RightColumnSpacing;
        enterHome = rightAnchor;
        quickHome = rightAnchor + Vector2.down * RightColumnSpacing;

        transitionCached = true;
        SnapTransitionState(false);
    }

    private static CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        return group;
    }

    private static void SetInteractable(CanvasGroup group, bool value)
    {
        group.interactable = value;
        group.blocksRaycasts = value;
    }

    private void SnapTransitionState(bool entering)
    {
        offlineRT.anchoredPosition = entering ? offlineHome + Vector2.left * SlideDistance : offlineHome;
        bossRT.anchoredPosition = entering ? bossHome + Vector2.left * SlideDistance : bossHome;
        guideRT.anchoredPosition = entering ? guideHome + Vector2.right * SlideDistance : guideHome;
        optionRT.anchoredPosition = entering ? optionHome + Vector2.right * SlideDistance : optionHome;
        exitRT.anchoredPosition = entering ? exitHome + Vector2.right * SlideDistance : exitHome;
        createRT.anchoredPosition = entering ? createHome : createHome + Vector2.right * SlideDistance;
        quickRT.anchoredPosition = entering ? quickHome : quickHome + Vector2.right * SlideDistance;
        enterRT.anchoredPosition = entering ? enterHome : enterHome + Vector2.right * SlideDistance;

        offlineCG.alpha = bossCG.alpha = guideCG.alpha = optionCG.alpha = exitCG.alpha = entering ? 0f : 1f;
        createCG.alpha = quickCG.alpha = enterCG.alpha = entering ? 1f : 0f;

        SetInteractable(offlineCG, !entering);
        SetInteractable(bossCG, !entering);
        SetInteractable(guideCG, !entering);
        SetInteractable(optionCG, !entering);
        SetInteractable(exitCG, !entering);
        SetInteractable(createCG, entering);
        SetInteractable(quickCG, entering);
        SetInteractable(enterCG, entering);

        if (mainButtons != null && mainButtons.Length > 0 && mainButtons[0] != null)
        {
            ColorBlock colors = mainButtons[0].colors;
            colors.normalColor = entering ? OnlineActiveColor : Color.white;
            colors.selectedColor = colors.normalColor;
            mainButtons[0].colors = colors;
        }

        onlineModeActive = entering;
    }

    private IEnumerator AnimateOnlineTransition(bool entering)
    {
        SetInteractable(offlineCG, false);
        SetInteractable(bossCG, false);
        SetInteractable(guideCG, false);
        SetInteractable(optionCG, false);
        SetInteractable(exitCG, false);
        SetInteractable(createCG, false);
        SetInteractable(quickCG, false);
        SetInteractable(enterCG, false);

        Vector2 offlineFrom = offlineRT.anchoredPosition;
        Vector2 bossFrom = bossRT.anchoredPosition;
        Vector2 guideFrom = guideRT.anchoredPosition;
        Vector2 optionFrom = optionRT.anchoredPosition;
        Vector2 exitFrom = exitRT.anchoredPosition;
        Vector2 createFrom = createRT.anchoredPosition;
        Vector2 quickFrom = quickRT.anchoredPosition;
        Vector2 enterFrom = enterRT.anchoredPosition;

        Vector2 offlineTo = entering ? offlineHome + Vector2.left * SlideDistance : offlineHome;
        Vector2 bossTo = entering ? bossHome + Vector2.left * SlideDistance : bossHome;
        Vector2 guideTo = entering ? guideHome + Vector2.right * SlideDistance : guideHome;
        Vector2 optionTo = entering ? optionHome + Vector2.right * SlideDistance : optionHome;
        Vector2 exitTo = entering ? exitHome + Vector2.right * SlideDistance : exitHome;
        Vector2 createTo = entering ? createHome : createHome + Vector2.right * SlideDistance;
        Vector2 quickTo = entering ? quickHome : quickHome + Vector2.right * SlideDistance;
        Vector2 enterTo = entering ? enterHome : enterHome + Vector2.right * SlideDistance;

        float offlineAFrom = offlineCG.alpha, bossAFrom = bossCG.alpha, guideAFrom = guideCG.alpha, optionAFrom = optionCG.alpha, exitAFrom = exitCG.alpha;
        float createAFrom = createCG.alpha, quickAFrom = quickCG.alpha, enterAFrom = enterCG.alpha;

        float offlineATo = entering ? 0f : 1f, bossATo = entering ? 0f : 1f, guideATo = entering ? 0f : 1f, optionATo = entering ? 0f : 1f, exitATo = entering ? 0f : 1f;
        float createATo = entering ? 1f : 0f, quickATo = entering ? 1f : 0f, enterATo = entering ? 1f : 0f;

        Color onlineColorFrom = mainButtons[0].colors.normalColor;
        Color onlineColorTo = entering ? OnlineActiveColor : Color.white;

        float t = 0f;
        while (t < SlideDuration)
        {
            t += Time.unscaledDeltaTime;
            float e = EaseInOutCubic(Mathf.Clamp01(t / SlideDuration));

            offlineRT.anchoredPosition = Vector2.LerpUnclamped(offlineFrom, offlineTo, e);
            bossRT.anchoredPosition = Vector2.LerpUnclamped(bossFrom, bossTo, e);
            guideRT.anchoredPosition = Vector2.LerpUnclamped(guideFrom, guideTo, e);
            optionRT.anchoredPosition = Vector2.LerpUnclamped(optionFrom, optionTo, e);
            exitRT.anchoredPosition = Vector2.LerpUnclamped(exitFrom, exitTo, e);
            createRT.anchoredPosition = Vector2.LerpUnclamped(createFrom, createTo, e);
            quickRT.anchoredPosition = Vector2.LerpUnclamped(quickFrom, quickTo, e);
            enterRT.anchoredPosition = Vector2.LerpUnclamped(enterFrom, enterTo, e);

            offlineCG.alpha = Mathf.Lerp(offlineAFrom, offlineATo, e);
            bossCG.alpha = Mathf.Lerp(bossAFrom, bossATo, e);
            guideCG.alpha = Mathf.Lerp(guideAFrom, guideATo, e);
            optionCG.alpha = Mathf.Lerp(optionAFrom, optionATo, e);
            exitCG.alpha = Mathf.Lerp(exitAFrom, exitATo, e);
            createCG.alpha = Mathf.Lerp(createAFrom, createATo, e);
            quickCG.alpha = Mathf.Lerp(quickAFrom, quickATo, e);
            enterCG.alpha = Mathf.Lerp(enterAFrom, enterATo, e);

            ColorBlock colors = mainButtons[0].colors;
            colors.normalColor = Color.Lerp(onlineColorFrom, onlineColorTo, e);
            colors.selectedColor = colors.normalColor;
            mainButtons[0].colors = colors;

            yield return null;
        }

        SnapTransitionState(entering);
        transitionRoutine = null;
    }

    private static float EaseInOutCubic(float x)
    {
        return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
    }

    private bool EnsureMenuUi()
    {
        ResolveSceneReferences();
        EnsureTransitionCache();
        if (mainPanel != null && statusText != null && transitionCached) return true;

        Debug.LogError(
            $"[MainLobbyMenu] Menu references are missing. mainPanel={mainPanel != null}, " +
            $"statusText={statusText != null}, transitionCached={transitionCached}", this);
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
        UnsubscribeBossSession();
        if (Instance == this) Instance = null;
    }

    public void OpenOnlinePanel()
    {
        if (!EnsureMenuUi()) return;
        statusText.text = string.Empty;
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(AnimateOnlineTransition(!onlineModeActive));
        onlineModeActive = !onlineModeActive;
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
        if (transitionRoutine != null) { StopCoroutine(transitionRoutine); transitionRoutine = null; }
        mainPanel.SetActive(false);
        action?.Invoke();
    }

    public void OpenOptions()
    {
        if (!EnsureMenuUi() || !EnsureLobby()) return;
        mainPanel.SetActive(false);
        lobby.OptionButton();
    }

    // 옵션 패널과 달리 가이드는 메인 패널 위에 뜨는 가벼운 오버레이라, mainPanel을 끄지 않는다.
    public void OpenGuide()
    {
        ResolveSceneReferences();
        if (guidePanel == null)
        {
            Debug.LogError("[MainLobbyMenu] GameGuidePanel was not found in the OnlineLobby scene.", this);
            return;
        }
        guidePanel.Open();
    }

    public void StartBossMode()
    {
        if (!EnsureMenuUi()) return;
        if (isStartingBoss) return;
        if (OnlineManager.Instance == null)
        {
            statusText.text = "LOCAL SESSION MANAGER NOT FOUND";
            return;
        }

        isStartingBoss = true;
        SetMainButtonsInteractable(false);
        statusText.text = "PREPARING BOSS MODE...";

        LocalTwoPlayerMode.End();
        PvEMode.Begin();
        OnlineManager.LocalSelectedCharacterName = "Random";
        OnlineManager.Instance.OnConnectedToSession += HandleBossConnected;
        OnlineManager.Instance.OnConnectionFailed += HandleBossConnectionFailed;
        OnlineManager.Instance.StartLocalTestSession();
    }

    public void QuitGame()
    {
        LocalTwoPlayerMode.End();
        PvEMode.End();
        if (OnlineManager.Instance != null) OnlineManager.Instance.Disconnect();
        SceneManager.LoadScene("TItleScreen");
    }

    public void ReturnToMainMenu()
    {
        if (!EnsureMenuUi()) return;
        if (transitionRoutine != null) { StopCoroutine(transitionRoutine); transitionRoutine = null; }
        mainPanel.SetActive(true);
        SnapTransitionState(false);
        statusText.text = string.Empty;
        SetMainButtonsInteractable(true);
        isStartingLocal = false;
        isStartingBoss = false;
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
        PvEMode.End();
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

    private void HandleBossConnected()
    {
        UnsubscribeBossSession();
        SceneManager.LoadScene(PvEMode.CharacterSelectScene);
    }

    private void HandleBossConnectionFailed(string message)
    {
        UnsubscribeBossSession();
        PvEMode.End();
        isStartingBoss = false;
        SetMainButtonsInteractable(true);
        statusText.text = "FAILED TO START BOSS MODE";
        Debug.LogError("[MainLobbyMenu] Failed to start boss mode: " + message);
    }

    private void UnsubscribeBossSession()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= HandleBossConnected;
        OnlineManager.Instance.OnConnectionFailed -= HandleBossConnectionFailed;
    }

    private void SetMainButtonsInteractable(bool interactable)
    {
        if (mainButtons == null) return;
        foreach (Button button in mainButtons)
            if (button != null) button.interactable = interactable;
    }
}
