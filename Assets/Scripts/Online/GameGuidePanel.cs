using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public struct GuidePage
{
    public string title;
    [TextArea] public string oneLinerIntro;
    // 1인 모드는 controlsText 한 칸만 채우면 가운데 정렬로 표시된다. P1/P2가 나뉘는 모드는
    // controlsText2도 채우면 두 칸(표)으로 나란히 표시된다.
    [TextArea] public string controlsText;
    [TextArea] public string controlsText2;
}

// 로비의 "게임 설명" 버튼으로 여는 모드별(온라인/오프라인/보스) 도움말 오버레이. 3페이지를
// 화살표 버튼으로 넘겨 본다.
public sealed class GameGuidePanel : MonoBehaviour
{
    [SerializeField] private GuidePage[] pages;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI introText;
    [SerializeField] private TextMeshProUGUI controlsText;
    [SerializeField] private TextMeshProUGUI controlsText2;
    [SerializeField] private TextMeshProUGUI pageIndicatorText;

    // controlsText2가 쓰이는(2칸 표) 페이지에서 controlsText를 왼쪽으로 밀어주는 폭. 두 칸이
    // 아닌 페이지에서는 controlsText 혼자 가운데(0)로 돌아간다.
    private const float ControlsColumnOffsetX = 215f;
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button closeButton;

    private int currentPage;

    private void Awake()
    {
        if (prevButton != null) prevButton.onClick.AddListener(() => ChangePage(-1));
        if (nextButton != null) nextButton.onClick.AddListener(() => ChangePage(1));
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    public void Open()
    {
        currentPage = 0;
        if (panelRoot != null) panelRoot.SetActive(true);
        Render();
    }

    public void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    // 3페이지뿐이고 명시적 화살표 버튼만 있어(스와이프 없음), 끝에서 다음/이전으로 조용히
    // 처음으로 되돌아가는 루프보다 끝에서 멈추는 쪽이 "아무 반응 없음"으로 오인되지 않는다.
    private void ChangePage(int delta)
    {
        if (pages == null || pages.Length == 0) return;
        currentPage = Mathf.Clamp(currentPage + delta, 0, pages.Length - 1);
        Render();
    }

    private void Render()
    {
        if (pages == null || pages.Length == 0) return;
        GuidePage page = pages[currentPage];
        if (titleText != null) titleText.text = page.title;
        if (introText != null) introText.text = page.oneLinerIntro;

        bool hasSecondColumn = controlsText2 != null && !string.IsNullOrEmpty(page.controlsText2);
        if (controlsText != null)
        {
            controlsText.text = page.controlsText;
            RectTransform rt = controlsText.rectTransform;
            Vector2 pos = rt.anchoredPosition;
            pos.x = hasSecondColumn ? -ControlsColumnOffsetX : 0f;
            rt.anchoredPosition = pos;
        }
        if (controlsText2 != null)
        {
            controlsText2.gameObject.SetActive(hasSecondColumn);
            controlsText2.text = page.controlsText2;
        }

        if (pageIndicatorText != null) pageIndicatorText.text = $"{currentPage + 1}/{pages.Length}";
        if (prevButton != null) prevButton.interactable = currentPage > 0;
        if (nextButton != null) nextButton.interactable = currentPage < pages.Length - 1;
    }
}
