using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds a short, additive camera impulse and screen flash when an active skill lands.
/// The component is created at runtime so both online and local game scenes use the
/// same presentation without scene or prefab setup.
/// </summary>
[DisallowMultipleComponent]
public sealed class CharacterSkillCameraImpact : MonoBehaviour
{
    private const float PositionTolerance = 0.0001f;
    private const float RotationTolerance = 0.01f;

    private Camera targetCamera;
    private Vector3 lastPositionOffset;
    private Quaternion lastRotationOffset = Quaternion.identity;
    private float lastSizeOffset;
    private Vector3 expectedPosition;
    private Quaternion expectedRotation = Quaternion.identity;
    private float expectedSize;
    private bool hasAppliedOffset;

    private float elapsed;
    private float duration;
    private float strength;
    private float direction;
    private float noiseSeed;
    private Color accent = Color.white;
    private bool showBorder = true;
    private bool showFlash = true;

    private Image flash;
    private Image[] borders;

    public static void Play(int player, Color color, float impactStrength = 1f, bool showBorder = true, bool showFlash = true)
    {
        if (!ShouldApplyLocally(player)) return;

        Camera camera = Camera.main;
        if (camera == null)
        {
            Camera[] cameras = Camera.allCameras;
            if (cameras.Length > 0) camera = cameras[0];
        }
        if (camera == null) return;

        CharacterSkillCameraImpact impact = camera.GetComponent<CharacterSkillCameraImpact>();
        if (impact == null) impact = camera.gameObject.AddComponent<CharacterSkillCameraImpact>();
        impact.AddImpulse(player, color, impactStrength, showBorder, showFlash);
    }

    // 카메라 흔들림은 화면 연출이므로 이 클라이언트가 실제로 보고 있는 화면에만 적용되어야 한다.
    // 로컬 2P(한 화면 공유)와 PvE/디버그(항상 단일 뷰어)는 예외적으로 항상 적용한다.
    private static bool ShouldApplyLocally(int player)
    {
        if (LocalTwoPlayerMode.IsActive) return true;
        if (OnlineManager.Instance == null || OnlineManager.IsLocalTestMode) return true;
        int localPlayer = OnlineManager.Instance.IsMasterClient ? 1 : 2;
        return player == localPlayer;
    }

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
        CreateOverlay();
    }

    private void AddImpulse(int player, Color color, float impactStrength, bool showBorder, bool showFlash)
    {
        float incomingStrength = Mathf.Clamp(impactStrength, 0.35f, 1.5f);
        strength = elapsed < duration
            ? Mathf.Clamp(strength * 0.55f + incomingStrength, 0.35f, 1.65f)
            : incomingStrength;
        duration = Mathf.Lerp(0.3f, 0.48f, Mathf.InverseLerp(0.35f, 1.5f, strength));
        elapsed = 0f;
        direction = player == 1 ? -1f : 1f;
        noiseSeed = Random.Range(0f, 1000f);
        accent = color;
        this.showBorder = showBorder;
        this.showFlash = showFlash;
        SetOverlayAlpha(0f);
    }

    private void LateUpdate()
    {
        RemovePreviousOffset();

        if (elapsed >= duration || targetCamera == null)
        {
            SetOverlayAlpha(0f);
            hasAppliedOffset = false;
            return;
        }

        elapsed += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        float decay = 1f - progress;
        float envelope = decay * decay;
        float time = Time.unscaledTime * 29f;

        float noiseX = Mathf.PerlinNoise(noiseSeed, time) * 2f - 1f;
        float noiseY = Mathf.PerlinNoise(noiseSeed + 37.1f, time * 1.07f) * 2f - 1f;
        float noiseRotation = Mathf.PerlinNoise(noiseSeed + 81.7f, time * 0.91f) * 2f - 1f;
        float rotationKick = direction * Mathf.Cos(progress * Mathf.PI * 4.5f) * 0.92f;

        lastPositionOffset = new Vector3(
            (noiseX * 0.34f + direction * 0.055f) * strength * envelope,
            noiseY * 0.24f * strength * envelope,
            0f);
        // A readable left/right recoil sits on top of the smaller irregular shake.
        // The player's side determines the first tilt, then it rebounds to neutral.
        float rotationAngle = (rotationKick + noiseRotation * 0.24f) * strength * envelope;
        lastRotationOffset = Quaternion.Euler(0f, 0f, rotationAngle);

        transform.localPosition += lastPositionOffset;
        transform.localRotation *= lastRotationOffset;

        if (targetCamera.orthographic)
        {
            float zoomWave = Mathf.Sin(progress * Mathf.PI * 2f) * envelope;
            lastSizeOffset = -zoomWave * 0.42f * strength;
            targetCamera.orthographicSize = Mathf.Max(0.1f, targetCamera.orthographicSize + lastSizeOffset);
        }

        expectedPosition = transform.localPosition;
        expectedRotation = transform.localRotation;
        expectedSize = targetCamera.orthographicSize;
        hasAppliedOffset = true;

        float flashEnvelope = Mathf.Clamp01(1f - progress / 0.46f);
        SetOverlayAlpha(flashEnvelope * flashEnvelope * Mathf.Clamp01(strength));
    }

    private void RemovePreviousOffset()
    {
        if (!hasAppliedOffset || targetCamera == null) return;

        // Keep the effect additive. If another camera controller has already written a
        // new value this frame, that value becomes the new base instead of being altered.
        if ((transform.localPosition - expectedPosition).sqrMagnitude <= PositionTolerance)
            transform.localPosition -= lastPositionOffset;

        if (Quaternion.Angle(transform.localRotation, expectedRotation) <= RotationTolerance)
            transform.localRotation *= Quaternion.Inverse(lastRotationOffset);

        if (targetCamera.orthographic && Mathf.Abs(targetCamera.orthographicSize - expectedSize) <= PositionTolerance)
            targetCamera.orthographicSize = Mathf.Max(0.1f, targetCamera.orthographicSize - lastSizeOffset);

        lastPositionOffset = Vector3.zero;
        lastRotationOffset = Quaternion.identity;
        lastSizeOffset = 0f;
        hasAppliedOffset = false;
    }

    private void OnDisable()
    {
        RemovePreviousOffset();
        SetOverlayAlpha(0f);
    }

    private void CreateOverlay()
    {
        GameObject canvasObject = new GameObject("Skill Impact Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        flash = CreateImage(canvasObject.transform, "Flash");
        Stretch(flash.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        borders = new Image[4];
        borders[0] = CreateImage(canvasObject.transform, "Top Accent");
        Stretch(borders[0].rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -22f), Vector2.zero);
        borders[1] = CreateImage(canvasObject.transform, "Bottom Accent");
        Stretch(borders[1].rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 22f));
        borders[2] = CreateImage(canvasObject.transform, "Left Accent");
        Stretch(borders[2].rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(22f, 0f));
        borders[3] = CreateImage(canvasObject.transform, "Right Accent");
        Stretch(borders[3].rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(-22f, 0f), Vector2.zero);
        SetOverlayAlpha(0f);
    }

    private static Image CreateImage(Transform parent, string objectName)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private void SetOverlayAlpha(float amount)
    {
        if (flash == null) return;
        Color flashColor = Color.Lerp(accent, Color.white, 0.42f);
        flashColor.a = showFlash ? amount * 0.14f : 0f;
        flash.color = flashColor;

        if (borders == null) return;
        Color borderColor = accent;
        borderColor.a = showBorder ? amount * 0.78f : 0f;
        for (int i = 0; i < borders.Length; i++)
            if (borders[i] != null) borders[i].color = borderColor;
    }
}
