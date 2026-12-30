using System;
using System.Collections.Generic;
using UnityEngine;

// 죽을 때 가방에서 사라진 아이템 하나 (이름표시, 분실물 회수용으로 품질도 같이 기억)
[Serializable]
public struct LostItem
{
    public ItemData item;
    public int quality;
}

public class Inventory : MonoBehaviour
{
    public const int FullQuality = 100;

    [Header("가방 설정")]
    public int maxSlots = 2; // 기획서 기준 1챕터 초기 가방 = 2칸

    [Header("품질 감소 완화 (가방 강화용)")]
    [Tooltip("품질이 깎일 때 곱해지는 배율. 1이면 그대로, 0.5면 절반만 깎임. 가방 슬롯 강화로 줄일 수 있게 열어 둠")]
    [Range(0f, 1f)] public float qualityLossMultiplier = 1f;

    private readonly List<ItemData> items = new List<ItemData>();
    // items와 같은 순서로 아이템 하나하나의 품질(%)을 들고 있음 (같은 종류의 물품도 품질이 서로 다를 수 있음)
    private readonly List<int> qualities = new List<int>();

    // 가방 칸마다 건 강화 단계 [칸, 효과]. 물품이 아니라 칸에 붙어 있음
    private readonly int[,] slotUpgrades = new int[BagUpgradeRules.MaxSlots, BagUpgradeRules.EffectCount];

    // UI가 이 이벤트를 구독해서 슬롯 표시를 갱신하면 됨 (아이템 추가/제거와 품질 변화 모두에서 호출됨)
    public event Action OnInventoryChanged;

    // 죽어서 잃어버린 아이템 기록 (나중에 분실물 회수 NPC가 돌려줄 때 씀. 지금은 보관만 함)
    private readonly List<LostItem> lostItems = new List<LostItem>();
    public IReadOnlyList<LostItem> LostItems => lostItems;

    public IReadOnlyList<ItemData> Items => items;
    public bool IsFull => items.Count >= maxSlots;

    // Loading replaces the entire bag, including loss history, without item grants.
    public void RestoreSaveState(int capacity, float lossMultiplier,
        List<LostItem> restoredItems, List<LostItem> restoredLostItems)
    {
        maxSlots = capacity;
        qualityLossMultiplier = lossMultiplier;
        items.Clear();
        qualities.Clear();
        lostItems.Clear();
        Array.Clear(slotUpgrades, 0, slotUpgrades.Length);
        foreach (var entry in restoredItems)
        {
            items.Add(entry.item);
            qualities.Add(entry.quality);
        }
        lostItems.AddRange(restoredLostItems);
    }

    public void NotifySaveRestored() => OnInventoryChanged?.Invoke();

    // ---------- 가방 강화 (PC '가방 강화' 화면) ----------

    // 돈을 내고 가방 칸을 늘림. 돈이 모자라거나 이미 최대면 false
    public bool TryExpand(PlayerWallet wallet)
    {
        int next = BagUpgradeRules.SlotsAfterExpand(maxSlots);
        if (next <= maxSlots || wallet == null || !wallet.TrySpend(BagUpgradeRules.ExpandCost)) return false;
        maxSlots = next;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public int GetSlotLevel(int slot, BagSlotEffect effect)
    {
        return slot >= 0 && slot < BagUpgradeRules.MaxSlots ? slotUpgrades[slot, (int)effect] : 0;
    }

    // 돈을 내고 열린 칸 하나의 효과를 한 단계 올림
    public bool TryUpgradeSlot(int slot, BagSlotEffect effect, PlayerWallet wallet)
    {
        if (slot < 0 || slot >= Mathf.Min(maxSlots, BagUpgradeRules.MaxSlots)) return false;
        if (slotUpgrades[slot, (int)effect] >= BagUpgradeRules.MaxLevel) return false;
        if (wallet == null || !wallet.TrySpend(BagUpgradeRules.UpgradeCost)) return false;
        slotUpgrades[slot, (int)effect]++;
        OnInventoryChanged?.Invoke();
        return true;
    }

    // 불러오기 전용 (RestoreSaveState 다음에 호출)
    public void RestoreSlotLevel(int slot, BagSlotEffect effect, int level) => slotUpgrades[slot, (int)effect] = level;

    // 이 칸의 물품이 해당 피해에서 덜 깎이는 비율(%)
    int SlotReductionPercent(int slot, DamageCause cause)
    {
        int percent = 0;
        for (int i = 0; i < BagUpgradeRules.EffectCount; i++)
            if (BagUpgradeRules.Applies((BagSlotEffect)i, cause)) percent += GetSlotLevel(slot, (BagSlotEffect)i) * BagUpgradeRules.PercentPerLevel;
        return Mathf.Min(100, percent);
    }

    public int GetQuality(int index)
    {
        return index >= 0 && index < qualities.Count ? qualities[index] : FullQuality;
    }

    public bool AddItem(ItemData item, int quality = FullQuality)
    {
        if (item == null) return false;

        if (IsFull)
        {
            Debug.Log("가방이 가득 찼습니다.");
            return false;
        }

        items.Add(item);
        qualities.Add(Mathf.Clamp(quality, 0, FullQuality));
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool RemoveItem(ItemData item)
    {
        int index = items.IndexOf(item);
        if (index < 0) return false;

        int ignored;
        return RemoveAt(index, out ignored);
    }

    // 지정한 칸의 아이템을 빼고, 그 아이템의 품질을 돌려줌 (배송 완료 때 실제 품질로 정산하기 위함)
    public bool RemoveAt(int index, out int quality)
    {
        quality = FullQuality;
        if (index < 0 || index >= items.Count) return false;

        quality = qualities[index];
        items.RemoveAt(index);
        qualities.RemoveAt(index);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public void ClearAll()
    {
        items.Clear();
        qualities.Clear();
        OnInventoryChanged?.Invoke();
    }

    // 죽었을 때: 가방 칸 수에 따라 정해진 개수만큼 랜덤으로 아이템을 잃음 (규칙은 DeathRules)
    // 잃은 아이템 목록을 돌려줌 (없으면 빈 목록)
    public List<LostItem> RemoveRandomOnDeath()
    {
        var lost = new List<LostItem>();
        int count = DeathRules.RollLossCount(maxSlots, items.Count);

        for (int n = 0; n < count && items.Count > 0; n++)
        {
            int index = UnityEngine.Random.Range(0, items.Count);
            LostItem entry = new LostItem { item = items[index], quality = qualities[index] };
            items.RemoveAt(index);
            qualities.RemoveAt(index);
            lost.Add(entry);
        }

        if (lost.Count > 0)
        {
            lostItems.AddRange(lost);
            OnInventoryChanged?.Invoke();
        }
        return lost;
    }

    // 가방 안 모든 물품의 품질을 깎음. lossFor는 아이템마다 깎을 %를 정해 줌 (가방 완화 배율과 칸 강화가 적용됨)
    public void ReduceQuality(Func<ItemData, int> lossFor, DamageCause cause = DamageCause.Generic)
    {
        bool changed = false;
        for (int i = 0; i < items.Count; i++)
        {
            int loss = Mathf.RoundToInt(lossFor(items[i]) * qualityLossMultiplier * (100 - SlotReductionPercent(i, cause)) / 100f);
            if (loss <= 0) continue;

            int before = qualities[i];
            qualities[i] = Mathf.Max(0, before - loss);
            if (qualities[i] != before) changed = true;
        }
        if (changed) OnInventoryChanged?.Invoke();
    }
}
