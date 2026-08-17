using Fusion;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 테트로미노 조각 하나하나에 붙는 베이스 클래스입니다.
/// PUN2에서는 MonoBehaviourPun을 상속해서 씬에 있는 PhotonView로 RPC를 쐈지만,
/// Fusion에서는 조각 하나하나가 그 자체로 스폰되는 NetworkObject이기 때문에
/// 이 클래스 자체가 NetworkBehaviour를 상속하도록 바꿨습니다.
///
/// [에디터 설정 필요]
/// 모든 테트로미노 프리팹(I/J/L/O/S/T/Z, Player1/Player2용 전부)에
/// NetworkObject + NetworkTransform 컴포넌트를 추가해주세요.
/// 기존에 있던 PhotonView / PhotonTransformView는 제거하시면 됩니다.
/// NetworkTransform이 위치/회전 동기화를 자동으로 대신합니다.
/// </summary>
public class TetrisBlock : NetworkBehaviour
{
    public const float LineClearStepDelay = 0.025f;
    #region 낙하 중일때 쓰이는 변수들
    public float previousTime;
    public float fallTime = 0.8f;
    public float inputTimer = 0f;
    public float inputDelay = 0.15f;

    [SerializeField] protected float placementDelay_timer = 0f;
    [SerializeField] public float placementDelay = 0.5f;
    #endregion

    #region 회전 관련 변수들
    public Vector3 rotationPoint;

    //0, -90, 180, 90
    //0 --> -90, -90 --> 180, 180 --> 90, 90 --> 0
    protected int[,] WallKick_Clockwise_x = {   { 0, -1, -1, 0, -1 }, {0, 1, 1, 0, 1 },     {0, 1, 1, 0, 1 },    {0, -1, -1, 0, -1 } };
    protected int[,] WallKick_Clockwise_y = {   {0, 0, 1, -2, -2},    {0, 0, -1, 2, 2},     {0, 0, 1, -2, -2},  {0, 0, -1, 2, 2} };
    protected int[,] I_WallKick_Clockwise_x = { {0, -2, 1, -2, 1},    {0, -1, 2, -1, 2},    {0, 2, -1, 2, -1 }, {0, 1, -2, 1, -2} };
    protected int[,] I_WallKick_Clockwise_y = { {0, 0, 0, -1, 2},     {0, 0, 0, 2, -1 },    {0, 0, 0, 1, -2 },  {0, 0, 0, -2, 1} };

    protected int previousRotation, currentRotation;

    Quaternion initialRotation;
    #endregion

    /// <summary>
    /// Creates a short, non-bloom landing trail above every cell in a locked piece.
    /// The particle systems destroy themselves, so no scene or prefab setup is required.
    /// </summary>
    public static void PlayLandingEffect(Transform piece)
    {
        if (piece == null) return;
        foreach (Transform cell in piece) CreateLandingParticles(cell);
    }

    public static void PlayLandingEffect(IReadOnlyList<Transform> cells)
    {
        if (cells == null) return;
        for (int i = 0; i < cells.Count; i++) CreateLandingParticles(cells[i]);
    }

    private static void CreateLandingParticles(Transform cell)
    {
        if (cell == null) return;

        SpriteRenderer sprite = cell.GetComponent<SpriteRenderer>();
        Color particleColor = sprite != null ? sprite.color : Color.white;
        particleColor.a = 0.9f;

        GameObject effect = new GameObject("LandingTrailFX");
        effect.SetActive(false);
        effect.layer = 7; // Keep landing feedback out of the bloom-only layer.
        effect.transform.position = cell.position + new Vector3(0f, 0.35f, -0.05f);

        ParticleSystem particles = effect.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.45f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        main.startColor = particleColor;
        main.maxParticles = 12;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)5, (short)8)
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.55f, 0.08f, 0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f)));

        ParticleSystemRenderer particleRenderer = effect.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sortingOrder = 4;
        if (sprite != null && sprite.sharedMaterial != null)
            particleRenderer.sharedMaterial = sprite.sharedMaterial;
        effect.SetActive(true);
        particles.Play();
    }

    private static void CreateLineClearLight(Transform block)
    {
        if (block == null) return;

        SpriteRenderer source = block.GetComponent<SpriteRenderer>();
        GameObject effect = new GameObject("LineClearLightFX");
        effect.SetActive(false);
        effect.layer = 7;
        effect.transform.position = block.position + new Vector3(0f, 0f, -0.06f);

        ParticleSystem particles = effect.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.12f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startColor = new Color(1f, 0.78f, 0.38f, 0.7f);
        main.maxParticles = 8;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)3, (short)5) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.35f, 0.35f, 0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        ParticleSystemRenderer particleRenderer = effect.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sortingOrder = source != null ? source.sortingOrder + 2 : 4;
        if (source != null && source.sharedMaterial != null)
            particleRenderer.sharedMaterial = source.sharedMaterial;

        effect.SetActive(true);
        particles.Play();
    }

    public static IEnumerator AnimateLineClearCell(Transform block)
    {
        if (block == null) yield break;
        CreateLineClearLight(block);
        Vector3 originalScale = block.localScale;
        SpriteRenderer sprite = block.GetComponent<SpriteRenderer>();
        if (sprite != null)
            sprite.color = Color.Lerp(sprite.color, new Color(1f, 0.72f, 0.35f, sprite.color.a), 0.45f);
        float elapsed = 0f;

        while (block != null && elapsed < LineClearStepDelay)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / LineClearStepDelay);
            float scale = Mathf.Lerp(1f, 0f, t * t);
            block.localScale = originalScale * scale;
            yield return null;
        }

        if (block != null) block.localScale = Vector3.zero;
    }

    #region 고스트 피스 관련 변수
    public GameObject ghostPrefab;
    #endregion

    void Start()
    {
        initialRotation = gameObject.GetComponentInChildren<Transform>().rotation;
    }

    void LateUpdate()
    {
        foreach (Transform children in transform)
        {
            children.transform.rotation = Quaternion.identity;
        }
    }
}
