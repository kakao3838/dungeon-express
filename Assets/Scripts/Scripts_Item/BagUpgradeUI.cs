using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 사무실 PC의 '가방 강화' 화면. (PCBoardCanvas의 MonitorFrameBag에 부착)
// 슬롯 확장: 돈을 내고 가방 칸 수를 늘림 / 슬롯 강화: 칸과 효과를 골라 그 칸 물품의 품질 감소를 줄임
// 비용과 수치는 BagUpgradeRules에 있음
public class BagUpgradeUI : MonoBehaviour
{
    [Serializable]
    public class Cell
    {
        public Button button;
        public Image itemIcon;           // 지금 그 칸에 든 물품
        public GameObject lockMark;
        public GameObject selectedFrame;
        public TMP_Text levelText;       // 강화 단계 합계 (+1, +2 ...)
    }

    [Serializable]
    public class EffectRow
    {
        public BagSlotEffect effect;
        public Button button;
        public Image icon;               // 그림이 없으면 빈칸
        public TMP_Text nameText;
        public TMP_Text descriptionText;
        public TMP_Text percentText;
        public GameObject selectedFrame;
    }

    [Header("공통")]
    public TMP_Text goldText;
    public Button expandMenu;
    public Button enhanceMenu;
    public GameObject expandMenuPill;    // 고른 메뉴 뒤의 주황 띠
    public GameObject enhanceMenuPill;
    public GameObject expandPanel;
    public GameObject enhancePanel;

    [Header("슬롯 확장")]
    public TMP_Text currentSlotsText;
    public TMP_Text nextSlotsText;
    public TMP_Text expandCostText;
    public Button expandButton;

    [Header("슬롯 강화")]
    public Cell[] cells;
    public EffectRow[] effectRows;
    public TMP_Text enhanceCostText;
    public Button enhanceButton;

    private static readonly Color TextNormal = new Color(0.1f, 0.1f, 0.1f);
    private static readonly Color TextShort = new Color(0.9f, 0.22f, 0.21f); // 돈이 모자랄 때

    private Inventory inventory;
    private PlayerWallet wallet;
    private bool enhancing;
    private int selectedCell;
    private BagSlotEffect selectedEffect = BagSlotEffect.Protect;

    void Awake()
    {
        expandMenu.onClick.AddListener(() => ShowMenu(false));
        enhanceMenu.onClick.AddListener(() => ShowMenu(true));
        expandButton.onClick.AddListener(Expand);
        enhanceButton.onClick.AddListener(Enhance);
        for (int i = 0; i < cells.Length; i++)
        {
            int captured = i;
            cells[i].button.onClick.AddListener(() => { selectedCell = captured; Refresh(); });
        }
        foreach (var row in effectRows)
        {
            BagSlotEffect captured = row.effect;
            row.nameText.text = BagUpgradeRules.NameOf(captured);
            row.descriptionText.text = BagUpgradeRules.DescriptionOf(captured);
            row.icon.enabled = row.icon.sprite != null;
            row.button.onClick.AddListener(() => { selectedEffect = captured; Refresh(); });
        }
    }

    void OnEnable()
    {
        inventory = FindFirstObjectByType<Inventory>();
        wallet = inventory != null ? inventory.GetComponent<PlayerWallet>() : null;
        selectedCell = 0;
        selectedEffect = BagSlotEffect.Protect;
        ShowMenu(false);
    }

    public void ShowMenu(bool enhance)
    {
        enhancing = enhance;
        Refresh();
    }

    void Expand()
    {
        if (inventory != null && inventory.TryExpand(wallet)) AudioManager.Play(Sfx.QuestAccept);
        Refresh();
    }

    void Enhance()
    {
        if (inventory != null && inventory.TryUpgradeSlot(selectedCell, selectedEffect, wallet)) AudioManager.Play(Sfx.QuestAccept);
        Refresh();
    }

    // ---------- 화면 갱신 ----------

    void Refresh()
    {
        expandMenuPill.SetActive(!enhancing);
        enhanceMenuPill.SetActive(enhancing);
        expandPanel.SetActive(!enhancing);
        enhancePanel.SetActive(enhancing);
        goldText.text = Gold.ToString("N0");

        if (enhancing) RefreshEnhance();
        else RefreshExpand();
    }

    int Gold => wallet != null ? wallet.Gold : 0;

    void RefreshExpand()
    {
        int slots = inventory != null ? inventory.maxSlots : 0;
        int next = BagUpgradeRules.SlotsAfterExpand(slots);
        bool canGrow = inventory != null && next > slots;
        currentSlotsText.text = slots + "칸";
        nextSlotsText.text = canGrow ? next + "칸" : "최대";
        ShowCost(expandCostText, expandButton, BagUpgradeRules.ExpandCost, canGrow);
    }

    void RefreshEnhance()
    {
        int slots = inventory != null ? inventory.maxSlots : 0;
        for (int i = 0; i < cells.Length; i++)
        {
            bool open = i < slots;
            var item = open && i < inventory.Items.Count ? inventory.Items[i] : null;
            int total = 0;
            foreach (var row in effectRows) total += open ? inventory.GetSlotLevel(i, row.effect) : 0;

            cells[i].button.interactable = open;
            cells[i].lockMark.SetActive(!open);
            cells[i].selectedFrame.SetActive(open && i == selectedCell);
            cells[i].itemIcon.sprite = item != null ? item.icon : null;
            cells[i].itemIcon.enabled = item != null && item.icon != null;
            cells[i].levelText.text = total > 0 ? "+" + total : "";
        }

        foreach (var row in effectRows)
        {
            int level = inventory != null ? inventory.GetSlotLevel(selectedCell, row.effect) : 0;
            int percent = level * BagUpgradeRules.PercentPerLevel;
            row.percentText.text = level >= BagUpgradeRules.MaxLevel ? percent + "%  최대"
                : percent + "%  >  <color=#E53935>" + (percent + BagUpgradeRules.PercentPerLevel) + "%</color>";
            row.selectedFrame.SetActive(row.effect == selectedEffect);
        }

        bool canUpgrade = inventory != null && selectedCell < slots && inventory.GetSlotLevel(selectedCell, selectedEffect) < BagUpgradeRules.MaxLevel;
        ShowCost(enhanceCostText, enhanceButton, BagUpgradeRules.UpgradeCost, canUpgrade);
    }

    // 더 올릴 수 없으면 비용을 "-"로, 돈이 모자라면 빨갛게 보여주고 버튼을 막음
    void ShowCost(TMP_Text text, Button button, int cost, bool available)
    {
        bool enough = Gold >= cost;
        text.text = available ? cost.ToString("N0") : "-";
        text.color = available && !enough ? TextShort : TextNormal;
        button.interactable = available && enough;
    }
}
