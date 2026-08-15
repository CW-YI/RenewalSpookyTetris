using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ResultScreen : MonoBehaviour
{
    #region p1
    public TextMeshProUGUI p1_score_UI;

    public TextMeshProUGUI p1_piecesPlaced_UI;

    public TextMeshProUGUI p1_piecesPerSecond_UI;

    public TextMeshProUGUI p1_lines_UI;

    public TextMeshProUGUI p1_linesPerMinute_UI;

    public TextMeshProUGUI p1_activeSkillUsed_UI;

    public GameObject p1Win;
    public GameObject p1Lose;
    float p1_timeElapsed;
    #endregion

    #region p2
    public TextMeshProUGUI p2_score_UI;
    int p2_score;

    public TextMeshProUGUI p2_piecesPlaced_UI;
    int p2_piecesPlaced;

    public TextMeshProUGUI p2_piecesPerSecond_UI;
    int p2_piecesPerSecond;

    public TextMeshProUGUI p2_lines_UI;
    int p2_liens;

    public TextMeshProUGUI p2_linesPerMinute_UI;
    int p2_linesPerMinute;

    public TextMeshProUGUI p2_activeSkillUsed_UI;
    int p2_activeSkillUsed;

    public GameObject p2Win;
    public GameObject p2Lose;
    float p2_timeElapsed;
    #endregion

    private SessionSync Session => OnlineManager.Instance != null ? OnlineManager.Instance.Session : null;

    private void OnEnable()
    {
        ResetDisplay();
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnDisconnectedEvent += HandleDisconnected;

        if (Session != null)
        {
            Session.OnSyncP1Values += HandleSyncP1Values;
            Session.OnSyncP2Values += HandleSyncP2Values;
            if (Session.HasP1Result) HandleSyncP1Values(Session.P1Pieces, Session.P1Lines, Session.P1Skills, Session.P1Pps, Session.P1Lpm);
            if (Session.HasP2Result) HandleSyncP2Values(Session.P2Pieces, Session.P2Lines, Session.P2Skills, Session.P2Pps, Session.P2Lpm);
        }

        if (PvPLineController.MatchWinner == 1)
        {
            p1Win.SetActive(true); p2Lose.SetActive(true);
            Debug.Log("player1win");
        }
        else if (PvPLineController.MatchWinner == 2)
        {
            p2Win.SetActive(true); p1Lose.SetActive(true);
            Debug.Log("player2win");
        }

        if (LocalTwoPlayerMode.IsActive)
        {
            CalculateAndUpdateP1Values();
            CalculateAndUpdateP2Values();
        }
        else if (OnlineManager.Instance != null && OnlineManager.Instance.IsMasterClient)
        {
            // Master client calculates P1 values
            CalculateAndUpdateP1Values();
        }
        else
        {
            // Other clients calculate P2 values
            CalculateAndUpdateP2Values();
        }
    }

    private void ResetDisplay()
    {
        if (p1_score_UI != null) p1_score_UI.text = "0";
        if (p1_piecesPlaced_UI != null) p1_piecesPlaced_UI.text = "0";
        if (p1_piecesPerSecond_UI != null) p1_piecesPerSecond_UI.text = "0.00";
        if (p1_lines_UI != null) p1_lines_UI.text = "0";
        if (p1_linesPerMinute_UI != null) p1_linesPerMinute_UI.text = "0.00";
        if (p1_activeSkillUsed_UI != null) p1_activeSkillUsed_UI.text = "0";
        if (p2_score_UI != null) p2_score_UI.text = "0";
        if (p2_piecesPlaced_UI != null) p2_piecesPlaced_UI.text = "0";
        if (p2_piecesPerSecond_UI != null) p2_piecesPerSecond_UI.text = "0.00";
        if (p2_lines_UI != null) p2_lines_UI.text = "0";
        if (p2_linesPerMinute_UI != null) p2_linesPerMinute_UI.text = "0.00";
        if (p2_activeSkillUsed_UI != null) p2_activeSkillUsed_UI.text = "0";
        if (p1Win != null) p1Win.SetActive(false);
        if (p1Lose != null) p1Lose.SetActive(false);
        if (p2Win != null) p2Win.SetActive(false);
        if (p2Lose != null) p2Lose.SetActive(false);
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance != null) OnlineManager.Instance.OnDisconnectedEvent -= HandleDisconnected;

        if (Session != null)
        {
            Session.OnSyncP1Values -= HandleSyncP1Values;
            Session.OnSyncP2Values -= HandleSyncP2Values;
        }
    }

    void CalculateAndUpdateP1Values()
    {
        Player1_TetrisBlock.piecesPerSecond = (float)Player1_TetrisBlock.numberOfBlocksPlaced / StartGameMatch.timeElapsed;
        Player1_TetrisBlock.linesPerMinute = ((float)Player1_TetrisBlock.numberOfLinesDeleted / StartGameMatch.timeElapsed) * 60f;

        Session?.RPC_SyncP1Values(Player1_TetrisBlock.numberOfBlocksPlaced, Player1_TetrisBlock.numberOfLinesDeleted, Player1_TetrisBlock.numberOfActiveSkillUsed, Player1_TetrisBlock.piecesPerSecond, Player1_TetrisBlock.linesPerMinute);
    }

    void CalculateAndUpdateP2Values()
    {
        Player2_TetrisBlock.piecesPerSecond = (float)Player2_TetrisBlock.numberOfBlocksPlaced / StartGameMatch.timeElapsed;

        Player2_TetrisBlock.linesPerMinute = ((float)Player2_TetrisBlock.numberOfLinesDeleted / StartGameMatch.timeElapsed) * 60f;

        Session?.RPC_SyncP2Values(Player2_TetrisBlock.numberOfBlocksPlaced, Player2_TetrisBlock.numberOfLinesDeleted, Player2_TetrisBlock.numberOfActiveSkillUsed, Player2_TetrisBlock.piecesPerSecond, Player2_TetrisBlock.linesPerMinute);
    }

    private void HandleSyncP1Values(int pieces, int lines, int skills, float piecesPerSecond, float linesPerMinute)
    {
        p1_score_UI.text = PvPLineController.P1_roundWon.ToString();
        p1_piecesPlaced_UI.text = pieces.ToString();
        p1_piecesPerSecond_UI.text = float.IsNaN(piecesPerSecond) ? "0.00" : piecesPerSecond.ToString("F2");
        p1_lines_UI.text = lines.ToString();
        p1_linesPerMinute_UI.text = float.IsNaN(linesPerMinute) ? "0.00" : linesPerMinute.ToString("F2");
        p1_activeSkillUsed_UI.text = skills.ToString();
    }

    private void HandleSyncP2Values(int pieces, int lines, int skills, float piecesPerSecond, float linesPerMinute)
    {
        p2_score_UI.text = PvPLineController.P2_roundWon.ToString();
        p2_piecesPlaced_UI.text = pieces.ToString();
        p2_piecesPerSecond_UI.text = float.IsNaN(piecesPerSecond) ? "0.00" : piecesPerSecond.ToString("F2");
        p2_lines_UI.text = lines.ToString();
        p2_linesPerMinute_UI.text = float.IsNaN(linesPerMinute) ? "0.00" : linesPerMinute.ToString("F2");
        p2_activeSkillUsed_UI.text = skills.ToString();
    }

    public void ReturnToLobby()
    {
        StartCoroutine(LeaveAndLoadLobby());
    }

    private IEnumerator LeaveAndLoadLobby()
    {
        if (OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
        {
            Debug.Log("세션 연결을 종료합니다.");
            OnlineManager.Instance.Disconnect();
            while (OnlineManager.Instance.IsConnected) yield return null; // 연결이 끊길 때까지 대기
        }

        SceneManager.LoadScene("OnlineLobby");
    }

    private void HandleDisconnected()
    {
        if (LocalTwoPlayerMode.IsActive) return;
        Debug.Log("Fusion 세션 연결이 종료되었습니다.");
        SceneManager.LoadScene("MainMenu");
    }
}
