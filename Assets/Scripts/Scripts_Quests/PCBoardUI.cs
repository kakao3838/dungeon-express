using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 사무실 PC 화면입니다. 홈 화면에서 '의뢰 접수 / 장비 강화 / 가방 강화'를 고르고,
// 의뢰 접수에서는 접수 가능한 퀘스트 목록과 상세 정보를 보고 접수합니다.
// 장비/가방 강화는 메인 퀘스트 2를 끝낼 때까지 잠겨 있습니다.
// 장비 강화는 마법 부여 화면(ScrollEnchantUI)만 있고, 가방 강화는 아직 '준비 중' 화면만 보여줍니다.
// 열려 있는 동안에는 게임 시간이 멈추고 플레이어 조작이 막힙니다 (GamePause).
public class PCBoardUI : MonoBehaviour
{
    [Header("연결 - 전체")]
    public GameObject panel;
    public Button closeButton;
    public TMP_Text hintText; // 잠긴 기능을 눌렀을 때 안내

    [Header("연결 - 홈 화면 (아이콘 3개)")]
    public GameObject homeView;
    public Button requestIconButton;
    public Button equipIconButton;
    public Button bagIconButton;
    public GameObject equipLockMark;
    public GameObject bagLockMark;

    [Header("잠금이 풀렸을 때의 그림 (프리팹에는 잠긴 흑백 그림이 들어 있음)")]
    public Sprite unlockedFrameSprite;
    public Sprite equipUnlockedIcon;
    public Sprite bagUnlockedIcon;
    private readonly Image[] tabIcons = new Image[3];
    private readonly Sprite[] lockedFrames = new Sprite[3];
    private readonly Sprite[] lockedIcons = new Sprite[3];

    [Header("연결 - 탭 화면")]
    public GameObject tabView;
    public Button requestTabButton;
    public Button equipTabButton;
    public Button bagTabButton;
    public Image[] tabHighlights; // 순서: 의뢰 접수, 장비 강화, 가방 강화
    public GameObject requestContent;
    public GameObject equipContent;
    public GameObject bagContent;
    public TMP_Text equipContentText;
    public TMP_Text bagContentText;

    [Header("연결 - 의뢰 목록 / 상세")]
    public RectTransform listParent;
    public Button rowTemplate;     // 자식: Label. 꺼둔 견본
    public GameObject emptyText;
    public GameObject detailRoot;
    public TMP_Text detailNameText;
    public TMP_Text detailCategoryText;
    private readonly TMP_Text[] infoRowLabels = new TMP_Text[4];
    private readonly TMP_Text[] infoRowValues = new TMP_Text[4];
    private static readonly string[] InfoRowLabels = { "의뢰인", "의뢰 물품", "의뢰 장소", "의뢰 보수" };
    private static readonly string[][] InfoRowAliases =
    {
        new[] { "ClientRow", "Client", "RequesterRow", "Requester" },
        new[] { "ItemRow", "ItemsRow", "Item", "Items" },
        new[] { "LocationRow", "PlaceRow", "Location", "Place" },
        new[] { "RewardRow", "PayRow", "Reward", "Pay" }
    };
    public TMP_Text detailBodyText;
    public Button acceptButton;
    public TMP_Text acceptHintText; // 접수할 수 없을 때 이유를 보여줌

    private static readonly Color RowIdle = new Color(0.88f, 0.88f, 0.88f);
    private static readonly Color RowSelected = new Color(0.98f, 0.8f, 0.8f);
    private static readonly Color TabSelected = new Color(0.82f, 0.82f, 0.82f);
    private static readonly Color TabIdle = new Color(0.93f, 0.93f, 0.93f);

    private readonly List<Button> rows = new List<Button>();
    private readonly List<QuestData> rowQuests = new List<QuestData>();
    private List<QuestData> offered;
    private QuestData selected;
    private bool allowClose = true;
    private bool allowAccept = true;
    private bool holdingPause;
    private int openedFrame = -1;
    private int currentTab = -1;

