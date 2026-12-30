using System;
using System.Collections.Generic;
using UnityEngine;

// 플레이어가 가진 마법 스크롤(종류별 개수)과 이미 연 상자 목록. (Player에 부착)
// 스크롤은 배송 물품이 아니라서 가방(Inventory) 칸을 차지하지 않는다.
public class PlayerScrolls : MonoBehaviour
{
    private readonly Dictionary<MagicScrollData, int> counts = new Dictionary<MagicScrollData, int>();
    private readonly HashSet<string> openedChests = new HashSet<string>();

    public event Action OnScrollsChanged;

    // 장비 강화 화면에서 보여줄 목록 (다 쓴 스크롤은 목록에서 빠짐)
    public IEnumerable<KeyValuePair<MagicScrollData, int>> All => counts;

    public int GetCount(MagicScrollData scroll)
    {
        int n;
        return scroll != null && counts.TryGetValue(scroll, out n) ? n : 0;
    }

    public void Add(MagicScrollData scroll, int amount = 1)
    {
        if (scroll == null || amount <= 0) return;
        counts[scroll] = GetCount(scroll) + amount;
        Debug.Log("스크롤 획득: " + scroll.scrollName + " (보유 " + counts[scroll] + "개)"); // 확인용, 나중에 지워도 됨
        OnScrollsChanged?.Invoke();
    }

    // 강화에 쓸 때 호출 (강화 화면을 만들 때 사용)
    public bool Spend(MagicScrollData scroll, int amount = 1)
    {
        if (GetCount(scroll) < amount) return false;
        counts[scroll] -= amount;
        if (counts[scroll] <= 0) counts.Remove(scroll);
        OnScrollsChanged?.Invoke();
        return true;
    }

    public bool HasOpenedChest(string chestId) => !string.IsNullOrEmpty(chestId) && openedChests.Contains(chestId);

    public void MarkChestOpened(string chestId)
    {
        if (!string.IsNullOrEmpty(chestId)) openedChests.Add(chestId);
    }

    // ---------- 저장 ----------

    public IEnumerable<string> OpenedChests => openedChests;

    public void RestoreSaveState(IEnumerable<KeyValuePair<MagicScrollData, int>> savedCounts, IEnumerable<string> savedChests)
    {
        counts.Clear();
        foreach (var entry in savedCounts) counts[entry.Key] = entry.Value;
        openedChests.Clear();
        foreach (string id in savedChests) MarkChestOpened(id);
    }

    public void NotifySaveRestored() => OnScrollsChanged?.Invoke();
}