using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 퀘스트를 완료하면 뜨는 "배송 완료" 결과창입니다.
// 의뢰 물품별 품질/등급/보상과 기본 보상, 등급 보너스, 최종 보상을 보여주고 최종 보상을 지갑에 지급합니다.
// 확인 버튼(또는 F키)으로 닫습니다.
public class DeliveryCompleteWindow : MonoBehaviour
{
    [Header("연결")]
    public GameObject panel;
    public RectTransform rowsParent;
    public GameObject rowTemplate;        // 꺼둔 상태의 물품 한 줄 견본
    public TMP_Text baseRewardText;
    public TMP_Text gradeBonusText;
    public TMP_Text finalRewardText;

    [Header("물품 줄 배치 (견본 첫 줄의 위치에서 이 간격으로 아래로 쌓음)")]
    public float rowSpacing = 62f;

    [Header("품질 / 등급 규칙")]
    [Tooltip("품질 변동이 없는 물품의 품질. 품질 시스템이 생기면 실제 값으로 교체")]
    [Range(0, 100)] public int unchangedQuality = 100;
    public int gradeAMinQuality = 90;
    public int gradeBMinQuality = 70;
    [Tooltip("A등급이면 물품 기본 보상에 더해지는 비율 (0.2 = 20%)")]
    public float gradeABonusRate = 0.2f;

    public bool IsOpen => panel != null && panel.activeSelf;

    private readonly List<GameObject> spawnedRows = new List<GameObject>();
    private bool holdingPause;
    private int openedFrame = -1;
    private QuestData displayedQuest;

    void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (rowTemplate != null) rowTemplate.SetActive(false);

