using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 사무실 PC의 '장비 강화 - 마법 부여' 화면. (PCBoardCanvas의 MonitorFrameEquip에 부착)
// 장비를 고르고 → 빈 마법 슬롯의 +를 누르고 → 목록에서 스크롤을 고르고 → '마법 부여'를 누르면 스크롤 1개를 써서 붙음
public class ScrollEnchantUI : MonoBehaviour
{
    [Serializable]
    public class GearTab
    {
        public EquipSlotType slot;
        public Button button;
        public Image icon;
        public GameObject underline;
    }

    [Serializable]
    public class MagicSlot
    {
        public Button button;
        public GameObject plus;          // 빈 슬롯 표시
        public CanvasGroup content;      // 붙은 스크롤은 불투명, 고르는 중인 스크롤은 반투명
        public Image icon;
        public TMP_Text label;           // 아이콘 그림이 아직 없을 때 대신 보여줄 이름
        public GameObject selectedFrame;
    }

    [Header("장비 고르기")]
    public GearTab[] gearTabs;

    [Header("고른 장비")]
    public Image gearIcon;
    public TMP_Text gearCategoryText;
    public TMP_Text gearNameText;
    public TMP_Text effectText;

    [Header("마법 슬롯")]
    public TMP_Text slotCountText;
    public MagicSlot[] magicSlots;

    [Header("스크롤 목록")]
    public GameObject listPlaceholder;   // +를 누르기 전에 보이는 빈 칸들
    public TMP_Text listHintText;
    public ScrollRect listScroll;
    public Button rowTemplate;           // 자식: Icon, Name, Description, SelectedFrame. 꺼둔 견본
    public Button scrollUpButton;
    public Button scrollDownButton;
    public Button enchantButton;

    private const float PreviewAlpha = 0.5f;
    private static readonly Color GearIdle = new Color(1f, 1f, 1f, 0.45f);

    private readonly List<GameObject> rows = new List<GameObject>();
    private PlayerEquipment equipment;
    private PlayerScrolls store;
    private EquipSlotType gear = EquipSlotType.Weapon;
    private int openSlot = -1;           // +를 누른 마법 슬롯 (-1이면 없음)
    private MagicScrollData picked;      // 목록에서 고른 스크롤

    void Awake()
    {
        if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
        foreach (var tab in gearTabs)
        {
            EquipSlotType captured = tab.slot;
            tab.button.onClick.AddListener(() => SelectGear(captured));
        }
        for (int i = 0; i < magicSlots.Length; i++)
        {
            int captured = i;
            magicSlots[i].button.onClick.AddListener(() => ToggleSlot(captured));
        }
        enchantButton.onClick.AddListener(Enchant);
        scrollUpButton.onClick.AddListener(() => ScrollBy(1));
        scrollDownButton.onClick.AddListener(() => ScrollBy(-1));
    }

    void OnEnable()
    {
        equipment = FindFirstObjectByType<PlayerEquipment>();
        store = equipment != null ? equipment.GetComponent<PlayerScrolls>() : null;
        SelectGear(EquipSlotType.Weapon);
    }

    void Update() => RefreshArrows();

    void SelectGear(EquipSlotType slot)
    {
        gear = slot;
        openSlot = -1;
        picked = null;
        Refresh(true);
    }

    // 빈 슬롯의 +를 누르면 스크롤 목록을 열고, 같은 슬롯을 다시 누르면 취소
    void ToggleSlot(int index)
    {
        if (equipment == null || equipment.GetEquipped(gear) == null || equipment.GetScroll(gear, index) != null) return;
        bool wasOpen = openSlot >= 0;
        openSlot = openSlot == index ? -1 : index;
        if (openSlot < 0) picked = null;
        Refresh(!wasOpen);
    }

    void Pick(MagicScrollData scroll)
    {
        picked = picked == scroll ? null : scroll;
        Refresh(false);
    }

    void Enchant()
    {
        if (equipment == null || picked == null || openSlot < 0) return;
        if (!equipment.AttachScroll(gear, openSlot, picked, store)) return;
        AudioManager.Play(Sfx.QuestAccept);
        openSlot = -1;
        picked = null;
        Refresh(true);
    }

    // ---------- 화면 갱신 ----------

    void Refresh(bool resetScroll)
    {
        RefreshGear();
        RefreshSlots();
        RefreshList(resetScroll);
        enchantButton.interactable = picked != null && openSlot >= 0;
    }

