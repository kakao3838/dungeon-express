using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 오프닝 이후 사무실(TownScene)에서 시작해 정글 던전 첫 배달을 마칠 때까지 이어지는 튜토리얼 진행기입니다.
// 사장 대사 → 이동/상호작용 안내 → PC에서 의뢰 접수 → 문(던전 선택) → 정글 키 안내 → 배송 완료 후 전화 순서로 흘러갑니다.
// 씬을 넘어가도 이어지도록 DontDestroyOnLoad 입니다. UI는 Dungeon Express > Build Tutorial 로 TownScene에 만들어집니다.
public class TutorialManager : MonoBehaviour
{
    private const string DungeonEnteredFlag = "tutorial_dungeon_entered";
    public static TutorialManager Instance { get; private set; }

    // 튜토리얼 동안 플레이어 키 입력/공격/태블릿을 막기 위한 값들
    public static bool InputLocked => Instance != null && Instance.scriptedLock;
    public static bool BlocksMenu =>
        Instance != null && Instance.runTutorial && !completed && Instance.townActive;

    // 한 번 끝난 튜토리얼은 사무실로 다시 돌아와도 반복하지 않음
    private static bool completed;

    private enum Phase { Idle, Intro, WaitMove, WaitPC, PCMenu, AfterPC, Dungeon, Done }

    [Header("설정")]
    [Tooltip("끄면 튜토리얼 없이 바로 플레이할 수 있음 (테스트용)")]
    public bool runTutorial = true;
    public QuestData tutorialQuest;
    public string townSceneName = "TownScene";
    [Tooltip("자동 이동할 때 사장 앞에서 멈출 거리")]
    public float stopDistanceFromBoss = 2.5f;

    [Header("연결 - 대사창")]
    public GameObject dialoguePanel;
    public TMP_Text speakerText;
    public TMP_Text lineText;
    public GameObject nextHint;
    public Button dialogueButton;

    [Header("연결 - 키 안내")]
    public GameObject keyGuidePanel;
    public TMP_Text keyGuideTitle;
    public RectTransform keyGuideRows;
    public GameObject keyGuideRowTemplate; // 자식: Keys(키캡이 들어갈 곳), Label
    public GameObject keyCapTemplate;      // 자식: Label
    public GameObject keyGuideRowPrefab;
    public GameObject keyCapPrefab;
    public Button keyGuideConfirmButton;

    [Header("Tutorial slides")]
    public TutorialSlideController tutorialSlides;

    [Header("연결 - PC")]
    public PCBoardUI pcBoard; // 튜토리얼도 일반 PC 화면을 그대로 씀 (목록에는 튜토리얼 퀘스트 하나만 보여줌)

    [Header("연결 - 던전 선택")]
    public GameObject dungeonPanel;
    public Button dungeonJungleButton;
    public Image dungeonJungleImage;
    public Button dungeonEnterButton;
    public Button dungeonCloseButton;

    [Header("연결 - 선택지 / 토스트")]
    public GameObject choicePanel;
    public Button choiceYesButton;
    public Button choiceNoButton;
    public GameObject toastPanel;
    public TMP_Text toastText;

    private const string Boss = "사장";
    private const string Me = "플레이어";

    private static readonly Color JungleSelectedColor = new Color(0.85f, 0.15f, 0.15f);
    private static readonly Color JungleIdleColor = new Color(0.87f, 0.87f, 0.87f);

    private Phase phase = Phase.Idle;
    private bool townActive;
    private bool scriptedLock;
    private bool doorBusy;
    private bool doorIntroShown;
    private bool dungeonGuideShown;
    private bool jungleSelected;
    private bool subscribedQuest;
    private bool holdingPause;
    private Coroutine toastRoutine;

    private PlayerController player;
    private QuestGiverTrigger bossGiver;
    private OfficePC pc;

