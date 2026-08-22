using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>OnlineLobby에 임시 로컬 2인 진입 버튼을 런타임으로 추가합니다.</summary>
public sealed class LocalTwoPlayerLobbyButton : MonoBehaviour
{
    private Button button;
    private TextMeshProUGUI label;
    private bool isStarting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallForCurrentScene()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "OnlineLobby") return;
        if (GameObject.Find("MainLobbyMenuRoot") != null) return;
        LocalTwoPlayerMode.End();

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null || GameObject.Find("LocalTwoPlayerButton") != null) return;

        GameObject root = new GameObject("LocalTwoPlayerButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LocalTwoPlayerLobbyButton));
        root.transform.SetParent(canvas.transform, false);

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 28f);
        rect.sizeDelta = new Vector2(360f, 68f);

        Image image = root.GetComponent<Image>();
        image.color = new Color(0.18f, 0.08f, 0.28f, 0.96f);

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(root.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = "Local 2인 버전";
        text.fontSize = 30f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;

        LocalTwoPlayerLobbyButton controller = root.GetComponent<LocalTwoPlayerLobbyButton>();
        controller.button = root.GetComponent<Button>();
        controller.label = text;
        controller.button.onClick.AddListener(controller.StartLocalMode);
    }

    private void StartLocalMode()
    {
        if (isStarting) return;
        if (OnlineManager.Instance == null)
        {
            label.text = "OnlineManager를 찾을 수 없습니다";
            return;
        }

        isStarting = true;
        button.interactable = false;
        label.text = "로컬 게임 준비 중...";
        LocalTwoPlayerMode.Begin();
        OnlineManager.Instance.OnConnectedToSession += HandleConnected;
        OnlineManager.Instance.OnConnectionFailed += HandleConnectionFailed;
        OnlineManager.Instance.StartLocalTestSession();
    }

    private void HandleConnected()
    {
        Unsubscribe();
        SceneManager.LoadScene(LocalTwoPlayerMode.CharacterSelectScene);
    }

    private void HandleConnectionFailed(string message)
    {
        Unsubscribe();
        LocalTwoPlayerMode.End();
        isStarting = false;
        button.interactable = true;
        label.text = "Local 2인 버전";
        Debug.LogError($"[LocalTwoPlayer] 로컬 세션 시작 실패: {message}");
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= HandleConnected;
        OnlineManager.Instance.OnConnectionFailed -= HandleConnectionFailed;
    }
}
