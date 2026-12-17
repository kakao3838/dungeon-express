using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    [Header("Environment")]
    public Image environmentIcon;

    [Header("Gold")]
    public TMP_Text goldText;

    [Header("Quest list")]
    public GameObject questRoot;
    public Image questIcon;
    public Sprite mainQuestIcon;
    public Sprite normalQuestIcon;
    public Sprite finishedQuestIcon;
    public TMP_Text questNameText;
    public TMP_Text questSummaryText;
    public GameObject checkBox;
    public Sprite checkedObjectiveSprite;
    public Sprite uncheckedObjectiveSprite;

    [Header("Background")]
    public RectTransform background;

    [SerializeField, Min(0f)] private float questRowSpacing = 12f;

    private PlayerWallet wallet;
    private QuestManager questManager;
    private float baseBackgroundHeight;
    private float baseQuestRootHeight;
    private readonly List<QuestRow> extraRows = new List<QuestRow>();
    private readonly List<QuestData> acceptanceOrder = new List<QuestData>();
    private QuestData recentlyCompletedQuest;

    private struct QuestListItem
    {
        public QuestData quest;
        public bool completed;
    }

    private sealed class QuestRow
    {
        public Image icon;
        public TMP_Text title;
        public TMP_Text summary;
        public GameObject checkBox;
    }

    void Awake()
    {
        if (background != null) baseBackgroundHeight = background.sizeDelta.y;
        if (questRoot != null)
        {
            RectTransform rootRect = questRoot.GetComponent<RectTransform>();
            if (rootRect != null) baseQuestRootHeight = rootRect.sizeDelta.y;
            questRoot.SetActive(false);
        }

    }

    void Update()
    {
        if (wallet == null)
        {
            wallet = FindFirstObjectByType<PlayerWallet>();
            if (wallet != null)
            {
                wallet.OnGoldChanged += RefreshGold;
                RefreshGold(wallet.Gold);
            }
        }

        if (questManager == null && QuestManager.Instance != null)
        {
            questManager = QuestManager.Instance;
            questManager.OnQuestStarted += OnQuestStarted;
            questManager.OnQuestCompleted += OnQuestCompleted;
            questManager.OnQuestCompletionPresentationClosed += OnQuestCompletionPresentationClosed;
            questManager.OnQuestCancelled += OnQuestCancelled;
            questManager.OnStateRestored += OnQuestStateRestored;
            acceptanceOrder.Clear();
            acceptanceOrder.AddRange(questManager.activeQuests.Where(quest => quest != null));
            RefreshQuestList();
        }
    }

    void OnDestroy()
    {
        if (wallet != null) wallet.OnGoldChanged -= RefreshGold;
        if (questManager != null)
        {
            questManager.OnQuestStarted -= OnQuestStarted;
            questManager.OnQuestCompleted -= OnQuestCompleted;
            questManager.OnQuestCompletionPresentationClosed -= OnQuestCompletionPresentationClosed;
            questManager.OnQuestCancelled -= OnQuestCancelled;
            questManager.OnStateRestored -= OnQuestStateRestored;
        }
    }

    void RefreshGold(int gold)
    {
        if (goldText != null) goldText.text = gold.ToString();
    }

    void OnQuestStarted(QuestData quest)
    {
        if (quest != null && !acceptanceOrder.Contains(quest)) acceptanceOrder.Add(quest);
        RefreshQuestList();
    }

    void OnQuestCompleted(QuestData quest)
    {
        if (quest != null && !acceptanceOrder.Contains(quest)) acceptanceOrder.Add(quest);
        recentlyCompletedQuest = quest;
        RefreshQuestList();
    }

    void OnQuestCompletionPresentationClosed(QuestData quest)
    {
        if (quest != recentlyCompletedQuest) return;
        acceptanceOrder.Remove(quest);
        recentlyCompletedQuest = null;
        RefreshQuestList();
    }

    void OnQuestCancelled(QuestData quest)
    {
        acceptanceOrder.Remove(quest);
        RefreshQuestList();
    }

    void OnQuestStateRestored()
    {
        acceptanceOrder.Clear();
        acceptanceOrder.AddRange(questManager.activeQuests.Where(quest => quest != null));
        recentlyCompletedQuest = null;
        RefreshQuestList();
    }

    void RefreshQuestList()
    {
        if (questManager == null || questRoot == null || questIcon == null ||
            questNameText == null || questSummaryText == null)
            return;

        // Keep the acceptance sequence; category never changes row priority.
        List<QuestListItem> quests = acceptanceOrder
            .Where(quest => quest != null &&
                (questManager.activeQuests.Contains(quest) ||
                 quest == recentlyCompletedQuest))
            .Select(quest => new QuestListItem
            {
                quest = quest,
                completed = quest == recentlyCompletedQuest
            })
            .ToList();

        questRoot.SetActive(quests.Count > 0);
        if (quests.Count == 0)
        {
            SetBackgroundHeight(baseQuestRootHeight);
            return;
        }

        EnsureRows(quests.Count);

        float yOffset = 0f;
        for (int i = 0; i < quests.Count; i++)
        {
            QuestData quest = quests[i].quest;
            QuestRow row = GetRow(i);
            List<string> objectives = GetObjectives(quest);
            row.icon.sprite = quest.category == QuestCategory.Main ? mainQuestIcon : normalQuestIcon;
            row.title.text = quest.questName;
            row.summary.text = string.Join("\n", objectives);

            PositionRow(row, yOffset);
            PositionCheckBox(row.checkBox, yOffset);
            SetCheckBoxState(row.checkBox, quests[i].completed);
            float summaryHeight = Mathf.Max(34f, row.summary.GetPreferredValues(
                row.summary.text, row.summary.rectTransform.rect.width, 0f).y);
            row.summary.rectTransform.sizeDelta = new Vector2(
                row.summary.rectTransform.sizeDelta.x, summaryHeight);
            yOffset += 50f + summaryHeight + questRowSpacing;
        }

        float contentHeight = Mathf.Max(baseQuestRootHeight, yOffset - questRowSpacing);
        SetBackgroundHeight(contentHeight);
    }

    List<string> GetObjectives(QuestData quest)
    {
        List<string> lines = quest.objectives == null
            ? new List<string>()
            : quest.objectives.Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (lines.Count == 0 && !string.IsNullOrWhiteSpace(quest.description))
            lines.Add(quest.description);
        return lines;
    }

    void EnsureRows(int count)
    {
        while (extraRows.Count + 1 < count)
        {
            Image iconClone = Instantiate(questIcon, questRoot.transform);
            TMP_Text titleClone = Instantiate(questNameText, questRoot.transform);
            TMP_Text summaryClone = Instantiate(questSummaryText, questRoot.transform);
            GameObject checkBoxClone = Instantiate(checkBox, questRoot.transform);
            extraRows.Add(new QuestRow
            {
                icon = iconClone,
                title = titleClone,
                summary = summaryClone,
                checkBox = checkBoxClone
            });
        }

        for (int i = 0; i < extraRows.Count; i++)
        {
            bool active = i + 1 < count;
            extraRows[i].icon.gameObject.SetActive(active);
            extraRows[i].title.gameObject.SetActive(active);
            extraRows[i].summary.gameObject.SetActive(active);
            extraRows[i].checkBox.SetActive(active);
        }
    }

    QuestRow GetRow(int index)
    {
        if (index == 0)
            return new QuestRow
            {
                icon = questIcon,
                title = questNameText,
                summary = questSummaryText,
                checkBox = checkBox
            };
        return extraRows[index - 1];
    }

    static void PositionRow(QuestRow row, float yOffset)
    {
        RectTransform iconRect = row.icon.rectTransform;
        RectTransform titleRect = row.title.rectTransform;
        RectTransform summaryRect = row.summary.rectTransform;
        iconRect.anchoredPosition = new Vector2(0f, -2f - yOffset);
        titleRect.anchoredPosition = new Vector2(56f, 2f - yOffset);
        summaryRect.anchoredPosition = new Vector2(46f, -50f - yOffset);
    }

    static void PositionCheckBox(GameObject box, float yOffset)
    {
        if (box == null) return;
        RectTransform rect = box.GetComponent<RectTransform>();
        if (rect != null) rect.anchoredPosition = new Vector2(0f, -yOffset);
    }

    void SetCheckBoxState(GameObject box, bool completed)
    {
        if (box == null) return;
        box.SetActive(true);
        Transform border = box.transform.Find("CheckBoxBorder");
        Transform inner = box.transform.Find("CheckBoxInner");
        Transform check = box.transform.Find("CheckBoxImg");
        if (border != null) border.gameObject.SetActive(false);
        if (inner != null) inner.gameObject.SetActive(false);
        if (check != null)
        {
            Image image = check.GetComponent<Image>();
            if (image != null)
            {
                Sprite stateSprite = completed ? checkedObjectiveSprite : uncheckedObjectiveSprite;
                if (stateSprite != null) image.sprite = stateSprite;
            }
            check.gameObject.SetActive(true);
        }
    }

    void SetBackgroundHeight(float contentHeight)
    {
        RectTransform rootRect = questRoot.GetComponent<RectTransform>();
        if (rootRect != null)
            rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x, contentHeight);

        if (background != null)
        {
            float growth = Mathf.Max(0f, contentHeight - baseQuestRootHeight);
            background.sizeDelta = new Vector2(background.sizeDelta.x, baseBackgroundHeight + growth);
        }
    }
}