    // 버튼 클릭 신호
    private bool advanceClicked;
    private bool pcRequestTabOpened;
    private bool pcQuestAccepted;
    private bool keyGuideConfirmed;
    private int dungeonResult; // 0 대기, 1 입장, 2 닫기
    private int choiceResult;  // 0 대기, 1 예, 2 아니요
    private int shownFrame = -1;

    public bool WaitingForPC => phase == Phase.WaitPC;
    public bool DungeonGuideShown => dungeonGuideShown;
    private bool saveStateRestored;

    // Loading does not replay tutorial movement or dialog. The scene coordinator
    // may restart an incomplete tutorial separately after placing the player.
    public void RestoreSaveState(bool tutorialDone, bool guideShown)
    {
        StopAllCoroutines();
        if (pcBoard != null)
        {
            pcBoard.OnRequestTabOpened -= HandleRequestTabOpened;
            pcBoard.OnQuestAccepted -= HandleQuestAccepted;
        }
        if (subscribedQuest && QuestManager.Instance != null)
            QuestManager.Instance.OnQuestCompleted -= OnQuestCompleted;
        subscribedQuest = false;
        ReleasePause();
        LockInput(false);
        HideAll();
        completed = tutorialDone;
        dungeonGuideShown = guideShown;
        townActive = false;
        doorBusy = false;
        doorIntroShown = false;
        toastRoutine = null;
        phase = tutorialDone ? Phase.Done : Phase.Idle;
        if (!tutorialDone && QuestManager.Instance != null &&
            QuestManager.Instance.HasFlag(DungeonEnteredFlag))
        {
            phase = Phase.Dungeon;
            SubscribeQuestCompleted();
        }
        else if (!tutorialDone && QuestManager.Instance != null && QuestManager.Instance.IsQuestActive(tutorialQuest))
        {
            // A save made at the first dungeon door resumes after PC acceptance.
            phase = Phase.AfterPC;
            townActive = true;
            SubscribeQuestCompleted();
        }
        saveStateRestored = true;
    }

