using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 태블릿 메뉴 '가방' 탭. 플레이어(Player 태그)의 Inventory를 그대로 보여줍니다.
public class InventoryPanelController : MonoBehaviour
{
    [Header("슬롯 그리드")]
    public Transform slotGridParent;
    public InventorySlotUI slotPrefab;
    public int columns = 5;
    public int rows = 4;

    [Header("카테고리 탭 (0: 배달품, 1: 소모품)")]
    public Button[] tabButtons;
    public GameObject[] tabUnderlines;

    [Header("재화")]
    public TMP_Text coinText;

    [Header("상세 정보")]
    public GameObject detailRoot;
    public GameObject emptyDetailText;
    public TMP_Text categoryLabel;
    public TMP_Text nameText;
    public Image iconImage;
    public TMP_Text iconFallbackText;
    public GameObject qualityRow;
    public RectTransform qualityFill;
    public TMP_Text qualityText;
    public TMP_Text traitText;
    public TMP_Text descriptionText;

    private static readonly string[] TabNames = { "배달품", "소모품" };

    private Inventory inventory;
    private PlayerWallet wallet;
    private readonly List<InventorySlotUI> slots = new List<InventorySlotUI>();
    private int currentTab = 0;
    private ItemData selectedItem;
    private RectTransform qualityBarRect;
    private int selectedQuality = Inventory.FullQuality; // 선택한 아이템이 가방에서 가진 품질(%)

    void OnEnable()
    {
        currentTab = 0; // 열 때마다 배달품 탭부터
        selectedItem = null;
        ResolveDetailReferences();
        FindInventory();
        Refresh();
    }

    void OnDisable()
    {
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        if (wallet != null) wallet.OnGoldChanged -= OnGoldChanged;
        inventory = null;
        wallet = null;
    }

    void ResolveDetailReferences()
    {
        Transform detail = transform.Find("ItemDetail");
        if (detail == null) return;

        if (categoryLabel == null)
            categoryLabel = FindDetailComponent<TMP_Text>(detail, "Category");
        if (nameText == null)
            nameText = FindDetailComponent<TMP_Text>(detail, "Name");
        if (iconImage == null)
            iconImage = FindDetailComponent<Image>(detail, "IconBox/Icon");
        if (qualityBarRect == null && qualityFill != null && qualityFill.parent != null)
            qualityBarRect = FindDetailComponent<RectTransform>(qualityFill.parent, "QualityBar");
    }

    static T FindDetailComponent<T>(Transform detail, string path) where T : Component
    {
        Transform target = detail.Find(path);
        return target != null ? target.GetComponent<T>() : null;
    }