    // PCBoardCanvas redesign frames. These are resolved by hierarchy so the prefab can
    // keep its redesigned visuals while reusing the existing quest/inventory UI logic.
    private bool useRedesignFrames;
    private GameObject redesignHomeFrame;
    private GameObject redesignRequestFrame;
    private GameObject redesignEquipFrame;
    private GameObject redesignBagFrame;
    private Image redesignHomeBackground;
    private bool hasBagScreen;     // 가방 강화 화면(BagUpgradeUI)이 만들어져 있는지
    private bool hasEnchantScreen; // 장비 강화 화면(ScrollEnchantUI)이 만들어져 있는지
    private Transform redesignTabRoot;
    private Transform redesignCloseRoot;

    public bool IsOpen => panel != null && panel.activeSelf;

    // 의뢰 접수 화면(탭)이 열렸을 때 / 퀘스트를 접수했을 때 / PC를 닫았을 때
    public event Action OnRequestTabOpened;
    public event Action<QuestData> OnQuestAccepted;
    public event Action OnClosed;

    void Awake()
    {
        BindRedesignFrames();

        if (panel != null) panel.SetActive(false);
        if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);

        if (requestIconButton != null) requestIconButton.onClick.AddListener(() => ShowTab(0));
        if (equipIconButton != null) equipIconButton.onClick.AddListener(() => ShowTab(1));
        if (bagIconButton != null) bagIconButton.onClick.AddListener(() => ShowTab(2));
        if (requestTabButton != null) requestTabButton.onClick.AddListener(() => ShowTab(0));
        if (equipTabButton != null) equipTabButton.onClick.AddListener(() => ShowTab(1));
        if (bagTabButton != null) bagTabButton.onClick.AddListener(() => ShowTab(2));
        if (acceptButton != null) acceptButton.onClick.AddListener(AcceptSelected);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    void BindRedesignFrames()
    {
        Transform panelRoot = panel != null ? panel.transform : transform.Find("Panel");
        if (panelRoot == null) return;

        Transform legacyHomeView = panelRoot.Find("Monitor/Screen/HomeView");
        if (legacyHomeView != null)
        {
            legacyHomeView.gameObject.SetActive(false);
            if (homeView == legacyHomeView.gameObject) homeView = null;
        }
        Transform legacyTabView = panelRoot.Find("Monitor/Screen/TabView");
        if (legacyTabView != null) legacyTabView.gameObject.SetActive(false);

        Transform homeFrame = panelRoot.Find("MonitorFrameHome");
        Transform requestFrame = panelRoot.Find("MonitorFrameRequest");
        Transform equipFrame = panelRoot.Find("MonitorFrameEquip");
        Transform bagFrame = panelRoot.Find("MonitorFrameBag");
        Transform homeCopy = homeFrame != null ? homeFrame.Find("HomeView_Copy") : null;
        Transform requestCopy = FindFrameContent(requestFrame, "RequestContent_Copy", "RequestContent");
        Transform equipCopy = FindFrameContent(equipFrame, "EquipContent_Copy", "EquipContent");
        Transform bagCopy = FindFrameContent(bagFrame, "BagContent_Copy", "BagContent");

        // The home menu may be missing in an older scene instance; the content frames
        // are enough to activate the redesigned tab flow.
        if (homeFrame == null || requestFrame == null || equipFrame == null || bagFrame == null ||
            requestCopy == null || equipCopy == null || bagCopy == null)
            return;

        useRedesignFrames = true;
        redesignHomeFrame = homeFrame.gameObject;
        redesignRequestFrame = requestFrame.gameObject;
        redesignEquipFrame = equipFrame.gameObject;
        redesignBagFrame = bagFrame.gameObject;
        hasBagScreen = bagFrame.GetComponent<BagUpgradeUI>() != null;
        hasEnchantScreen = equipFrame.GetComponent<ScrollEnchantUI>() != null;
        redesignHomeBackground = homeFrame.Find("Img") != null
            ? homeFrame.Find("Img").GetComponent<Image>()
            : null;

        if (homeCopy != null)
        {
            homeView = homeCopy.gameObject;
            requestIconButton = FindButton(homeCopy, "Icon1");
            equipIconButton = FindButton(homeCopy, "Icon2");
            bagIconButton = FindButton(homeCopy, "Icon3");
            equipLockMark = FindChild(homeCopy, "Icon2/LockMark")?.gameObject;
            bagLockMark = FindChild(homeCopy, "Icon3/LockMark")?.gameObject;
            hintText = FindText(homeCopy, "Hint");
        }

        Transform tabRoot = homeFrame.Find("Tab");
        if (tabRoot != null)
        {
            // Keep the shared tab strip above whichever page is selected. The page
            // frames are siblings of Home, so a tab left inside Home would be drawn
            // underneath a selected page when that page is brought to the front.
            tabRoot.SetParent(panelRoot, true);
            redesignTabRoot = tabRoot;
            requestTabButton = FindButton(tabRoot, "Request");
            equipTabButton = FindButton(tabRoot, "Equip");
            bagTabButton = FindButton(tabRoot, "Bag");
            tabHighlights = new[]
            {
                FindImage(tabRoot, "Request"),
                FindImage(tabRoot, "Equip"),
                FindImage(tabRoot, "Bag")
            };
            for (int i = 1; i < tabHighlights.Length; i++)
            {
                if (tabHighlights[i] == null) continue;
                Transform icon = tabHighlights[i].transform.Find("Image");
                tabIcons[i] = icon != null ? icon.GetComponent<Image>() : null;
                lockedFrames[i] = tabHighlights[i].sprite;
                if (tabIcons[i] != null) lockedIcons[i] = tabIcons[i].sprite;
            }
        }

        requestContent = requestCopy.gameObject;
        listParent = FindChild(requestCopy, "List") as RectTransform;
        rowTemplate = FindButton(requestCopy, "List/RowTemplate");
        emptyText = FindChild(requestCopy, "EmptyText")?.gameObject;
        detailRoot = FindChild(requestCopy, "DetailBox")?.gameObject;
        detailNameText = FindText(requestCopy, "DetailBox/DetailName");
        detailCategoryText = FindText(requestCopy, "DetailBox/DetailCategory");
        detailBodyText = FindText(requestCopy, "DetailBox/DetailBody");
        BindInfoRows(requestCopy);
        acceptButton = FindButton(requestCopy, "DetailBox/AcceptButton");
        acceptHintText = FindText(requestCopy, "DetailBox/AcceptHint");

        equipContent = equipCopy.gameObject;
        equipContentText = equipCopy.GetComponentInChildren<TMP_Text>(true);
        bagContent = bagCopy.gameObject;
        bagContentText = bagCopy.GetComponentInChildren<TMP_Text>(true);

        Transform close = panelRoot.Find("CloseBtn");
        if (close != null)
        {
            redesignCloseRoot = close;
            closeButton = close.GetComponent<Button>();
        }

        // Keep the home art behind pages, with shared navigation and close controls on top.
        if (homeCopy != null) homeCopy.SetSiblingIndex(Mathf.Min(1, homeFrame.childCount - 1));
        homeFrame.transform.SetAsLastSibling();
        if (redesignTabRoot != null) redesignTabRoot.SetAsLastSibling();
        if (redesignCloseRoot != null) redesignCloseRoot.SetAsLastSibling();
    }

