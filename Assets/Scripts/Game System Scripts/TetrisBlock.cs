using Fusion;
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
