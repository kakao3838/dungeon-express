using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem; // [취소] Esc로 팝업 닫기
using UnityEngine.UI;

// 태블릿 메뉴 '의뢰' 탭. QuestManager의 진행 중 / 완료 퀘스트를 QuestData 그대로 보여줍니다.
public class QuestPanelController : MonoBehaviour
{
    private enum QuestTab { Main, Regular, Completed }

    [Header("목록")]
    public Transform listParent;
    public QuestEntryUI entryPrefab;
    public GameObject emptyListText;

    [Header("탭 (0: 메인, 1: 일반, 2: 완료)")]
    public GameObject[] tabUnderlines;

    [Header("상세 정보")]
    public GameObject detailRoot;
    public TMP_Text categoryLabel;
    public TMP_Text nameText;
    public TMP_Text clientText;
    public TMP_Text itemsText;
    public TMP_Text locationText;
    public TMP_Text rewardText;
    public TMP_Text descriptionText;
    public TMP_Text objectivesText;
    public TMP_Text pinButtonLabel;

    [Header("의뢰 취소")] // [취소]
    public GameObject cancelButton;  // 상세 화면의 [의뢰 취소] 버튼
    public GameObject confirmPopup;  // "정말 취소할까요?" 팝업
    public TMP_Text confirmText;     // 팝업 안의 안내 문구

    private readonly List<QuestEntryUI> entries = new List<QuestEntryUI>();
    private QuestTab currentTab = QuestTab.Main;
    private QuestData selectedQuest;

    void Awake()
    {
        // The prefab placeholder starts disabled so it cannot flash before the
        // first quest list has been collected.
        if (emptyListText != null) emptyListText.SetActive(false);
    }

    public static string GetCategoryName(QuestCategory category)
    {
        switch (category)
        {
            case QuestCategory.Main: return "메인";
            case QuestCategory.Side: return "서브";
            default: return "일반";
        }
    }

    void OnEnable()
    {
        if (pinButtonLabel == null)
        {
            Transform pinLabel = transform.Find("PinBtn/Text (TMP)");
            if (pinLabel != null) pinButtonLabel = pinLabel.GetComponent<TMP_Text>();
        }
        // 열 때마다 진행 중인 퀘스트가 있는 탭으로 이동 (없으면 메인)
        // 진행 중인 메인 퀘스트가 없고 일반 퀘스트만 있으면 일반 탭으로 시작
        var manager = QuestManager.Instance;
        bool hasMain = false, hasRegular = false;
        if (manager != null)
        {
            foreach (var q in manager.activeQuests)
            {
                if (q.category == QuestCategory.Main) hasMain = true;
                else hasRegular = true;
            }
        }
        currentTab = !hasMain && hasRegular ? QuestTab.Regular : QuestTab.Main;
        selectedQuest = null;
        CloseConfirm(); // [취소] 탭을 다시 열 때 팝업이 남아 있지 않게
        if (cancelButton != null) cancelButton.SetActive(false);
        Refresh();
    }

