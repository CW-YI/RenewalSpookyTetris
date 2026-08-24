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
    private static readonly Vector2 DefaultVsIllustrationSize = new Vector2(1900f, 1100f);
    private static readonly Vector2 DraculaVsIllustrationSize = new Vector2(1425f, 825f);
    private static readonly Vector3 DefaultCharacterNameScale = new Vector3(1.68f, 2.4f, 2.4f);
    private static readonly Vector3 DraculaCharacterNameScale = DefaultCharacterNameScale * 0.8f;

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
    public bool InitialVersusFinished { get; private set; }

    // Start()에서 한 번만 OnlineManager.Instance.IsConnected를 확인하면, OnlineManager의
    // StartLocalTestSession()/StartSharedSession()이 비동기라서 연결이 끝나기 전에 이 체크가
    // 먼저 실행되어버리는 경우가 있었습니다(특히 로비 씬을 거치지 않고 OnlineTetris 씬을
    // 바로 열어서 Play 했을 때). 그래서 "이미 연결되어 있으면 즉시" + "연결이 나중에
    // 끝나면 이벤트로" 두 경로를 모두 처리하도록 바꿨고, hasStartedFlow로 중복 실행을 막습니다.
    private bool hasStartedFlow = false;
    private bool hasPlayer1Character = false;
    private bool hasPlayer2Character = false;
    private bool gameCountdownScheduled = false;
    private bool gridCreationStarted = false;
    private const int GameCharacterMessage = 20;

    private void OnEnable()
    {
        Debug.Log($"[StartGameMatch] OnEnable() 호출됨. OnlineManager.Instance={(OnlineManager.Instance == null ? "null" : "있음")}");
        if (OnlineManager.Instance == null)
        {
            // OnlineManager가 이 컴포넌트보다 늦게 생성/활성화되는 씬 초기화 순서 문제를
            // 대비한 방어 코드입니다. 매 프레임 확인하다가 생기는 즉시 구독합니다.
            Debug.Log("[StartGameMatch] OnlineManager.Instance가 아직 없음 - 생길 때까지 대기 코루틴 시작");
            StartCoroutine(WaitForOnlineManagerThenSubscribe());
            return;
        }

        SubscribeToOnlineManager();
    }

    private IEnumerator WaitForOnlineManagerThenSubscribe()
    {
        while (OnlineManager.Instance == null) yield return null;
        Debug.Log("[StartGameMatch] OnlineManager.Instance가 뒤늦게 감지됨 - 지금 구독합니다.");
        SubscribeToOnlineManager();
    }

    private void SubscribeToOnlineManager()
    {
        OnlineManager.Instance.OnConnectedToSession += HandleConnected;
        OnlineManager.Instance.OnCharacterSelectState += HandleGameState;

        if (!OnlineManager.IsLocalTestMode)
        {
            if (OnlineManager.Instance.TryGetReliableState(GameCharacterMessage, 1, out int player1State))
                HandleGameState(GameCharacterMessage, 1, player1State);
            if (OnlineManager.Instance.TryGetReliableState(GameCharacterMessage, 2, out int player2State))
                HandleGameState(GameCharacterMessage, 2, player2State);
        }

        Debug.Log($"[StartGameMatch] SubscribeToOnlineManager: IsConnected={OnlineManager.Instance.IsConnected}");
        // 이전 씬(로비/캐릭터선택)을 거쳐 들어온 경우처럼 이미 연결이 끝나있는 상태라면
        // OnConnectedToSession 이벤트가 이 씬에서는 다시 발생하지 않으므로 즉시 확인합니다.
        if (OnlineManager.Instance.IsConnected) HandleConnected();
    }

    private void OnDisable()
    {
        if (OnlineManager.Instance == null) return;
        OnlineManager.Instance.OnConnectedToSession -= HandleConnected;
        OnlineManager.Instance.OnCharacterSelectState -= HandleGameState;
    }

    private void SubscribeSession()
    {
        var session = OnlineManager.Instance.Session;
        Debug.Log($"[StartGameMatch] SubscribeSession 호출. session={(session == null ? "null" : "있음")}");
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

    private void HandleConnected()
    {
        Debug.Log($"[StartGameMatch] HandleConnected() 호출됨. hasStartedFlow={hasStartedFlow}, IsLocalTestMode={OnlineManager.IsLocalTestMode}");
        if (hasStartedFlow) return;
        hasStartedFlow = true;

        if (OnlineManager.IsLocalTestMode) StartLocalTest();
        else CheckStartGame();
    }

    void FindCharacterIndex_Player1(string player1NickName)
    {
        Debug.Log($"[StartGameMatch] FindCharacterIndex_Player1('{player1NickName}') 호출");
        player1Name = player1NickName;
        player1characterIndex = Array.IndexOf(characterNames, player1NickName);
        player1CharacterImage.sprite = characterfaceImages[player1characterIndex];
        player1CharacterName.sprite = characterTextImages[player1characterIndex];
        player1CharacterName.rectTransform.localScale = characterNames[player1characterIndex] == "Dracula" ? DraculaCharacterNameScale : DefaultCharacterNameScale;
        VsPlayer1.sprite = characterImages[player1characterIndex];
        VsPlayer1.rectTransform.sizeDelta = characterNames[player1characterIndex] == "Dracula" ? DraculaVsIllustrationSize : DefaultVsIllustrationSize;

        lineController.player1Index = player1characterIndex;

        if (player1characterSD[player1characterIndex] != null) player1characterSD[player1characterIndex].SetActive(true);
        if (player1Gauge[player1characterIndex] != null) player1Gauge[player1characterIndex].SetActive(true);

        GameOverPlayer1Name.sprite = characterTextImages[player1characterIndex];
        GameOverPlayer1Image.sprite = characterImages[player1characterIndex];
        Debug.Log("[StartGameMatch] FindCharacterIndex_Player1 완료");
    }

    void FindCharacterIndex_Player2(string player2NickName)
    {
        Debug.Log($"[StartGameMatch] FindCharacterIndex_Player2('{player2NickName}') 호출");
        player2Name = player2NickName;
        player2characterIndex = Array.IndexOf(characterNames, player2NickName);
        player2CharacterImage.sprite = characterfaceImages[player2characterIndex];
        player2CharacterName.sprite = characterTextImages[player2characterIndex];
        player2CharacterName.rectTransform.localScale = characterNames[player2characterIndex] == "Dracula" ? DraculaCharacterNameScale : DefaultCharacterNameScale;
        VsPlayer2.sprite = characterImages[player2characterIndex];
        VsPlayer2.rectTransform.sizeDelta = characterNames[player2characterIndex] == "Dracula" ? DraculaVsIllustrationSize : DefaultVsIllustrationSize;

        lineController.player2Index = player2characterIndex;

        if (player2characterSD[player2characterIndex] != null) player2characterSD[player2characterIndex].SetActive(true);
        if (player2Gauge[player2characterIndex] != null) player2Gauge[player2characterIndex].SetActive(true);

        GameOverPlayer2Name.sprite = characterTextImages[player2characterIndex];
        GameOverPlayer2Image.sprite = characterImages[player2characterIndex];
        Debug.Log("[StartGameMatch] FindCharacterIndex_Player2 완료");
    }

    void CheckStartGame()
    {
        // PUN2 버전은 PhotonNetwork.LocalPlayer.NickName에 캐릭터 이름을 넣어뒀다가 그대로
        // 방송하는 방식이었습니다. Fusion에는 그런 자동 동기화 닉네임이 없어서,
        // OnlineManager.LocalSelectedCharacterName에 로컬에서 고른 캐릭터 이름을 담아두는
        // 방식으로 바꿨습니다.
        string localCharacterName = OnlineManager.LocalSelectedCharacterName;
        int characterIndex = Array.IndexOf(characterNames, localCharacterName);
        if (characterIndex < 0 || characterIndex >= characterNames.Length) characterIndex = 7;
        int playerSlot = OnlineManager.Instance.IsMasterClient ? 1 : 2;
        OnlineManager.Instance.SendCharacterSelectState(GameCharacterMessage, playerSlot, characterIndex);
    }

    private void HandleGameState(int messageType, int playerSlot, int value)
    {
        if (OnlineManager.IsLocalTestMode) return;
        if (messageType != GameCharacterMessage || value < 0 || value >= characterNames.Length) return;

        if (playerSlot == 1)
        {
            FindCharacterIndex_Player1(characterNames[value]);
            hasPlayer1Character = true;
        }
        else if (playerSlot == 2)
        {
            FindCharacterIndex_Player2(characterNames[value]);
            hasPlayer2Character = true;
        }

        TryStartOnlineGame();
    }

    private void TryStartOnlineGame()
    {
        if (OnlineManager.IsLocalTestMode) return;
        if (!hasPlayer1Character || !hasPlayer2Character || gameCountdownScheduled) return;
        gameCountdownScheduled = true;
        VsStart.SetActive(true);
        Debug.Log("[StartGameMatch] Both character states received. Starting game countdown.");
        Invoke(nameof(CreateGrid), 2f);
    }

    /// <summary>
    /// 로컬 테스트 모드(GameMode.Single) 전용 경로입니다. 상대방이 없으니
    /// RPC로 캐릭터를 주고받는 대신 양쪽 다 로컬에서 바로 세팅하고 바로 카운트다운을 시작합니다.
    /// </summary>
    private void StartLocalTest()
    {
        Debug.Log("[StartGameMatch] StartLocalTest() 진입");
        if (gameCountdownScheduled) return;
        gameCountdownScheduled = true;
        if (LocalTwoPlayerMode.IsActive)
        {
            FindCharacterIndex_Player1(LocalTwoPlayerMode.Player1Character);
            FindCharacterIndex_Player2(LocalTwoPlayerMode.Player2Character);
        }
        else
        {
            string localCharacterName = OnlineManager.LocalSelectedCharacterName;
            FindCharacterIndex_Player1(localCharacterName);
            FindCharacterIndex_Player2(localCharacterName);
        }

        VsStart.SetActive(true);
        Debug.Log("[StartGameMatch] StartLocalTest: CreateGrid를 2초 뒤 호출 예약");
        Invoke(nameof(CreateGrid), 2f);
    }

    void WaitForStart()
    {
        TryStartOnlineGame();
    }

    void CreateGrid()
    {
        if (gridCreationStarted)
        {
            Debug.LogWarning("[StartGameMatch] 중복 CreateGrid 요청을 무시합니다.");
            return;
        }

        gridCreationStarted = true;
        Debug.Log("[StartGameMatch] CreateGrid() 호출됨 -> CountDownToStartGame 코루틴 시작");
        StartCoroutine(CountDownToStartGame());
    }

    private IEnumerator CountDownToStartGame()
    {
        ResetMatchValues();
        Debug.Log("[StartGameMatch] CountDownToStartGame 코루틴 진입, 2초 대기 시작");
        yield return new WaitForSeconds(2f);
        if (PvEMode.IsActive)
        {
            // PvE는 VS 배너/일러스트가 사라지는 순간에 게임판(플레이 UI)도 함께
            // 나타나야 자연스럽다. 미리 켜두면 VS 연출이 끝나기 전에 뒤에서
            // 플레이 UI가 먼저 보여 부자연스러워진다.
            yield return new WaitForSeconds(1f);
            Vsanimator.SetTrigger("end");

            if (GamePlayer1 != null) GamePlayer1.SetActive(true);
            if (GamePlayer2 != null) GamePlayer2.SetActive(false);
            PreparePassivesForCountdown();
            // PvE는 VS 배너/일러스트가 사라지는 순간 바로 보스 애니메이션이 보여야
            // 하고, 3-2-1 카운트다운 없이 곧장 전투가 시작된다.
            if (Vs != null) Vs.SetActive(false);
            if (VsPlayer1object != null) VsPlayer1object.SetActive(false);
            if (VsPlayer2object != null) VsPlayer2object.SetActive(false);
            if (VsStart != null) VsStart.SetActive(false);
            InitialVersusFinished = true;
            yield return new WaitForSeconds(0.5f);
        }
        else
        {
            Debug.Log($"[StartGameMatch] GamePlayer1/2 SetActive(true) 호출 직전. GamePlayer1={(GamePlayer1 == null ? "null!!" : "있음")}, GamePlayer2={(GamePlayer2 == null ? "null!!" : "있음")}");
            GamePlayer1.SetActive(true); GamePlayer2.SetActive(true);
            PreparePassivesForCountdown();
            Debug.Log("[StartGameMatch] GamePlayer1/2 SetActive(true) 완료");
            yield return new WaitForSeconds(1f);
            Vsanimator.SetTrigger("end");

            yield return new WaitForSeconds(1.5f);
            Vs.SetActive(false);
            InitialVersusFinished = true;
            yield return new WaitForSeconds(0.5f);
            CountDown.SetActive(true);

            CountDownImage.sprite = CountDownImages[2];
            yield return new WaitForSeconds(1f);
            CountDownImage.sprite = CountDownImages[1];
            yield return new WaitForSeconds(1f);
            CountDownImage.sprite = CountDownImages[0];
            yield return new WaitForSeconds(1f);
            CountDown.SetActive(false);
        }

        startTime = Time.time;
        timeElapsed = 0f;
        gameStarted = true;

        VsPlayer1object.SetActive(false); VsPlayer2object.SetActive(false);

        if (OnlineManager.IsLocalTestMode)
        {
            Debug.Log("[StartGameMatch] 로컬 모드: player1startGame.StartGame() 호출");
            player1startGame.StartGame();
            if (PvEMode.IsActive)
            {
                // PvE도 로컬 테스트 세션을 사용하지만 상대 보드/조각은 필요하지 않습니다.
                // 기존에 만들어진 2P 미리보기까지 정리해 보스 영역에 블록이 남지 않게 합니다.
                player2startGame.ClearAllVisuals();
                if (GamePlayer2 != null) GamePlayer2.SetActive(false);
            }
            else
            {
                // 캐릭터 스킬 테스트 중에도 상대 그리드에 테트로미노가 계속 떨어져야 공격/방어 스킬을
                // 곧바로 확인할 수 있어서, 2인 로컬 모드가 아니어도 항상 Player2 보드를 시작합니다.
                // (Player2_TetrisBlock 쪽에서 방향키 입력은 로컬 2인 모드가 아닐 때 무시하도록 막아둬서
                // 내 그리드 조작과 겹치지 않습니다.)
                Debug.Log("[StartGameMatch] 로컬 모드: player2startGame.StartGame() 호출 (상대 그리드 자동 낙하)");
                player2startGame.StartGame();
            }
        }
        else
        {
            if (OnlineManager.Instance.IsMasterClient) player1startGame.StartGame();
            if (!OnlineManager.Instance.IsMasterClient) player2startGame.StartGame();
        }
        Debug.Log("[StartGameMatch] CountDownToStartGame 코루틴 완료");
    }

    private void PreparePassivesForCountdown()
    {
        Player1_TetrisBlock.EnsureGridInitialized();
        Player2_TetrisBlock.EnsureGridInitialized();

        FindAnyObjectByType<Mummy>()?.PreparePassiveForIntro();
        FindAnyObjectByType<Witch>()?.PreparePassiveForIntro();
        FindAnyObjectByType<Puppeteer>()?.PreparePassiveForIntro();
        FindAnyObjectByType<Ghost>()?.PreparePassiveForIntro();
        FindAnyObjectByType<Dracula>()?.PreparePassiveForIntro();
        Debug.Log("[StartGameMatch] Passive presentation started before the 3-second countdown.");
    }

    private void ResetMatchValues()
    {
        Player1_TetrisBlock.leftMostXAxis = 9;
        Player1_TetrisBlock.width = 18;
        Player1_TetrisBlock.bottomHeight = 3;
        Player2_TetrisBlock.leftMostXAxis = 32;
        Player2_TetrisBlock.width = 41;
        Player2_TetrisBlock.bottomHeight = 3;
        Player1_TetrisBlock.ResetMatchStatistics();
        Player2_TetrisBlock.ResetMatchStatistics();
        PvPLineController.ResetMatchScore();
        Debug.Log("[StartGameMatch] Match score reset: 0:0");
        timeElapsed = 0f;
        lineController?.ResetMatchValues();
        FindAnyObjectByType<GameCharacter>()?.ResetForNewMatch();
        Dracula.ResetPassiveState();
        OnlineManager.Instance?.Session?.ResetResultCache();
    }

    public void HideGameBoards()
    {
        if (GamePlayer1 != null) GamePlayer1.SetActive(false);
        if (GamePlayer2 != null) GamePlayer2.SetActive(false);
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