    void RefreshGear()
    {
        foreach (var tab in gearTabs)
        {
            bool on = tab.slot == gear;
            var tabItem = equipment != null ? equipment.GetEquipped(tab.slot) : null;
            SetIcon(tab.icon, tabItem != null ? tabItem.icon : null);
            tab.icon.color = on ? Color.white : GearIdle;
            tab.underline.SetActive(on);
        }

        var item = equipment != null ? equipment.GetEquipped(gear) : null;
        SetIcon(gearIcon, item != null ? item.icon : null);
        gearCategoryText.text = GetGearLabel(gear);
        gearNameText.text = item != null ? item.equipName : "장비 없음";

        string attached = equipment != null ? equipment.GetScrollEffectText(gear) : "";
        if (picked != null) effectText.text = attached + (attached.Length > 0 ? "  " : "") + "<color=#E53935>+ " + picked.EffectLabel + "</color>";
        else effectText.text = attached.Length > 0 ? attached : "없음";
    }

    void RefreshSlots()
    {
        int count = equipment != null ? equipment.CountScrolls(gear) : 0;
        slotCountText.text = count + " / " + PlayerEquipment.ScrollSlotsPerEquipment;

        for (int i = 0; i < magicSlots.Length; i++)
        {
            var view = magicSlots[i];
            var attached = equipment != null ? equipment.GetScroll(gear, i) : null;
            var shown = attached != null ? attached : i == openSlot ? picked : null;

            view.plus.SetActive(shown == null);
            view.content.gameObject.SetActive(shown != null);
            view.content.alpha = attached != null ? 1f : PreviewAlpha;
            view.selectedFrame.SetActive(i == openSlot);
            if (shown == null) continue;
            SetIcon(view.icon, shown.icon);
            view.label.text = shown.icon == null ? shown.EffectLabel : "";
        }
    }

    void RefreshList(bool resetScroll)
    {
        foreach (var row in rows) Destroy(row);
        rows.Clear();

        bool open = openSlot >= 0;
        listPlaceholder.SetActive(!open);
        if (open && store != null)
        {
            // 고른 장비에 붙일 수 있는 스크롤만 보여줌
            foreach (var entry in store.All)
                if (entry.Key.FitsSlot(gear)) AddRow(entry.Key, entry.Value);
        }

        string hint = !open ? "마법 슬롯의 + 를 눌러\n스크롤을 골라 주세요."
            : rows.Count == 0 ? "이 장비에 붙일 수 있는\n스크롤이 없습니다." : "";
        listHintText.text = hint;
        listHintText.gameObject.SetActive(hint.Length > 0);

        if (resetScroll) listScroll.verticalNormalizedPosition = 1f;
    }

    void AddRow(MagicScrollData scroll, int count)
    {
        var row = Instantiate(rowTemplate, listScroll.content);
        row.gameObject.SetActive(true);
        rows.Add(row.gameObject);

        bool alreadyOn = equipment.HasScroll(gear, scroll);
        SetIcon(row.transform.Find("Icon").GetComponent<Image>(), scroll.icon);
        row.transform.Find("Name").GetComponent<TMP_Text>().text = scroll.scrollName + (count > 1 ? " x" + count : "");
        row.transform.Find("Description").GetComponent<TMP_Text>().text = alreadyOn ? "이미 이 장비에 부여된 마법입니다." : scroll.description;
        row.transform.Find("SelectedFrame").gameObject.SetActive(scroll == picked);
        row.interactable = !alreadyOn;
        row.onClick.AddListener(() => Pick(scroll));
    }

    // 위아래에 더 볼 스크롤이 있을 때만 화살표를 보여줌
    void RefreshArrows()
    {
        bool canScroll = openSlot >= 0 && listScroll.content.rect.height > listScroll.viewport.rect.height + 1f;
        float position = listScroll.verticalNormalizedPosition;
        scrollUpButton.gameObject.SetActive(canScroll && position < 0.99f);
        scrollDownButton.gameObject.SetActive(canScroll && position > 0.01f);
    }

    // 화살표 한 번에 스크롤 한 줄씩 이동
    void ScrollBy(int direction)
    {
        float hidden = listScroll.content.rect.height - listScroll.viewport.rect.height;
        if (hidden <= 0f) return;
        float row = ((RectTransform)rowTemplate.transform).rect.height;
        listScroll.verticalNormalizedPosition = Mathf.Clamp01(listScroll.verticalNormalizedPosition + direction * row / hidden);
    }

    // 그림이 아직 없으면 빈칸으로 둠
    static void SetIcon(Image image, Sprite sprite)
    {
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    static string GetGearLabel(EquipSlotType slot)
    {
        switch (slot)
        {
            case EquipSlotType.Weapon: return "무기";
            case EquipSlotType.Head: return "헬멧";
            case EquipSlotType.Body: return "옷";
            case EquipSlotType.Shoes: return "신발";
            default: return "";
        }
    }
}