    void FindInventory()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        inventory = player != null ? player.GetComponent<Inventory>() : null;
        wallet = player != null ? player.GetComponent<PlayerWallet>() : null;
        if (inventory != null) inventory.OnInventoryChanged += Refresh;
        if (wallet != null) wallet.OnGoldChanged += OnGoldChanged;
    }

    void OnGoldChanged(int gold)
    {
        coinText.text = gold.ToString("N0");
    }

    // 현재는 모든 아이템이 배달품입니다. 소모품 데이터가 생기면 여기서 분류하세요.
    static bool BelongsToTab(ItemData item, int tab) => tab == 0;

    public void SelectTab(int tab)
    {
        currentTab = tab;
        selectedItem = null;
        Refresh();
    }

    void Refresh()
    {
        var shown = new List<ItemData>();
        if (inventory != null)
        {
            foreach (var item in inventory.Items)
            {
                if (BelongsToTab(item, currentTab)) shown.Add(item);
            }
        }

        // 선택한 아이템이 사라졌으면(퀘스트 완료 등) 첫 번째 아이템을 선택
        if (selectedItem == null || !shown.Contains(selectedItem))
            selectedItem = shown.Count > 0 ? shown[0] : null;

        int capacity = inventory != null ? inventory.maxSlots : 0;
        int total = Mathf.Max(columns * rows, capacity);
        BuildSlots(total);

        selectedQuality = Inventory.FullQuality;
        bool selectedMarked = false;
        for (int i = 0; i < slots.Count; i++)
        {
            ItemData item = i < shown.Count ? shown[i] : null;
            bool locked = i >= capacity; // 가방 용량 밖의 칸은 잠김
            slots[i].Setup(item, locked, this);

            if (item != null && !selectedMarked && item == selectedItem)
            {
                slots[i].SetSelected(true);
                selectedMarked = true;
                selectedQuality = QualityOfSlot(i);
            }
        }

        for (int i = 0; i < tabUnderlines.Length; i++)
            tabUnderlines[i].SetActive(i == currentTab);

        coinText.text = (wallet != null ? wallet.Gold : 0).ToString("N0");
        ShowDetail(selectedItem);
    }

    // 슬롯 번호의 아이템이 가방에서 가진 품질 (표시 순서가 가방 순서와 같은 탭 기준)
    int QualityOfSlot(int slotIndex)
    {
        return inventory != null && slotIndex >= 0 ? inventory.GetQuality(slotIndex) : Inventory.FullQuality;
    }

    void BuildSlots(int count)
    {
        while (slots.Count < count)
            slots.Add(Instantiate(slotPrefab, slotGridParent));
        for (int i = 0; i < slots.Count; i++)
            slots[i].gameObject.SetActive(i < count);
    }

    public void Select(InventorySlotUI slot)
    {
        selectedItem = slot.Item;
        selectedQuality = QualityOfSlot(slots.IndexOf(slot));
        foreach (var s in slots) s.SetSelected(s == slot);
        ShowDetail(selectedItem);
    }

    void ShowDetail(ItemData item)
    {
        bool has = item != null;
        detailRoot.SetActive(has);
        emptyDetailText.SetActive(!has);
        if (!has) return;

        categoryLabel.text = TabNames[currentTab];
        nameText.text = item.itemName;

        bool hasIcon = item.icon != null;
        iconImage.enabled = hasIcon;
        iconImage.sprite = hasIcon ? item.icon : null;
        if (iconFallbackText != null)
        {
            iconFallbackText.gameObject.SetActive(!hasIcon);
            iconFallbackText.text = item.itemName;
        }

        // 아이템 하나하나가 들고 있는 현재 품질을 보여줌 (배송 중 하트가 깎이면 줄어듦)
        qualityRow.SetActive(true);
        if (qualityFill != null && qualityBarRect != null)
        {
            float fillAmount = Mathf.Clamp01(selectedQuality / 100f);
            qualityFill.anchorMin = qualityBarRect.anchorMin;
            qualityFill.anchorMax = qualityBarRect.anchorMin;
            qualityFill.pivot = new Vector2(0f, qualityBarRect.pivot.y);
            qualityFill.anchoredPosition = new Vector2(
                qualityBarRect.anchoredPosition.x - qualityBarRect.rect.width * qualityBarRect.pivot.x,
                qualityBarRect.anchoredPosition.y);
            qualityFill.sizeDelta = new Vector2(
                qualityBarRect.rect.width * fillAmount,
                qualityBarRect.rect.height);
            qualityFill.localScale = qualityBarRect.localScale;
            qualityFill.SetSiblingIndex(qualityBarRect.GetSiblingIndex() + 1);

            Image fillImage = qualityFill.GetComponent<Image>();
            if (fillImage != null)
            {
                fillImage.color = new Color32(46, 200, 0, 255);
                fillImage.type = Image.Type.Sliced;
            }
        }
        qualityText.text = selectedQuality + "%";

        traitText.text = ItemData.GetTraitLabel(item.itemType);
        descriptionText.text = string.IsNullOrEmpty(item.description) ? "설명이 없습니다." : item.description;
    }
}