        // The reusable BaseUi frame owns its visual X button; connect it here
        // so the frame can be reused in this delivery window.
        if (panel != null)
        {
            foreach (var button in panel.GetComponentsInChildren<Button>(true))
            {
                if (button.name != "CloseButton" && button.name != "ConfirmButton") continue;
                button.onClick.AddListener(Close);
            }
        }
    }

    void Update()
    {
        if (SaveSlotWindow.BlocksGameplayInput) return;
        // 열린 뒤 F를 누르면 확인 (열린 그 프레임의 F는 무시)
        if (IsOpen && Time.frameCount != openedFrame)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.fKey.wasPressedThisFrame) Close();
        }
    }

    void OnDestroy()
    {
        ReleasePause(); // 창이 열린 채로 씬이 바뀌어도 시간이 멈춰 있지 않게
    }

    public void Show(QuestData quest)
    {
        if (panel == null || quest == null) return;

        displayedQuest = quest;
        BuildRows(quest, out int baseTotal, out int bonusTotal);

        int finalReward = baseTotal + bonusTotal;
        if (baseRewardText != null) baseRewardText.text = baseTotal.ToString();
        if (gradeBonusText != null) gradeBonusText.text = bonusTotal.ToString();
        if (finalRewardText != null) finalRewardText.text = finalReward.ToString();

        // 최종 보상을 지갑에 지급 (HUD 돈 표시가 자동 갱신됨)
        var wallet = FindFirstObjectByType<PlayerWallet>();
        if (wallet != null && finalReward > 0) wallet.AddGold(finalReward);

        panel.SetActive(true);
        openedFrame = Time.frameCount;
        if (!holdingPause)
        {
            holdingPause = true;
            GamePause.Push();
        }
    }

    // 확인 버튼의 OnClick에 연결됨
    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        QuestData closedQuest = displayedQuest;
        displayedQuest = null;
        if (closedQuest != null && QuestManager.Instance != null)
            QuestManager.Instance.NotifyQuestCompletionPresentationClosed(closedQuest);
        ReleasePause();
    }

    void ReleasePause()
    {
        if (!holdingPause) return;
        holdingPause = false;
        GamePause.Pop();
    }

    void BuildRows(QuestData quest, out int baseTotal, out int bonusTotal)
    {
        foreach (var r in spawnedRows) if (r != null) Destroy(r);
        spawnedRows.Clear();

        baseTotal = 0;
        bonusTotal = 0;
        if (rowTemplate == null || rowsParent == null) return;

        // 퀘스트 보수(reward)를 의뢰 물품 개수에 나눠서 물품별 기본 보상으로 씀
        int totalUnits = 0;
        foreach (var req in quest.requiredItems) totalUnits += Mathf.Max(1, req.quantity);
        if (totalUnits == 0) totalUnits = 1;

        Vector2 firstPos = ((RectTransform)rowTemplate.transform).anchoredPosition;
        int index = 0;

        for (int r = 0; r < quest.requiredItems.Count; r++)
        {
            var req = quest.requiredItems[r];
            if (req.item == null) continue;

            int units = Mathf.Max(1, req.quantity);
            int itemBase = Mathf.RoundToInt(quest.reward * (units / (float)totalUnits));

            // 배송 중 실제로 깎인 품질로 정산 (기록이 없으면 변동 없는 품질)
            int quality = QuestManager.Instance != null
                ? QuestManager.Instance.GetDeliveredQuality(quest, r, unchangedQuality)
                : unchangedQuality;
            bool failed = quality <= 0;
            string grade = quality >= gradeAMinQuality ? "A" : quality >= gradeBMinQuality ? "B" : "C";
            int itemBonus = (!failed && grade == "A") ? Mathf.RoundToInt(itemBase * gradeABonusRate) : 0;
            if (failed) itemBase = 0;

            baseTotal += itemBase;
            bonusTotal += itemBonus;

            var row = Instantiate(rowTemplate, rowsParent);
            row.SetActive(true);
            ((RectTransform)row.transform).anchoredPosition = firstPos + new Vector2(0f, -rowSpacing * index);
            spawnedRows.Add(row);
            index++;

            FillRow(row.transform, req.item.itemName + (units > 1 ? " x" + units : ""), quality, failed, grade, itemBase, itemBonus);
            AlignRowToHeaders((RectTransform)row.transform);
        }
        CenterTableFrame();
    }

    // 창 배치가 씬마다 복사돼 있어서(던전·정글 던전) 열 때 코드로 정렬함.
    // 품질(막대+%)과 보상(동전+금액) 묶음을 각 머리글 아래 가운데에 놓고, 금액이 길면 칸을 넓힘
    void AlignRowToHeaders(RectTransform row)
    {
        RectTransform content = rowsParent.parent as RectTransform;
        if (content == null) return;
        float rowCenter = row.anchoredPosition.x;

        var qualityHead = content.Find("HeadQuality") as RectTransform;
        var bar = row.Find("BarBg") as RectTransform;
        var percent = row.Find("PercentText") as RectTransform;
        if (qualityHead != null && bar != null && percent != null && bar.gameObject.activeSelf)
        {
            const float gap = 16f;
            float percentWidth = percent.GetComponent<TMP_Text>().preferredWidth;
            float left = qualityHead.anchoredPosition.x - (bar.sizeDelta.x + gap + percentWidth) / 2f - rowCenter;
            bar.anchoredPosition = new Vector2(left + bar.sizeDelta.x * bar.pivot.x, bar.anchoredPosition.y);
            percent.anchoredPosition = new Vector2(left + bar.sizeDelta.x + gap + percent.sizeDelta.x * percent.pivot.x, percent.anchoredPosition.y);
        }

        var rewardHead = content.Find("HeadReward") as RectTransform;
        var coin = row.Find("CoinIcon") as RectTransform;
        var reward = row.Find("RewardText") as RectTransform;
        if (rewardHead != null && coin != null && reward != null)
        {
            const float gap = 10f;
            float textWidth = reward.GetComponent<TMP_Text>().preferredWidth;
            reward.sizeDelta = new Vector2(Mathf.Max(reward.sizeDelta.x, textWidth), reward.sizeDelta.y);
            float left = rewardHead.anchoredPosition.x - (coin.sizeDelta.x + gap + textWidth) / 2f - rowCenter;
            coin.anchoredPosition = new Vector2(left + coin.sizeDelta.x * coin.pivot.x, coin.anchoredPosition.y);
            reward.anchoredPosition = new Vector2(left + coin.sizeDelta.x + gap + reward.sizeDelta.x * reward.pivot.x, reward.anchoredPosition.y);
        }
    }

    // 표 틀·제목·구분선을 창 가운데로 (조금 오른쪽으로 밀려 있었음)
    void CenterTableFrame()
    {
        RectTransform content = rowsParent != null ? rowsParent.parent as RectTransform : null;
        if (content == null) return;
        float center = content.rect.width / 2f;
        foreach (var name in new[] { "TableBox", "TableTitle", "Separator1", "Separator2" })
        {
            var rt = content.Find(name) as RectTransform;
            if (rt == null || rt.anchorMin.x != rt.anchorMax.x || rt.anchorMin.x != 0f) continue;
            rt.anchoredPosition = new Vector2(center + rt.sizeDelta.x * (rt.pivot.x - 0.5f), rt.anchoredPosition.y);
        }
    }

    static void FillRow(Transform row, string itemName, int quality, bool failed, string grade, int reward, int bonus)
    {
        SetText(row, "NameText", itemName);

        var barBg = row.Find("BarBg");
        var fail = row.Find("FailText");
        if (barBg != null) barBg.gameObject.SetActive(!failed);
        if (fail != null) fail.gameObject.SetActive(failed);

        // 품질 바: 칸 전체를 채운 막대의 오른쪽 끝(anchorMax.x)을 품질 비율로 줄여서 표현
        var fill = row.Find("BarBg/BarFill") as RectTransform;
        if (fill != null)
        {
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(quality / 100f), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        var percent = row.Find("PercentText");
        if (percent != null)
        {
            percent.gameObject.SetActive(!failed);
            SetText(row, "PercentText", quality + "%");
        }

        SetText(row, "GradeText", failed ? "" : grade);
        SetText(row, "RewardText", bonus > 0 ? reward + " <size=70%>+ " + bonus + "</size>" : reward.ToString());
    }

    static void SetText(Transform parent, string childName, string value)
    {
        var t = parent.Find(childName);
        if (t == null) return;
        var tmp = t.GetComponent<TMP_Text>();
        if (tmp != null) tmp.text = value;
    }
}
