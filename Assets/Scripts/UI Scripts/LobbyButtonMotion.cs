using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform))]
public sealed class LobbyButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private float hoverScale = 1.06f;
    [SerializeField] private float pressScale = 0.94f;
    [SerializeField] private float lerpSpeed = 14f;

    private RectTransform rect;
    private Vector3 baseScale;
    private bool isHovering;
    private bool isPressed;

    private void Awake()
    {
        rect = (RectTransform)transform;
        baseScale = rect.localScale;
    }

    private void OnEnable()
    {
        isHovering = false;
        isPressed = false;
        rect.localScale = baseScale;
    }

    private void Update()
    {
        float wanted = isPressed ? pressScale : (isHovering ? hoverScale : 1f);
        float t = 1f - Mathf.Exp(-lerpSpeed * Time.unscaledDeltaTime);
        rect.localScale = Vector3.Lerp(rect.localScale, baseScale * wanted, t);
    }

    public void OnPointerEnter(PointerEventData eventData) => isHovering = true;
    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        isPressed = false;
    }
    public void OnPointerDown(PointerEventData eventData) => isPressed = true;
    public void OnPointerUp(PointerEventData eventData) => isPressed = false;
}
