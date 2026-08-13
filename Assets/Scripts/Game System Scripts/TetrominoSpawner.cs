using UnityEngine;

/// <summary>
/// 테트로미노 스포너 베이스 클래스입니다. 실제 로직은 Player1_TetrominoSpawner /
/// Player2_TetrominoSpawner에 있습니다.
///
/// 이 스크립트 자체는 RPC를 주고받지 않고 Runner.Spawn()만 호출하면 되기 때문에
/// NetworkBehaviour로 바꿀 필요 없이 그냥 MonoBehaviour로 남겨뒀습니다.
/// </summary>
public class TetrominoSpawner : MonoBehaviour
{
}