    public void ResumeAfterSaveLoad()
    {
        if (completed || QuestManager.Instance == null) return;
        if (QuestManager.Instance.IsQuestCompleted(tutorialQuest)) StartCoroutine(RunCall());
        else if (phase == Phase.Idle && runTutorial && SceneManager.GetActiveScene().name == townSceneName)
            StartCoroutine(RunTown());
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        completed = false;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); // 사무실로 돌아오면 씬에 있는 사본은 필요 없음
            return;
        }
        Instance = this;
        DialogView.Install(dialoguePanel, speakerText, lineText, () => advanceClicked = true, advance: true);
        if (dialoguePanel != null && dialoguePanel.TryGetComponent(out RectTransform dialogueRect))
        {
            dialogueRect.anchorMin = new Vector2(0.5f, 0f);
            dialogueRect.anchorMax = new Vector2(0.5f, 0f);
            dialogueRect.anchoredPosition = Vector2.zero;
            dialogueRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1920f);
        }
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        HideAll();
        BindButtons();
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (subscribedQuest && QuestManager.Instance != null) QuestManager.Instance.OnQuestCompleted -= OnQuestCompleted;
        ReleasePause();
        Instance = null;
    }

    void Start()
    {
        if (Instance != this) return;
        if (saveStateRestored) return;
        if (SaveLoadRequest.HasPending) return;
        var quests = QuestManager.Instance;
        completed = completed || (quests != null && quests.HasFlag(QuestManager.FlagTutorialDone));
        if (!runTutorial || completed)
        {
            townActive = false;
            phase = Phase.Done;
            return;
        }
        if (quests != null && quests.IsQuestCompleted(tutorialQuest))
        {
            phase = Phase.Dungeon;
            StartCoroutine(RunCall());
        }
        else if (quests != null && (quests.HasFlag(DungeonEnteredFlag) || quests.IsQuestActive(tutorialQuest)))
        {
            phase = Phase.Dungeon;
            SubscribeQuestCompleted();
        }
        else if (SceneManager.GetActiveScene().name == townSceneName)
        {
            StartCoroutine(RunTown());
        }
    }

    void BindButtons()
    {
        if (dialogueButton != null) dialogueButton.onClick.AddListener(() => advanceClicked = true);
        if (keyGuideConfirmButton != null) keyGuideConfirmButton.onClick.AddListener(() => keyGuideConfirmed = true);
        if (dungeonJungleButton != null) dungeonJungleButton.onClick.AddListener(() => SelectJungle(true));
        if (dungeonEnterButton != null) dungeonEnterButton.onClick.AddListener(() =>
        {
            if (jungleSelected) dungeonResult = 1;
            else ShowToast("입장할 던전을 먼저 선택하세요.");
        });
        if (dungeonCloseButton != null) dungeonCloseButton.onClick.AddListener(() => dungeonResult = 2);
        if (choiceYesButton != null) choiceYesButton.onClick.AddListener(() => choiceResult = 1);
        if (choiceNoButton != null) choiceNoButton.onClick.AddListener(() => choiceResult = 2);
    }

    void HideAll()
    {
        SetActive(dialoguePanel, false);
        SetActive(keyGuidePanel, false);
        SetActive(dungeonPanel, false);
        SetActive(choicePanel, false);
        SetActive(toastPanel, false);
        SetActive(keyGuideRowTemplate, false);
        SetActive(keyCapTemplate, false);
        SetActive(tutorialSlides != null ? tutorialSlides.gameObject : null, false);
    }

    static void SetActive(GameObject go, bool on)
    {
        if (go != null) go.SetActive(on);
    }

    // ---------- 사무실 튜토리얼 ----------

    IEnumerator RunTown()
    {
        Scene townScene = SceneManager.GetActiveScene();
        yield return null;
        if (SceneManager.GetActiveScene() != townScene) yield break;

        townActive = true;
        phase = Phase.Intro;

        player = FindTutorialPlayer();
        bossGiver = FindFirstObjectByType<QuestGiverTrigger>();
        pc = FindFirstObjectByType<OfficePC>();
        var door = FindFirstObjectByType<DungeonDoorTrigger>();
        if (player == null || door == null)
        {
            Debug.LogWarning("[Tutorial] 플레이어나 문을 찾지 못해 튜토리얼을 건너뜁니다.");
            townActive = false;
            phase = Phase.Done;
            yield break;
        }

        // 튜토리얼 중에는 사장이 직접 퀘스트를 주지 않음 (PC에서만 접수)
        if (bossGiver != null) bossGiver.enabled = false;

        // 문에서 들어와 사장 앞까지 자동으로 걸어감
        PlacePlayerNextToDoor(door.transform);
        yield return null;
        if (!CanContinueTown(townScene)) yield break;
        LockInput(true);
        float stopX = (bossGiver != null ? bossGiver.transform.position.x : player.transform.position.x - 8f) + stopDistanceFromBoss;
        player.ScriptedMove = -1f;
        while (player.transform.position.x > stopX)
        {
            yield return null;
            if (!CanContinueTown(townScene)) yield break;
        }
        player.ScriptedMove = 0f;
        yield return new WaitForSeconds(0.3f);

        yield return Say(Me, "배송 완료했습니다.");
        yield return Say(Boss, "오, 왔는가!");
        yield return Say(Boss, "이거 보게나. PC를 설치했다네. 이제 더는 직접 발로 뛰며 의뢰를 받아오지 않아도 된다는 게지.");
        yield return Say(Boss, "다 자네가 열심히 일해준 덕분이야. 앞으로도 수고해주게! 하하하!");
        yield return Say(Boss, "자, PC를 확인해 보게나.");
        CloseDialogue();

        // 이동 안내
        if (tutorialSlides != null)
        {
            tutorialSlides.Open();
            while (tutorialSlides.IsOpen) yield return null;
        }

        if (!CanContinueTown(townScene)) yield break;
        LockInput(false);
        phase = Phase.WaitMove;
        ShowKeyGuide("", new[] { new KeyRow(new[] { "W", "A", "S", "D" }, "를 눌러 이동할 수 있습니다.") }, false);
        float startX = player.transform.position.x;
        while (Mathf.Abs(player.transform.position.x - startX) < 1.5f)
        {
            yield return null;
            if (!CanContinueTown(townScene)) yield break;
        }

        // PC 상호작용 안내: PC 앞에 있을 때만 F 안내를 띄우고, 멀어지면 다시 이동 안내로 돌아감
        phase = Phase.WaitPC;
        bool showingPcGuide = false;
        ShowPcGuide(false);
        while (phase == Phase.WaitPC) // OnPCInteract가 phase를 바꿈
        {
            bool near = pc == null || pc.PlayerInRange;
            if (near != showingPcGuide)
            {
                showingPcGuide = near;
                ShowPcGuide(near);
            }
            yield return null;
        }
        HideKeyGuide();

        yield return RunPC();

        // PC를 마치면 문으로 안내
        phase = Phase.AfterPC;
        ShowKeyGuide("", new[] { new KeyRow(new[] { "F" }, "문 앞에서 F키를 눌러 던전을 선택할 수 있습니다.") }, false);
    }

    private static PlayerController FindTutorialPlayer()
    {
        return PersistentPlayer.Instance != null
            ? PersistentPlayer.Instance.GetComponent<PlayerController>()
            : FindFirstObjectByType<PlayerController>();
    }

    private bool CanContinueTown(Scene townScene)
    {
        if (player != null && SceneManager.GetActiveScene() == townScene) return true;
        LockInput(false);
        HideKeyGuide();
        townActive = false;
        return false;
    }

    void ShowPcGuide(bool nearPC)
    {
        if (nearPC)
            ShowKeyGuide("", new[] { new KeyRow(new[] { "F" }, "PC 앞에서 F키를 눌러 상호작용할 수 있습니다.") }, false);
        else
            ShowKeyGuide("", new[] { new KeyRow(new[] { "W", "A", "S", "D" }, "를 눌러 PC 앞으로 이동하세요.") }, false);
    }

    void PlacePlayerNextToDoor(Transform door)
    {
        PlaceNextToDoor(player, door);
    }

    // 문 왼쪽 바닥 위에 플레이어를 세움. 던전에서 돌아올 때는 던전의 높이(y)가 남아 있어서
    // x만 옮기면 바닥 아래로 떨어지므로, 바닥을 찾아서 y도 맞춤
    // (DeathManager도 죽은 뒤 사무실에서 부활할 때 같은 자리를 씀)
    public static void PlaceNextToDoor(PlayerController p, Transform door)
    {
        Vector3 pos = p.transform.position;
        pos.x = door.position.x - 0.8f;
        pos.y = door.position.y - 0.55f; // 바닥을 못 찾을 때를 위한 기본값
        p.transform.position = pos;
        Physics2D.SyncTransforms(); // 옮긴 위치를 콜라이더 범위(bounds)에 바로 반영

        // 트리거(문, PC 범위 등)와 플레이어 자신은 건너뛰고 가장 위쪽의 실제 바닥을 찾음
        var col = p.GetComponent<Collider2D>();
        var hits = Physics2D.RaycastAll(new Vector2(pos.x, door.position.y + 3f), Vector2.down, 20f, p.groundLayer);
        foreach (var hit in hits)
        {
            if (hit.collider.isTrigger || hit.collider.transform.root == p.transform.root) continue;
            if (col != null) pos.y = hit.point.y + (p.transform.position.y - col.bounds.min.y) + 0.02f;
            break;
        }

        p.transform.position = pos;
        var body = p.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
    }

    // OfficePC에서 호출
    public void OnPCInteract()
    {
        if (phase == Phase.WaitPC) phase = Phase.PCMenu;
    }

    IEnumerator RunPC()
    {
        pcRequestTabOpened = false;
        pcQuestAccepted = false;

        if (pcBoard != null)
        {
            pcBoard.OnRequestTabOpened += HandleRequestTabOpened;
            pcBoard.OnQuestAccepted += HandleQuestAccepted;
            // 튜토리얼 중에는 튜토리얼 퀘스트 하나만 보여주고 PC를 닫을 수 없게 함
            // 접수 버튼은 사장이 "접수해보게나"라고 할 때까지 숨겨 둠 (설명을 읽기 전에 먼저 눌러서 튜토리얼이 막히지 않게)
            pcBoard.Open(new List<QuestData> { tutorialQuest }, false, false);
        }

        yield return Say(Boss, "PC에서는 의뢰를 받을 수 있다네.");

        // 대사를 읽는 동안 플레이어가 이미 '의뢰 접수' 화면을 열었다면 클릭 안내는 건너뜀
        if (pcBoard != null && !pcRequestTabOpened)
        {
            yield return Say(Boss, "'의뢰 접수'를 클릭하게.", true);
            CloseDialogue(); // 대화창이 PC 버튼 클릭을 가리지 않도록 숨김
            while (!pcRequestTabOpened) yield return null;
        }

        yield return Say(Boss, "이 창에서는 어떤 의뢰를 받을지 선택할 수 있네. 의뢰에 대한 자세한 정보도 함께 확인할 수 있지.");
        yield return Say(Boss, "자, 우선 의뢰를 접수해보게나.", true);
        CloseDialogue(); // 접수 버튼을 누를 수 있도록 안내 대사를 닫음

        // 접수 버튼은 안내가 끝난 뒤에만 보이고, 실제 접수 또는 이미 진행 중인 상태까지 기다림
        if (pcBoard != null)
        {
            pcBoard.SetAcceptAllowed(true);
            while (!pcQuestAccepted && !IsTutorialQuestActive()) yield return null;
        }

        if (pcBoard != null)
        {
            pcBoard.OnRequestTabOpened -= HandleRequestTabOpened;
            pcBoard.OnQuestAccepted -= HandleQuestAccepted;
            pcBoard.Close();
        }
        SubscribeQuestCompleted();

        yield return Say(Boss, "좋아. 이 물품은 그렇지 않은 것 같네만, 종종 특별한 주의사항이 있는 물품들이 있다네.");
        yield return Say(Boss, "그러니 반드시 물품 정보를 확인하고 그 주의점에 맞춰 배송 업무를 해주길 바라네.");
        yield return Say(Boss, "아, 깜빡했군. PC를 설치하면서 문도 함께 손을 좀 봤다네. 이제 옆의 기기를 조작하면 원하는 던전으로 바로 이동할 수 있을 걸세.");
        yield return Say(Boss, "이제 의뢰를 접수했으니, 배송하러 가보시게! 저 옆에 문이 있으니, 그쪽으로 가면 된다네.");
        CloseDialogue();
    }

    // 튜토리얼 의뢰를 접수한 뒤 포기(실패)됐다면 PC 의뢰 목록에 다시 올려서 재접수할 수 있게 함 (PCBoardUI가 사용)
    public QuestData TutorialQuestToRetry
    {
        get
        {
            var quests = QuestManager.Instance;
            if (completed || tutorialQuest == null || quests == null) return null;
            if (phase != Phase.AfterPC && phase != Phase.Dungeon) return null;
            if (quests.IsQuestActive(tutorialQuest) || quests.IsQuestCompleted(tutorialQuest)) return null;
            return tutorialQuest;
        }
    }

    bool IsTutorialQuestActive()
    {
        return QuestManager.Instance != null && QuestManager.Instance.IsQuestActive(tutorialQuest);
    }

    void HandleRequestTabOpened() { pcRequestTabOpened = true; }
    void HandleQuestAccepted(QuestData accepted) { pcQuestAccepted = true; }

    // 튜토리얼 퀘스트를 다 끝내면 사장 전화 장면을 띄우기 위해 완료 이벤트를 구독
    void SubscribeQuestCompleted()
    {
        if (subscribedQuest || QuestManager.Instance == null) return;
        subscribedQuest = true;
        QuestManager.Instance.OnQuestCompleted += OnQuestCompleted;
    }

    // ---------- 문 (던전 선택) ----------

    // DungeonDoorTrigger에서 호출. 문을 눌렀을 때 던전 선택창을 띄우고 true를 돌려줌
    // (튜토리얼 중에는 의뢰 접수 후에만 열리고, 그 뒤로는 언제든 열림)
    public bool HandleDoorInteract(string sceneName)
    {
        if (townActive && phase != Phase.AfterPC)
        {
            ShowToast("먼저 PC에서 의뢰를 접수해야 합니다.");
            return true;
        }
        if (!doorBusy) StartCoroutine(RunDoor(sceneName));
        return true;
    }

    IEnumerator RunDoor(string sceneName)
    {
        doorBusy = true;
        bool inTutorial = townActive; // 튜토리얼 중이면 사장 대사와 안내를 곁들임
        HideKeyGuide();
        HoldPause();
        bool proceed = false;
        yield return SaveFlowCoordinator.ConfirmDungeonEntry(result => proceed = result);
        if (!proceed)
        {
            ReleasePause();
            doorBusy = false;
            if (inTutorial)
                ShowKeyGuide("", new[] { new KeyRow(new[] { "F" }, "문 앞에서 F키를 눌러 던전을 선택할 수 있습니다.") }, false);
            yield break;
        }

        if (inTutorial && !doorIntroShown)
        {
            doorIntroShown = true;
            // After Save/No, open dungeon selection immediately without another dialog click.
            ShowToast("원하는 던전을 선택하고 입장 버튼을 누르세요.");
        }

        SelectJungle(false);
        dungeonResult = 0;
        SetActive(dungeonPanel, true);
        HoldPause();
        int openedAt = Time.frameCount;
        while (dungeonResult == 0)
        {
            yield return null;
            var kb = Keyboard.current;
            if (Time.frameCount != openedAt && kb != null && kb.escapeKey.wasPressedThisFrame) dungeonResult = 2;
        }
        SetActive(dungeonPanel, false);

        if (dungeonResult == 2)
        {
            // Esc로 닫을 때 같은 프레임에 일시정지 창이 같이 뜨지 않게 한 프레임 뒤에 정지를 풂
            yield return null;
            ReleasePause();
            doorBusy = false;
            if (inTutorial)
                ShowKeyGuide("", new[] { new KeyRow(new[] { "F" }, "문 앞에서 F키를 눌러 던전을 선택할 수 있습니다.") }, false);
            yield break;
        }

        if (inTutorial)
        {
            yield return Say(Boss, "그럼 다녀오시게나~");
            CloseDialogue();
        }
        ReleasePause();

        if (inTutorial)
        {
            townActive = false;
            phase = Phase.Dungeon; // 던전에 들어가면 조작 안내가 뜸
        }
        if (phase == Phase.Dungeon && QuestManager.Instance != null)
            QuestManager.Instance.SetFlag(DungeonEnteredFlag);

        doorBusy = false;
        SceneManager.LoadScene(sceneName);
    }

    void SelectJungle(bool on)
    {
        jungleSelected = on;
        if (dungeonJungleImage != null) dungeonJungleImage.color = on ? JungleSelectedColor : JungleIdleColor;
    }

    // ---------- 정글 던전 ----------

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (phase == Phase.Dungeon && scene.name == townSceneName)
        {
            player = FindTutorialPlayer();
            townActive = false;
            doorBusy = false;
            LockInput(false);
        }
        else if (phase == Phase.Dungeon && !dungeonGuideShown)
        {
            StartCoroutine(RunDungeonGuide(scene));
        }
    }

    IEnumerator RunDungeonGuide(Scene dungeonScene)
    {
        phase = Phase.Dungeon;
        yield return new WaitForSecondsRealtime(0.6f);
        if (SceneManager.GetActiveScene() != dungeonScene) yield break;
        dungeonGuideShown = true;

        ShowKeyGuide("조작 안내", new[]
        {
            new KeyRow(new[] { "J" }, "또는 마우스 좌클릭 : 공격"),
            new KeyRow(new[] { "Shift" }, "를 누른 채 이동 : 달리기"),
            new KeyRow(new[] { "2" }, "인벤토리"),
            new KeyRow(new[] { "Tab" }, "태블릿 메뉴"),
            new KeyRow(new[] { "Esc" }, "일시정지"),
        }, true);

        HoldPause();
        keyGuideConfirmed = false;
        while (!keyGuideConfirmed) yield return null;
        HideKeyGuide();
        ReleasePause();
    }

    void OnQuestCompleted(QuestData done)
    {
        if (done == tutorialQuest && !completed) StartCoroutine(RunCall());
    }

    IEnumerator RunCall()
    {
        // 납품 대사창 → 배송 완료 창이 모두 닫힐 때까지 기다림 (두 창 모두 GamePause를 씀)
        yield return null;
        yield return null;
        while (GamePause.IsPaused) yield return null;
        yield return new WaitForSecondsRealtime(0.3f);

        yield return Say(Me, "(사장에게 전화) 배송 완료했습니다.");
        yield return Say(Boss, "수고했네.");
        yield return Say(Boss, "아, 혹시 지금 바로 사무실로 와줄 수 있는가?");

        choiceResult = 0;
        SetActive(choicePanel, true);
        while (choiceResult == 0) yield return null;
        SetActive(choicePanel, false);

        completed = true;
        phase = Phase.Done;
        if (QuestManager.Instance != null) QuestManager.Instance.SetFlag(QuestManager.FlagTutorialDone); // 이후 메인 퀘스트 스토리가 시작될 수 있음

        if (choiceResult == 1)
        {
            yield return Say(Boss, "기다리고 있겠네!");
            CloseDialogue();
            DungeonReturnPortal.ReturnToOffice(townSceneName);
        }
        else
        {
            yield return Say(Boss, "알겠네…");
            yield return Say(Boss, "그래도 최대한 빨리 와주게나…");
            CloseDialogue();
        }
    }

    // ---------- 대사창 ----------

    IEnumerator Say(string speaker, string line, bool waitForAdvance = true)
    {
        if (dialoguePanel == null) yield break;

        DialogView.Display(dialoguePanel, speaker, line, speakerText, lineText);
        SetActive(nextHint, waitForAdvance);
        dialoguePanel.SetActive(true);
        HoldPause();

        advanceClicked = false;
        shownFrame = Time.frameCount;
        if (!waitForAdvance) yield break;

        while (true)
        {
            yield return null;
            // 이 줄을 띄운 프레임의 입력(앞 줄을 넘긴 F 등)은 무시
            if (Time.frameCount == shownFrame) continue;
            if (advanceClicked || AdvanceKeyPressed()) break;
        }
        advanceClicked = false;
    }

    static bool AdvanceKeyPressed()
    {
        if (SaveSlotWindow.BlocksGameplayInput) return false;
        var kb = Keyboard.current;
        return kb != null && (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame
            || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TEST_INFINITE_HP
    // 테스트용 (F7 창에서 호출): 진행 중인 튜토리얼을 끝난 상태로 만듦. 대사창·안내·입력 잠금을 모두 풀어 줌
    public void DebugSkipTutorial()
    {
        StopAllCoroutines();
        phase = Phase.Done;
        completed = true;
        townActive = false;
        doorBusy = false;
        // 시작 연출(사장 앞까지 자동으로 걷기) 도중에 건너뛰면 플레이어에 키 잠금과 자동 이동이 남아
        // 계속 왼쪽으로 걸어가므로, 튜토리얼이 잡아 둔 플레이어와 지금 유지되는 플레이어 모두 풀어 줌
        LockInput(false);
        foreach (var controller in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            controller.InputLocked = false;
            controller.ScriptedMove = 0f;
        }
        if (tutorialSlides != null && tutorialSlides.IsOpen) tutorialSlides.Close();
        CloseDialogue();
        HideKeyGuide();
        SetActive(choicePanel, false);
        ReleasePause();
        if (QuestManager.Instance != null) QuestManager.Instance.SetFlag(QuestManager.FlagTutorialDone);
    }
#endif

    void CloseDialogue()
    {
        SetActive(dialoguePanel, false);
        ReleasePause();
    }

    // ---------- 키 안내 ----------

    private struct KeyRow
    {
        public string[] keys;
        public string label;
        public KeyRow(string[] keys, string label) { this.keys = keys; this.label = label; }
    }

    void ShowKeyGuide(string title, KeyRow[] rows, bool withConfirm)
    {
        if (keyGuidePanel == null || keyGuideRows == null || keyGuideRowTemplate == null) return;

        for (int i = keyGuideRows.childCount - 1; i >= 0; i--)
        {
            var child = keyGuideRows.GetChild(i).gameObject;
            if (child != keyGuideRowTemplate) Destroy(child);
        }

        if (keyGuideTitle != null)
        {
            keyGuideTitle.text = title;
            keyGuideTitle.gameObject.SetActive(!string.IsNullOrEmpty(title));
        }

        GameObject rowSource = keyGuideRowPrefab != null ? keyGuideRowPrefab : keyGuideRowTemplate;
        GameObject keyCapSource = keyCapPrefab != null ? keyCapPrefab : keyCapTemplate;
        foreach (var r in rows)
        {
            var row = Instantiate(rowSource, keyGuideRows);
            row.SetActive(true);

            var keysParent = row.transform.Find("Keys");
            var label = row.transform.Find("Label");
            if (label != null) label.GetComponent<TMP_Text>().text = r.label;

            if (keysParent != null && keyCapSource != null)
            {
                foreach (var k in r.keys)
                {
                    var cap = Instantiate(keyCapSource, keysParent);
                    cap.SetActive(true);
                    var capLabel = cap.transform.Find("Label");
                    if (capLabel != null) capLabel.GetComponent<TMP_Text>().text = k;
                    // 글자 수가 긴 키(Esc, Tab)는 키캡을 더 넓게
                    var le = cap.GetComponent<LayoutElement>();
                    if (le != null && k.Length > 1) le.preferredWidth = 40f + 22f * k.Length;
                }
            }
        }

        SetActive(keyGuideConfirmButton != null ? keyGuideConfirmButton.gameObject : null, withConfirm);
        keyGuidePanel.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(keyGuideRows);
    }

    void HideKeyGuide()
    {
        SetActive(keyGuidePanel, false);
    }

    // ---------- 토스트 ----------

    void ShowToast(string message, float seconds = 2.5f)
    {
        if (toastPanel == null) return;
        if (toastText != null) toastText.text = message;
        toastPanel.SetActive(true);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(HideToastAfter(seconds));
    }

    IEnumerator HideToastAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        toastRoutine = null;
        SetActive(toastPanel, false);
    }

    // ---------- 공통 ----------

    void LockInput(bool on)
    {
        scriptedLock = on;
        if (player == null) return;
        player.InputLocked = on;
        player.ScriptedMove = 0f;
    }

    void HoldPause()
    {
        if (holdingPause) return;
        holdingPause = true;
        GamePause.Push();
    }

    void ReleasePause()
    {
        if (!holdingPause) return;
        holdingPause = false;
        GamePause.Pop();
    }
}
