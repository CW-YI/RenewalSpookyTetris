using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 드라큘라 액티브 전용 연출. 제거되는 자신의 쓰레기 줄이 박쥐떼로 흩어져
/// 상대 보드로 날아간 뒤, 그 자리에서 다시 쓰레기 줄로 뭉친다.
/// </summary>
public sealed class DraculaBatSkillVFX : MonoBehaviour
{
    private const int EffectSortingOrder = 32740;
    private const float BatWorldHeight = 1.35f;
    private const float FlapFrameInterval = 0.055f;
    private const float ScatterDuration = 0.22f;
    private const float TravelDuration = 0.6f;
    private const float ConvergeDuration = 0.22f;
    private static readonly Color SourceImpactColor = new Color(0.55f, 0.05f, 0.12f, 1f);
    private static readonly Color TargetImpactColor = new Color(0.68f, 0.08f, 0.16f, 1f);

    [Header("박쥐 기울기/모양 3종 (날갯짓 프레임으로 순환 재생)")]
    [SerializeField] private Sprite[] batSprites = new Sprite[3];

    private readonly List<GameObject> liveBats = new List<GameObject>();
    private bool missingSpritesReported;

    private sealed class Bat
    {
        public GameObject root;
        public Transform art;
        public SpriteRenderer spriteRenderer;
        public float flapTimer;
        public int flapIndex;
        public bool mirrored;
        public float bobPhase;
        public float bobSpeed;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < liveBats.Count; i++) if (liveBats[i] != null) Destroy(liveBats[i]);
        liveBats.Clear();
    }

    /// <param name="sourcePositions">제거되는 줄에서 실제 블록이 있던 칸들의 월드 좌표.</param>
    /// <param name="targetPositions">상대 판에 새로 생길 줄의 모든 칸 월드 좌표 (빈 칸 없이 전부).</param>
    /// <param name="onSourceCleared">박쥐가 뜨는 즉시 호출 — 실제로 줄을 제거한다.</param>
    /// <param name="onTargetFilled">박쥐가 도착한 즉시 호출 — 실제로 상대 판에 줄을 채운다.</param>
    public void PlayActive(
        int sourcePlayer,
        int targetPlayer,
        List<Vector3> sourcePositions,
        List<Vector3> targetPositions,
        Action onSourceCleared,
        Action onTargetFilled)
    {
        if (!HasAllSprites() || sourcePositions == null || sourcePositions.Count == 0 || targetPositions == null || targetPositions.Count == 0)
        {
            if (!HasAllSprites() && !missingSpritesReported)
            {
                Debug.LogError("[DraculaBatSkillVFX] 박쥐 스프라이트 3종이 모두 필요합니다.", this);
                missingSpritesReported = true;
            }
            onSourceCleared?.Invoke();
            onTargetFilled?.Invoke();
            return;
        }

        StartCoroutine(ActiveRoutine(sourcePlayer, targetPlayer, sourcePositions, targetPositions, onSourceCleared, onTargetFilled));
    }

    private bool HasAllSprites()
    {
        if (batSprites == null || batSprites.Length < 3) return false;
        for (int i = 0; i < 3; i++) if (batSprites[i] == null) return false;
        return true;
    }

    private IEnumerator ActiveRoutine(
        int sourcePlayer,
        int targetPlayer,
        List<Vector3> sourcePositions,
        List<Vector3> targetPositions,
        Action onSourceCleared,
        Action onTargetFilled)
    {
        bool flyRight = AverageX(targetPositions) >= AverageX(sourcePositions);
        int batCount = targetPositions.Count;

        Bat[] bats = new Bat[batCount];
        Vector3[] spawnPositions = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
        {
            spawnPositions[i] = sourcePositions[i % sourcePositions.Count];
            bats[i] = CreateBat(spawnPositions[i], flyRight);
        }

        onSourceCleared?.Invoke();
        CharacterSkillCameraImpact.Play(sourcePlayer, SourceImpactColor, 0.5f, showBorder: false, showFlash: false);

        // 1단계: 사방으로 흩어지며 날갯짓 시작
        Vector3[] scatterTargets = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
        {
            Vector2 dir = UnityEngine.Random.insideUnitCircle;
            scatterTargets[i] = spawnPositions[i] + new Vector3(dir.x, Mathf.Abs(dir.y) + 0.25f, 0f) * UnityEngine.Random.Range(0.5f, 1.0f);
        }
        float elapsed = 0f;
        while (elapsed < ScatterDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / ScatterDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                bats[i].root.transform.position = Vector3.Lerp(spawnPositions[i], scatterTargets[i], t);
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        // 2단계: 곡선을 그리며 상대 보드로 비행
        Vector3[] flightStarts = new Vector3[batCount];
        Vector3[] flightControls = new Vector3[batCount];
        for (int i = 0; i < batCount; i++)
        {
            flightStarts[i] = bats[i].root != null ? bats[i].root.transform.position : scatterTargets[i];
            Vector3 mid = Vector3.Lerp(flightStarts[i], targetPositions[i], 0.5f) + Vector3.up * UnityEngine.Random.Range(2.2f, 3.8f);
            flightControls[i] = mid;
        }
        elapsed = 0f;
        while (elapsed < TravelDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseInOut(Mathf.Clamp01(elapsed / TravelDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                Vector3 basePos = Bezier(flightStarts[i], flightControls[i], targetPositions[i], t);
                float bob = Mathf.Sin(Time.time * 7f + bats[i].bobPhase) * bats[i].bobSpeed * (1f - t);
                bats[i].root.transform.position = basePos + Vector3.up * bob;
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        // 3단계: 목표 지점에 모여들며 작아진다
        Vector3[] convergeStarts = new Vector3[batCount];
        for (int i = 0; i < batCount; i++) convergeStarts[i] = bats[i].root != null ? bats[i].root.transform.position : targetPositions[i];
        elapsed = 0f;
        while (elapsed < ConvergeDuration)
        {
            elapsed += Time.deltaTime;
            float t = EaseOut(Mathf.Clamp01(elapsed / ConvergeDuration));
            for (int i = 0; i < batCount; i++)
            {
                if (bats[i].root == null) continue;
                bats[i].root.transform.position = Vector3.Lerp(convergeStarts[i], targetPositions[i], t);
                bats[i].root.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, t);
                UpdateFlap(bats[i]);
            }
            yield return null;
        }

        onTargetFilled?.Invoke();
        CharacterSkillCameraImpact.Play(targetPlayer, TargetImpactColor, 0.65f, showBorder: true, showFlash: false);

        for (int i = 0; i < batCount; i++) DestroyBat(bats[i]);
    }

    private Bat CreateBat(Vector3 position, bool mirrored)
    {
        GameObject root = new GameObject("DraculaBat");
        root.transform.position = position;
        root.transform.localScale = Vector3.one;
        SetFrontGameplayLayer(root);

        GameObject artObject = new GameObject("BatArt", typeof(SpriteRenderer));
        artObject.transform.SetParent(root.transform, false);
        SetFrontGameplayLayer(artObject);
        SpriteRenderer renderer = artObject.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = EffectSortingOrder;
        renderer.color = Color.white;

        Bat bat = new Bat
        {
            root = root,
            art = artObject.transform,
            spriteRenderer = renderer,
            flapTimer = 0f,
            flapIndex = UnityEngine.Random.Range(0, batSprites.Length),
            mirrored = mirrored,
            bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
            bobSpeed = UnityEngine.Random.Range(0.18f, 0.32f)
        };
        SetFrame(bat, bat.flapIndex);

        liveBats.Add(root);
        return bat;
    }

    private void UpdateFlap(Bat bat)
    {
        bat.flapTimer += Time.deltaTime;
        if (bat.flapTimer < FlapFrameInterval) return;
        bat.flapTimer = 0f;
        SetFrame(bat, (bat.flapIndex + 1) % batSprites.Length);
    }

    private void SetFrame(Bat bat, int frameIndex)
    {
        if (bat.spriteRenderer == null || bat.art == null) return;
        Sprite frame = batSprites[frameIndex];
        bat.spriteRenderer.sprite = frame;
        float scale = BatWorldHeight / Mathf.Max(0.01f, frame.bounds.size.y);
        bat.art.localScale = new Vector3(bat.mirrored ? -scale : scale, scale, 1f);
        bat.flapIndex = frameIndex;
    }

    private void DestroyBat(Bat bat)
    {
        if (bat.root == null) return;
        liveBats.Remove(bat.root);
        Destroy(bat.root);
    }

    private static float AverageX(List<Vector3> positions)
    {
        if (positions == null || positions.Count == 0) return 0f;
        float sum = 0f;
        for (int i = 0; i < positions.Count; i++) sum += positions[i].x;
        return sum / positions.Count;
    }

    private static Vector3 Bezier(Vector3 start, Vector3 control, Vector3 end, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }

    private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);
    private static float EaseInOut(float t) => t * t * (3f - 2f * t);

    private static void SetFrontGameplayLayer(GameObject target)
    {
        if (target == null) return;
        int frontLayer = LayerMask.NameToLayer("No Post Processing");
        if (frontLayer >= 0) target.layer = frontLayer;
    }
}
