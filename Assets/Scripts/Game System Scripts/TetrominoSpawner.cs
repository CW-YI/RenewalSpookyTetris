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
    // 인형사 액티브 원격 리빌 조율: 시전자 반대편 클라이언트에서, 상대가 보는 마리오네트 연출의
    // 개별 블록 sew 트윈이 끝나는 시점까지 실제 고정 블록의 렌더러를 숨겨 둔다. RPC_TetrominoLockedCell
    // (그리드 동기화)과 RPC_Puppeteer_ActiveVisual(연출)이 서로 독립적으로 도착하기 때문에, 인덱스로
    // 매칭시켜 어느 쪽이 먼저 도착하든 올바르게 처리한다.
    private bool puppeteerRevealArmed;
    private readonly Transform[] puppeteerPendingCells = new Transform[4];
    private readonly bool[] puppeteerCellRevealed = new bool[4];

    public void Puppeteer_ArmPendingReveal()
    {
        puppeteerRevealArmed = true;
        for (int i = 0; i < 4; i++) { puppeteerPendingCells[i] = null; puppeteerCellRevealed[i] = false; }
    }

    // 연출 쪽에서 블록별 sew 트윈이 끝날 때마다 호출된다. 락 셀 RPC가 아직 도착하지 않았어도
    // 신호만 먼저 기록해 뒀다가, 셀이 생성되는 즉시(Puppeteer_RegisterLockedCell) 바로 보이게 한다.
    public void Puppeteer_RevealCell(int index)
    {
        if (!puppeteerRevealArmed || index < 0 || index > 3) return;
        puppeteerCellRevealed[index] = true;
        if (puppeteerPendingCells[index] != null) SetCellVisible(puppeteerPendingCells[index], true);
    }

    // 연출 종료(onFinished) 시 호출되는 안전망이다. RPC 유실/취소 등으로 reveal 신호가 오지 않은
    // 셀이 있어도 여기서 강제로 표시해, 블록이 영구히 숨겨진 채로 남는 일이 없도록 한다.
    public void Puppeteer_DisarmPendingReveal()
    {
        for (int i = 0; i < 4; i++)
            if (puppeteerPendingCells[i] != null) SetCellVisible(puppeteerPendingCells[i], true);
        puppeteerRevealArmed = false;
        for (int i = 0; i < 4; i++) { puppeteerPendingCells[i] = null; puppeteerCellRevealed[i] = false; }
    }

    // HandleRemoteLockCell에서 락 셀을 새로 만든 직후 호출한다. Arm되지 않은 상태(=인형사 액티브가
    // 아닌 일반 락)에서는 아무 효과가 없다. reveal 신호가 이미 도착해 있었다면 즉시 보이게 하고,
    // 아직이면 숨긴 채로 등록해 둔다.
    protected void Puppeteer_RegisterLockedCell(int index, Transform cell)
    {
        if (!puppeteerRevealArmed || index < 0 || index > 3 || cell == null) return;
        puppeteerPendingCells[index] = cell;
        SetCellVisible(cell, puppeteerCellRevealed[index]);
    }

    private static void SetCellVisible(Transform cell, bool visible)
    {
        SpriteRenderer[] renderers = cell.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].enabled = visible;
    }
}