    // [취소] 팝업이 열려 있을 때 Esc는 태블릿을 닫지 않고 팝업만 닫음
    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && confirmPopup != null && confirmPopup.activeSelf
            && keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseConfirm();
            MenuManager.EscapeConsumed = true;
        }
    }

    public void SelectTab(int tab)
    {
        currentTab = (QuestTab)tab;
        selectedQuest = null;
        Refresh();
    }

    List<QuestData> CollectQuests()
    {
        var result = new List<QuestData>();
        var manager = QuestManager.Instance;
        if (manager == null) return result;

        if (currentTab == QuestTab.Completed)
        {
            result.AddRange(manager.CompletedQuests);
            return result;
        }

        foreach (var quest in manager.activeQuests)
        {
            bool isMain = quest.category == QuestCategory.Main;
            if ((currentTab == QuestTab.Main) == isMain) result.Add(quest);
        }
        result = result.OrderByDescending(manager.IsQuestPinned).ToList();
        return result;
    }

    void Refresh()
    {
        List<QuestData> quests = CollectQuests();

        if (selectedQuest == null || !quests.Contains(selectedQuest))
            selectedQuest = quests.Count > 0 ? quests[0] : null;

        while (entries.Count < quests.Count)
            entries.Add(Instantiate(entryPrefab, listParent));

        for (int i = 0; i < entries.Count; i++)
        {
            bool used = i < quests.Count;
            entries[i].gameObject.SetActive(used);
            if (!used) continue;

            entries[i].Setup(quests[i], this);
            entries[i].SetSelected(quests[i] == selectedQuest);
        }

        for (int i = 0; i < tabUnderlines.Length; i++)
            tabUnderlines[i].SetActive(i == (int)currentTab);

        if (emptyListText != null)
            emptyListText.SetActive(quests.Count == 0);
        ShowDetail(selectedQuest);
    }

    public void Select(QuestEntryUI entry)
    {
        selectedQuest = entry.Quest;
        foreach (var e in entries) e.SetSelected(e == entry);
        ShowDetail(selectedQuest);
    }

    public void OnClickPin()
    {
        var manager = QuestManager.Instance;
        if (manager == null || selectedQuest == null || currentTab == QuestTab.Completed) return;

        manager.ToggleQuestPin(selectedQuest);
        Refresh();
    }

    void ShowDetail(QuestData quest)
    {
        CloseConfirm(); // [취소] 다른 의뢰를 고르거나 탭을 바꾸면 팝업 닫기
        bool hasQuest = quest != null;
        detailRoot.SetActive(hasQuest);
        if (pinButtonLabel != null)
        {
            var manager = QuestManager.Instance;
            bool isPinned = hasQuest && currentTab != QuestTab.Completed &&
                manager != null && manager.IsQuestPinned(quest);
            pinButtonLabel.text = isPinned ? "고정 해제" : "상단 고정";
        }

        // These fields are siblings of QuestDetail in the prefab, so they must
        // be hidden explicitly when the selected tab has no quests.
        if (descriptionText != null)
        {
            descriptionText.gameObject.SetActive(hasQuest);
            if (!hasQuest) descriptionText.text = string.Empty;
        }
        if (objectivesText != null)
        {
            objectivesText.gameObject.SetActive(hasQuest);
            if (!hasQuest) objectivesText.text = string.Empty;
        }

        if (!hasQuest) return;

        categoryLabel.text = GetCategoryName(quest.category) + " 퀘스트";
        nameText.text = quest.questName;
        if (clientText != null)
            clientText.text = string.IsNullOrWhiteSpace(quest.client) ? "-" : quest.client.Trim();
        itemsText.text = FormatRequiredItems(quest);
        locationText.text = string.IsNullOrEmpty(quest.targetLocation) ? "-" : quest.targetLocation;
        rewardText.text = quest.reward.ToString("N0") + " 골드";
        descriptionText.text = quest.description;

        bool done = currentTab == QuestTab.Completed;
        var sb = new StringBuilder();
        foreach (string objective in quest.objectives)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(done ? "■  " : "□  ").Append(objective);
        }
        objectivesText.text = sb.ToString();

        // 의뢰는 물품을 잃으면 자동으로 포기(실패)되므로 직접 취소하는 [의뢰 취소] 버튼은 쓰지 않음
        if (cancelButton != null) cancelButton.SetActive(false);
    }

    // [취소] [의뢰 취소] 버튼 → 확인 팝업 열기
    public void OnClickCancel()
    {
        if (selectedQuest == null || confirmPopup == null) return;

        SetPopup("정말 취소할까요?",
            selectedQuest.questName + "\n받은 물품은 회수되고, 의뢰를 준 곳에서 다시 받을 수 있어요.",
            true);
        confirmPopup.SetActive(true);
    }

    // [취소] 팝업의 [취소하기] 버튼 → 실제로 취소
    public void OnConfirmCancel()
    {
        var manager = QuestManager.Instance;
        if (manager == null || selectedQuest == null) return;

        QuestData quest = selectedQuest;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;

        var before = CountItems(inventory);
        bool cancelled = manager.CancelQuest(quest, inventory);
        var after = CountItems(inventory);

        selectedQuest = null;
        Refresh(); // 목록에서 사라지고 다음 의뢰(없으면 빈 화면)가 선택됨

        // 취소했다는 걸 알 수 있게 결과(회수된 물품 포함)를 팝업으로 보여줌. [확인]을 누르면 닫힘
        // (Refresh가 팝업을 닫으므로 그 뒤에 다시 연다)
        if (cancelled && confirmPopup != null)
        {
            SetPopup("의뢰를 취소했어요", "'" + quest.questName + "'\n" + DescribeRecovered(before, after), false);
            confirmPopup.SetActive(true);
        }
    }

    // 팝업을 "정말 취소할까요?"(취소하기 / 돌아가기) 또는 "취소했어요"(확인 하나) 상태로 바꿈.
    // 팝업 안의 오브젝트는 이름으로 찾음 (Box/Title, Box/취소하기Button, Box/돌아가기Button/Label)
    void SetPopup(string title, string message, bool askConfirm)
    {
        if (confirmText != null) confirmText.text = message;

        Transform box = confirmPopup != null ? confirmPopup.transform.Find("Box") : null;
        if (box == null) return;

        Transform titleObject = box.Find("Title");
        if (titleObject != null) titleObject.GetComponent<TMP_Text>().text = title;

        Transform applyButton = box.Find("취소하기Button");
        if (applyButton != null) applyButton.gameObject.SetActive(askConfirm);

        Transform backButton = box.Find("돌아가기Button");
        if (backButton == null) return;

        Transform label = backButton.Find("Label");
        if (label != null) label.GetComponent<TMP_Text>().text = askConfirm ? "돌아가기" : "확인";

        // 결과 화면에서는 [확인] 하나만 가운데에 둠
        var rect = (RectTransform)backButton;
        rect.anchoredPosition = new Vector2(askConfirm ? 280f : 170f, rect.anchoredPosition.y);
    }

    static Dictionary<ItemData, int> CountItems(Inventory inventory)
    {
        var counts = new Dictionary<ItemData, int>();
        if (inventory == null) return counts;

        foreach (var item in inventory.Items)
        {
            if (item == null) continue;
            int count;
            counts.TryGetValue(item, out count);
            counts[item] = count + 1;
        }
        return counts;
    }

    // 취소 전후 가방을 비교해서 회수된 물품을 "유리병 3개" 형태로 보여줌
    static string DescribeRecovered(Dictionary<ItemData, int> before, Dictionary<ItemData, int> after)
    {
        var sb = new StringBuilder();
        foreach (var pair in before)
        {
            int left;
            after.TryGetValue(pair.Key, out left);
            int removed = pair.Value - left;
            if (removed <= 0) continue;

            if (sb.Length > 0) sb.Append(", ");
            sb.Append(pair.Key.itemName).Append(' ').Append(removed).Append("개");
        }
        return sb.Length > 0 ? "회수된 물품: " + sb : "회수된 물품 없음";
    }

    // [취소] 팝업의 [돌아가기] 버튼
    public void CloseConfirm()
    {
        if (confirmPopup != null) confirmPopup.SetActive(false);
    }

    static string FormatRequiredItems(QuestData quest)
    {
        if (quest.requiredItems == null || quest.requiredItems.Count == 0) return "-";

        var sb = new StringBuilder();
        foreach (var req in quest.requiredItems)
        {
            if (req.item == null) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(req.item.itemName).Append(' ').Append(req.quantity).Append("개");
        }
        return sb.Length > 0 ? sb.ToString() : "-";
    }
}