    static Transform FindChild(Transform root, string path)
    {
        if (root == null) return null;
        Transform direct = root.Find(path);
        if (direct != null) return direct;

        // Copied layouts sometimes add an intermediate container; fall back to a name search.
        string leafName = path.Substring(path.LastIndexOf('/') + 1);
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == leafName) return child;
        return null;
    }

    static Button FindButton(Transform root, string path)
    {
        Transform child = FindChild(root, path);
        return child != null ? child.GetComponent<Button>() : null;
    }

    static Image FindImage(Transform root, string path)
    {
        Transform child = FindChild(root, path);
        return child != null ? child.GetComponent<Image>() : null;
    }

    static TMP_Text FindText(Transform root, string path)
    {
        Transform child = FindChild(root, path);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    static TMP_Text FindExactText(Transform root, string path)
    {
        Transform child = root != null ? root.Find(path) : null;
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    static Transform FindFrameContent(Transform frame, string copiedName, string originalName)
    {
        if (frame == null) return null;
        return frame.Find(copiedName) ?? frame.Find(originalName);
    }

    void BindInfoRows(Transform requestRoot)
    {
        Transform rowsRoot = FindChild(requestRoot, "DetailBox/InfoRows");
        if (rowsRoot == null) return;

        for (int i = 0; i < infoRowLabels.Length; i++)
        {
            Transform row = null;
            foreach (string alias in InfoRowAliases[i])
            {
                row = rowsRoot.Find(alias);
                if (row != null) break;
            }
            if (row == null && rowsRoot.childCount > i) row = rowsRoot.GetChild(i);
            if (row == null) continue;

            TMP_Text[] texts = row.GetComponentsInChildren<TMP_Text>(true);
            foreach (TMP_Text text in texts)
            {
                string objectName = text.gameObject.name.ToLowerInvariant();
                if (objectName.Contains("label") || objectName.Contains("key"))
                    infoRowLabels[i] = text;
                else if (objectName.Contains("value") || objectName.Contains("text") || objectName.Contains("content"))
                    infoRowValues[i] = text;
            }

            if (texts.Length >= 2)
            {
                if (infoRowLabels[i] == null) infoRowLabels[i] = texts[0];
                if (infoRowValues[i] == null) infoRowValues[i] = texts[1] != infoRowLabels[i] ? texts[1] : null;
            }
            else if (texts.Length == 1 && infoRowLabels[i] == null && infoRowValues[i] == null)
            {
                string objectName = texts[0].gameObject.name.ToLowerInvariant();
                if (objectName.Contains("label") || objectName.Contains("key")) infoRowLabels[i] = texts[0];
                else infoRowValues[i] = texts[0];
            }
        }
    }

    void Update()
    {
        if (SaveSlotWindow.BlocksGameplayInput) return;
        // 열린 뒤 Esc로 닫기 (열린 그 프레임의 입력은 무시)
        if (!IsOpen || !allowClose || Time.frameCount == openedFrame) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
    }

    void OnDestroy()
    {
        ReleasePause(); // 열린 채로 씬이 바뀌어도 시간이 멈춰 있지 않게
    }

    // offeredQuests가 null이면 QuestCatalog의 PC 퀘스트 목록을 보여줌 (튜토리얼은 튜토리얼 퀘스트 하나만 넘김)
    // allowCloseBoard가 false면 닫기 버튼과 Esc로 닫을 수 없음 (튜토리얼 중)
    // allowAcceptQuest가 false면 접수 버튼을 쓸 수 없음 (스토리에서 NPC가 대신 접수해 줄 때)
    public void Open(IList<QuestData> offeredQuests = null, bool allowCloseBoard = true, bool allowAcceptQuest = true)
    {
        if (panel == null) return;
        allowAccept = allowAcceptQuest;

        if (offeredQuests != null) offered = new List<QuestData>(offeredQuests);
        else
        {
            var catalog = QuestCatalog.Load();
            offered = catalog != null ? new List<QuestData>(catalog.pcQuests) : new List<QuestData>();

            // 튜토리얼 의뢰를 포기(실패)했으면 맨 위에 다시 올림
            var retry = TutorialManager.Instance != null ? TutorialManager.Instance.TutorialQuestToRetry : null;
            if (retry != null && !offered.Contains(retry)) offered.Insert(0, retry);
        }

        allowClose = allowCloseBoard;
        if (closeButton != null) closeButton.gameObject.SetActive(allowClose);

        panel.SetActive(true);
        openedFrame = Time.frameCount;
        selected = null;
        currentTab = -1;
        SetHint("");
        ShowHome();
        HoldPause();
    }

    // 열려 있는 동안 접수 버튼을 쓸 수 있게 하거나 숨김 (튜토리얼/스토리에서 안내가 끝난 뒤에 열어 줄 때)
    public void SetAcceptAllowed(bool allowed)
    {
        allowAccept = allowed;
        if (IsOpen) ShowDetail(selected);
    }

    // 열린 PC 화면에서 장비 강화 탭으로 바로 이동 (F7 테스트 창에서 사용)
    public void ShowEquipTab()
    {
        if (IsOpen) ShowTab(1);
    }

    public void ShowBagTab()
    {
        if (IsOpen) ShowTab(2);
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.SetActive(false);
        ReleasePause();
        OnClosed?.Invoke();
    }

    // ---------- 홈 / 탭 ----------

    void ShowHome()
    {
        if (useRedesignFrames)
        {
            redesignHomeFrame.SetActive(true);
            if (redesignHomeBackground != null) redesignHomeBackground.enabled = true;
            redesignRequestFrame.SetActive(false);
            redesignEquipFrame.SetActive(false);
            redesignBagFrame.SetActive(false);
            if (homeView != null) homeView.SetActive(true);
            if (tabView != null) tabView.SetActive(false);
            if (redesignTabRoot != null) redesignTabRoot.gameObject.SetActive(true);
            redesignHomeFrame.transform.SetAsLastSibling();
            if (redesignTabRoot != null) redesignTabRoot.SetAsLastSibling();
            if (redesignCloseRoot != null) redesignCloseRoot.SetAsLastSibling();
            RefreshLocks();
            return;
        }

        if (homeView != null) homeView.SetActive(true);
        if (tabView != null) tabView.SetActive(false);
        RefreshLocks();
    }


    bool IsTabLocked(int tab)
    {
        var manager = QuestManager.Instance;
        if (tab == 1) return manager == null || !manager.HasFlag(QuestManager.FlagEquipmentUpgrade);
        if (tab == 2) return manager == null || !manager.HasFlag(QuestManager.FlagBagUpgrade);
        return false;
    }

    void RefreshLocks()
    {
        if (equipLockMark != null) equipLockMark.SetActive(IsTabLocked(1));
        if (bagLockMark != null) bagLockMark.SetActive(IsTabLocked(2));
        RefreshTabLockLabels();
    }

    private static readonly Color TabLocked = new Color(0.66f, 0.66f, 0.66f);

    // 잠긴 탭은 흑백, 풀린 탭은 컬러 그림으로 보여줌
    void RefreshTabLockLabels()
    {
        if (tabHighlights == null) return;
        for (int i = 1; i < tabHighlights.Length; i++)
        {
            Image tabImage = tabHighlights[i];
            if (tabImage == null) continue;

            bool locked = IsTabLocked(i);
            if (locked) tabImage.color = TabLocked;
            else if (tabImage.color == TabLocked) tabImage.color = Color.white;

            SetSprite(tabImage, locked ? lockedFrames[i] : unlockedFrameSprite);
            SetSprite(tabIcons[i], locked ? lockedIcons[i] : i == 1 ? equipUnlockedIcon : bagUnlockedIcon);
        }
    }

    static void SetSprite(Image image, Sprite sprite)
    {
        if (image != null && sprite != null) image.sprite = sprite;
    }

    void ShowTab(int tab)
    {
        if (IsTabLocked(tab))
        {
            SetHint("메인 퀘스트 '사라진 기술자'를 완료하면 이용할 수 있습니다.");
            return;
        }
        SetHint("");

        if (useRedesignFrames)
        {
            redesignHomeFrame.SetActive(true);
            if (redesignHomeBackground != null) redesignHomeBackground.enabled = false;
            if (homeView != null) homeView.SetActive(false);
            if (tabView != null) tabView.SetActive(false);
            if (redesignTabRoot != null) redesignTabRoot.gameObject.SetActive(false);
            redesignRequestFrame.SetActive(tab == 0);
            redesignEquipFrame.SetActive(tab == 1);
            redesignBagFrame.SetActive(tab == 2);
            GameObject selectedFrame = tab == 0 ? redesignRequestFrame
                : tab == 1 ? redesignEquipFrame : redesignBagFrame;
            selectedFrame.transform.SetAsLastSibling();
            if (redesignTabRoot != null) redesignTabRoot.SetAsLastSibling();
            if (redesignCloseRoot != null) redesignCloseRoot.SetAsLastSibling();
        }
        else
        {
            if (homeView != null) homeView.SetActive(false);
            if (tabView != null) tabView.SetActive(true);
        }

        bool changed = currentTab != tab;
        currentTab = tab;

        if (requestContent != null) requestContent.SetActive(tab == 0);
        if (equipContent != null) equipContent.SetActive(tab == 1);
        if (bagContent != null) bagContent.SetActive(tab == 2);
        if (equipContentText != null) equipContentText.text = hasEnchantScreen ? "" : "장비 강화는 준비 중입니다.";
        if (bagContentText != null) bagContentText.text = hasBagScreen ? "" : "가방 강화는 준비 중입니다.";

        if (tabHighlights != null)
        {
            for (int i = 0; i < tabHighlights.Length; i++)
            {
                if (tabHighlights[i] != null) tabHighlights[i].color = useRedesignFrames ? Color.white : i == tab ? TabSelected : TabIdle; // 새 화면은 탭이 홈에만 보여서 원본 색 그대로 둠
            }
        }
        RefreshLocks();

        if (tab == 0)
        {
            RefreshList();
            if (changed) OnRequestTabOpened?.Invoke();
        }
    }

    void SetHint(string message)
    {
        if (hintText == null) return;
        hintText.text = message;
        hintText.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    // ---------- 의뢰 목록 / 상세 ----------

    void RefreshList()
    {
        foreach (var row in rows) if (row != null) Destroy(row.gameObject);
        rows.Clear();
        rowQuests.Clear();

        var manager = QuestManager.Instance;
        foreach (var quest in offered)
        {
            if (quest == null) continue;
            // 이미 진행 중이거나 완료한 퀘스트는 목록에서 뺌
            if (manager != null && (manager.IsQuestActive(quest) || manager.IsQuestCompleted(quest))) continue;

            var row = Instantiate(rowTemplate, listParent);
            row.gameObject.SetActive(true);
            TMP_Text label = FindExactText(row.transform, "Name") ?? FindExactText(row.transform, "Label");
            if (label != null) label.text = quest.questName;
            TMP_Text categoryLabel = FindExactText(row.transform, "CategoryBadge/CategoryText");
            if (categoryLabel != null && categoryLabel != label)
                categoryLabel.text = GetListCategoryLabel(quest.category);

            QuestData captured = quest; // 반복문 변수 캡처 문제 방지
            row.onClick.AddListener(() => Select(captured));
            rows.Add(row);
            rowQuests.Add(quest);
        }

        if (emptyText != null) emptyText.SetActive(rows.Count == 0);

        if (selected != null && !rowQuests.Contains(selected)) selected = null;
        if (selected == null && rowQuests.Count > 0) selected = rowQuests[0];
        ShowDetail(selected);
    }

    void Select(QuestData quest)
    {
        selected = quest;
        ShowDetail(quest);
    }

    void ShowDetail(QuestData quest)
    {
        if (detailRoot != null) detailRoot.SetActive(quest != null);

        for (int i = 0; i < rows.Count; i++)
        {
            bool isSelected = rowQuests[i] == quest;
            Transform selectedFrame = rows[i].transform.Find("SelectedFrame");
            if (selectedFrame != null)
            {
                selectedFrame.gameObject.SetActive(isSelected);
            }
            else
            {
                var img = rows[i].GetComponent<Image>();
                if (img != null) img.color = isSelected ? RowSelected : RowIdle;
            }
        }
        if (quest == null) return;

        // 의뢰는 여러 개 동시에 받을 수 있음. 다만 받을 때 물품이 가방에 바로 들어오는 의뢰는
        // 가방 빈칸이 모자라면 접수할 수 없음 (꽉 찬 채로 받으면 물품 없이 의뢰만 시작되던 문제)
        int needed = SlotsNeeded(quest);
        int free = FreeSlots();
        bool blocked = needed > free;
        if (acceptButton != null)
        {
            acceptButton.gameObject.SetActive(allowAccept); // 스토리에서 NPC가 대신 접수할 때는 접수 버튼을 숨김
            acceptButton.interactable = !blocked;
        }
        if (acceptHintText != null)
        {
            string reason = allowAccept && blocked
                ? "가방 공간이 부족합니다.\n(" + (needed - free) + "칸 더 필요)" : "";
            acceptHintText.text = reason;
            acceptHintText.gameObject.SetActive(reason.Length > 0);
        }

        if (detailNameText != null) detailNameText.text = quest.questName;
        if (detailCategoryText != null) detailCategoryText.text = GetCategoryLabel(quest.category);

        string[] infoValues =
        {
            string.IsNullOrEmpty(quest.client) ? "-" : quest.client,
            FormatItems(quest),
            string.IsNullOrEmpty(quest.targetLocation) ? "-" : quest.targetLocation,
            quest.reward.ToString("N0") + " 골드"
        };
        bool hasSeparateInfoRows = true;
        for (int i = 0; i < infoRowValues.Length; i++)
        {
            if (infoRowValues[i] == null)
            {
                hasSeparateInfoRows = false;
                break;
            }
        }

        if (hasSeparateInfoRows)
        {
            for (int i = 0; i < infoRowValues.Length; i++)
            {
                if (infoRowLabels[i] != null) infoRowLabels[i].text = InfoRowLabels[i];
                infoRowValues[i].text = infoValues[i];
            }
            if (detailBodyText != null) detailBodyText.text = WithTraits(quest.description, quest);
        }
        else if (detailBodyText != null)
        {
            var sb = new StringBuilder();
            sb.Append("의뢰인  ").Append(infoValues[0]);
            sb.Append("\n의뢰 물품  ").Append(infoValues[1]);
            sb.Append("\n의뢰 장소  ").Append(infoValues[2]);
            sb.Append("\n의뢰 보수  ").Append(infoValues[3]);
            sb.Append("\n\n").Append(WithTraits(quest.description, quest));
            detailBodyText.text = sb.ToString();
        }
    }

    static string GetListCategoryLabel(QuestCategory category)
    {
        switch (category)
        {
            case QuestCategory.Main: return "메인";
            case QuestCategory.Side: return "서브";
            case QuestCategory.Regular: return "일반";
            default: return "일반";
        }
    }

    static string GetCategoryLabel(QuestCategory category)
    {
        switch (category)
        {
            case QuestCategory.Main: return "메인 퀘스트";
            case QuestCategory.Side: return "서브 퀘스트";
            case QuestCategory.Regular: return "일반 퀘스트";
            default: return "퀘스트";
        }
    }

    static string FormatItems(QuestData quest)
    {
        if (quest.requiredItems == null || quest.requiredItems.Count == 0) return "-";

        var sb = new StringBuilder();
        foreach (var req in quest.requiredItems)
        {
            if (req.item == null) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(req.item.itemName);
            if (req.quantity > 1) sb.Append(" x").Append(req.quantity);
            string trait = ItemData.GetTraitLabel(req.item.itemType);
            if (req.item.itemType != ItemType.Normal && !string.IsNullOrEmpty(trait)) sb.Append(" (").Append(trait).Append(')');
        }
        return sb.Length > 0 ? sb.ToString() : "-";
    }

    // 의뢰 설명 아래에 "물품 특성" 설명을 붙임 (일반 물품만 있으면 그대로)
    static string WithTraits(string description, QuestData quest)
    {
        string traits = FormatTraitDescriptions(quest);
        return traits.Length == 0 ? description : description + "\n<size=82%>" + traits + "</size>";
    }

    // 의뢰 물품 특성을 한 줄씩 풀어서 보여줌 ("충격 주의: 낙하 및 강한 충격 시 품질 저하"). 일반 물품은 설명 없음
    static string FormatTraitDescriptions(QuestData quest)
    {
        if (quest.requiredItems == null) return "";

        var shown = new HashSet<ItemType>();
        var sb = new StringBuilder();
        foreach (var req in quest.requiredItems)
        {
            if (req.item == null || req.item.itemType == ItemType.Normal || !shown.Add(req.item.itemType)) continue;
            string description = ItemData.GetTraitDescription(req.item.itemType);
            if (string.IsNullOrEmpty(description)) continue;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(ItemData.GetTraitLabel(req.item.itemType)).Append(": ").Append(description);
        }
        return sb.ToString();
    }

    // 접수할 때 가방에 넣어 주는 물품 개수 (넣어 주지 않는 의뢰는 0)
    static int SlotsNeeded(QuestData quest)
    {
        if (quest == null || !quest.giveItemsOnStart || quest.requiredItems == null) return 0;
        int count = 0;
        foreach (var req in quest.requiredItems)
            if (req.item != null) count += Mathf.Max(0, req.quantity);
        return count;
    }

    static int FreeSlots()
    {
        var inventory = FindFirstObjectByType<Inventory>();
        return inventory != null ? Mathf.Max(0, inventory.maxSlots - inventory.Items.Count) : int.MaxValue;
    }

    void AcceptSelected()
    {
        if (selected == null || QuestManager.Instance == null || !allowAccept) return;
        if (SlotsNeeded(selected) > FreeSlots()) return; // 가방 공간 부족

        var inventory = FindFirstObjectByType<Inventory>();
        QuestData accepted = selected;
        if (!QuestManager.Instance.StartQuest(accepted, inventory)) return;

        selected = null;
        RefreshList();
        OnQuestAccepted?.Invoke(accepted);
    }

    // ---------- 일시정지 ----------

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
