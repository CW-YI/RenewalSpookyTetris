using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>OnlineLobby에 PvE 프로토타입 진입 버튼을 런타임으로 추가합니다.</summary>
public sealed class PvELobbyButton : MonoBehaviour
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

        PvEMode.End();
        // 최신 로비에서는 씬에 배치된 Boss Mode 버튼이 PvE 진입을 담당합니다.
        if (GameObject.Find("MainLobbyMenuRoot") != null) return;

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null || GameObject.Find("PvEPrototypeButton") != null) return;

        GameObject root = new GameObject(
            "PvEPrototypeButton",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button),
            typeof(PvELobbyButton));
        root.transform.SetParent(canvas.transform, false);

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 108f);
        rect.sizeDelta = new Vector2(360f, 68f);

        Image image = root.GetComponent<Image>();
        image.color = new Color(0.42f, 0.08f, 0.12f, 0.97f);

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(root.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = "PvE 프로토타입";
        text.fontSize = 28f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;

        PvELobbyButton controller = root.GetComponent<PvELobbyButton>();
        controller.button = root.GetComponent<Button>();
        controller.label = text;
        controller.button.onClick.AddListener(controller.StartPvE);
    }

    private void StartPvE()
    {
        if (isStarting) return;
        if (OnlineManager.Instance == null)
        {
            label.text = "OnlineManager 없음";
            return;
        }

        isStarting = true;
        button.interactable = false;
        label.text = "PvE 준비 중...";

        PvEMode.Begin();
        OnlineManager.LocalSelectedCharacterName = "Random";
        OnlineManager.Instance.OnConnectedToSession += HandleConnected;
        OnlineManager.Instance.OnConnectionFailed += HandleConnectionFailed;
        OnlineManager.Instance.StartLocalTestSession();
    }

    private void HandleConnected()
    {
        Unsubscribe();
        SceneManager.LoadScene(PvEMode.CharacterSelectScene);
    }

    private void HandleConnectionFailed(string message)
    {
        Unsubscribe();
        PvEMode.End();
        isStarting = false;
        button.interactable = true;
        label.text = "PvE 시작 실패";
        Debug.LogError($"[PvE] 로컬 세션 시작 실패: {message}");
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
