using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StartGameMatch : MonoBehaviour
{
    private string[] characterNames = { "Witch", "Puppeteer", "Mummy", "Ghost", "Goblin", "Dracula", "Zombie", "Random" };
    private int[] characterGauges = { 2, 4, 4, 6, 6, 8, 2, 4 };

    #region ReadyForStart
    [SerializeField] private Image player1CharacterImage;
    [SerializeField] private Image player2CharacterImage;
    [SerializeField] private Image player1CharacterName;
    [SerializeField] private Image player2CharacterName;
    [SerializeField] private Sprite[] characterfaceImages;
    [SerializeField] private Sprite[] characterImages;
    [SerializeField] private Sprite[] characterTextImages;
    [SerializeField] private GameObject[] player1characterSD;
    [SerializeField] private GameObject[] player2characterSD;
    [SerializeField] private GameObject[] player1Gauge;
    [SerializeField] private GameObject[] player2Gauge;

    [SerializeField] private Player1_TetrominoSpawner player1startGame;
    [SerializeField] private Player2_TetrominoSpawner player2startGame;

    [SerializeField] private GameObject CountDown;
    [SerializeField] private Image CountDownImage;
    [SerializeField] private Sprite[] CountDownImages;
    #endregion

    [SerializeField] private Image GameOverPlayer1Name;
    [SerializeField] private Image GameOverPlayer2Name;
    [SerializeField] private Image GameOverPlayer1Image;
    [SerializeField] private Image GameOverPlayer2Image;
    int player1characterIndex = 0;
    int player2characterIndex = 0;
    string player1Name;
    string player2Name;

    [SerializeField] private GameObject LoadingScreen;
    private static List<int> scenenLoadedPlayer = new List<int>();
    #region 타 스크립트 참조
    GameCharacter gameCharacter;
    public PvPLineController lineController;
    #endregion

    public bool gameStarted = false;
    private float startTime;
    public static float timeElapsed = 0f;

    public Image VsPlayer1;
    public Image VsPlayer2;
    public GameObject VsPlayer1object;
    public GameObject VsPlayer2object;
    public GameObject Vs;
    public Animator Vsanimator;
    public GameObject GamePlayer1;
    public GameObject GamePlayer2;
    public GameObject VsStart;

    private void OnEnable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession += SubscribeSession;
        SubscribeSession();
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= SubscribeSession;
        UnsubscribeSession();
    }

    private void SubscribeSession()
    {
        var session = OnlineManager.Instance.Session;
        if (session == null) return;
        session.OnPlayer1CharacterSet += FindCharacterIndex_Player1;
        session.OnPlayer2CharacterSet += FindCharacterIndex_Player2;
        session.OnCreateGridRequested += CreateGrid;
    }

    private void UnsubscribeSession()
    {
        var session = OnlineManager.Instance.Session;
        if (session == null) return;
        session.OnPlayer1CharacterSet -= FindCharacterIndex_Player1;
        session.OnPlayer2CharacterSet -= FindCharacterIndex_Player2;
        session.OnCreateGridRequested -= CreateGrid;
    }

    private void Start()
    {
        if (OnlineManager.Instance != null && OnlineManager.Instance.IsConnected)
        {
            if (OnlineManager.IsLocalTestMode) StartLocalTest();
            else CheckStartGame();
        }
    }

    void FindCharacterIndex_Player1(string player1NickName)
    {
        player1Name = player1NickName;
        player1characterIndex = Array.IndexOf(characterNames, player1NickName);
        player1CharacterImage.sprite = characterfaceImages[player1characterIndex];
        player1CharacterName.sprite = characterTextImages[player1characterIndex];
        VsPlayer1.sprite = characterImages[player1characterIndex];

        lineController.player1Index = player1characterIndex;

        if (player1characterSD[player1characterIndex] != null) player1characterSD[player1characterIndex].SetActive(true);
        if (player1Gauge[player1characterIndex] != null) player1Gauge[player1characterIndex].SetActive(true);

        GameOverPlayer1Name.sprite = characterTextImages[player1characterIndex];
        GameOverPlayer1Image.sprite = characterImages[player1characterIndex];
    }

    void FindCharacterIndex_Player2(string player2NickName)
    {
        player2Name = player2NickName;
        player2characterIndex = Array.IndexOf(characterNames, player2NickName);
        player2CharacterImage.sprite = characterfaceImages[player2characterIndex];
        player2CharacterName.sprite = characterTextImages[player2characterIndex];
        VsPlayer2.sprite = characterImages[player2characterIndex];

        lineController.player2Index = player2characterIndex;

        if (player2characterSD[player2characterIndex] != null) player2characterSD[player2characterIndex].SetActive(true);
        if (player2Gauge[player2characterIndex] != null) player2Gauge[player2characterIndex].SetActive(true);

        GameOverPlayer2Name.sprite = characterTextImages[player2characterIndex];
        GameOverPlayer2Image.sprite = characterImages[player2characterIndex];
    }

    void CheckStartGame()
    {
        // PUN2 버전은 PhotonNetwork.LocalPlayer.NickName에 캐릭터 이름을 넣어뒀다가 그대로
        // 방송하는 방식이었습니다. Fusion에는 그런 자동 동기화 닉네임이 없어서,
        // OnlineManager.LocalSelectedCharacterName에 로컬에서 고른 캐릭터 이름을 담아두는
        // 방식으로 바꿨습니다.
        string localCharacterName = OnlineManager.LocalSelectedCharacterName;

        if (OnlineManager.Instance.IsMasterClient) OnlineManager.Instance.Session.RPC_SetPlayer1Character(localCharacterName);
        else OnlineManager.Instance.Session.RPC_SetPlayer2Character(localCharacterName);

        VsStart.SetActive(true);
        Invoke(nameof(WaitForStart), 2f);
    }

    /// <summary>
    /// 로컬 테스트 모드(GameMode.Single) 전용 경로입니다. 상대방이 없으니
    /// RPC로 캐릭터를 주고받는 대신 양쪽 다 로컬에서 바로 세팅하고 바로 카운트다운을 시작합니다.
    /// </summary>
    private void StartLocalTest()
    {
        string localCharacterName = OnlineManager.LocalSelectedCharacterName;
        FindCharacterIndex_Player1(localCharacterName);
        FindCharacterIndex_Player2(localCharacterName);

        VsStart.SetActive(true);
        Invoke(nameof(CreateGrid), 2f);
    }

    void WaitForStart()
    {
        if (!OnlineManager.Instance.IsMasterClient) OnlineManager.Instance.Session.RPC_CreateGrid();
    }

    void CreateGrid()
    {
        StartCoroutine(CountDownToStartGame());
    }

    private IEnumerator CountDownToStartGame()
    {
        yield return new WaitForSeconds(2f);
        GamePlayer1.SetActive(true); GamePlayer2.SetActive(true);
        yield return new WaitForSeconds(1f);
        Vsanimator.SetTrigger("end");

        yield return new WaitForSeconds(1.5f);
        Vs.SetActive(false);
        yield return new WaitForSeconds(0.5f);
        CountDown.SetActive(true);

        CountDownImage.sprite = CountDownImages[2];
        yield return new WaitForSeconds(1f);
        CountDownImage.sprite = CountDownImages[1];
        yield return new WaitForSeconds(1f);
        CountDownImage.sprite = CountDownImages[0];
        yield return new WaitForSeconds(1f);
        CountDown.SetActive(false);
        gameStarted = true;

        VsPlayer1object.SetActive(false); VsPlayer2object.SetActive(false);

        if (OnlineManager.IsLocalTestMode)
        {
            // 로컬 테스트에서는 상대가 없으니 양쪽 보드를 전부 이 클라이언트가 시작시킵니다.
            player1startGame.StartGame();
            player2startGame.StartGame();
        }
        else
        {
            if (OnlineManager.Instance.IsMasterClient) player1startGame.StartGame();
            if (!OnlineManager.Instance.IsMasterClient) player2startGame.StartGame();
        }
    }

    private void Update()
    {
        if (gameStarted)
        {
            // PUN2 버전은 서버와 동기화된 PhotonNetwork.Time을 썼습니다. Fusion으로 동일하게
            // 동기화된 시간을 쓰려면 Runner.SimulationTime 등을 검토해야 하는데, 정확한 API를
            // 다시 확인해야 해서 일단 로컬 Time.time으로 대체해뒀습니다. (원본 코드에도
            // startTime이 실제로는 어디서도 대입되지 않아 사실상 항상 0이었습니다.)
            timeElapsed = Time.time - startTime;
        }
    }
}
