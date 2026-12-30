using System;
using UnityEngine;

public class PlayerEquipment : MonoBehaviour
{
    [Header("시작 장비 (게임 시작 시 비어 있는 부위에만 장착)")]
    public EquipmentData[] startingEquipment;

    private EquipmentData[] equipped = new EquipmentData[4]; // EquipSlotType 개수만큼

    public event Action OnEquipmentChanged;

    void Start()
    {
        foreach (var item in startingEquipment)
        {
            if (item != null && GetEquipped(item.slotType) == null)
                GiveEquipment(item);
        }
    }

    public EquipmentData GetEquipped(EquipSlotType slot) => equipped[(int)slot];

    // 보물상자 등에서 장비를 획득했을 때 호출 — 해당 부위 장비를 교체
    public void GiveEquipment(EquipmentData item)
    {
        if (item == null) return;
        equipped[(int)item.slotType] = item;
        OnEquipmentChanged?.Invoke();
    }

    // ---------- 마법 스크롤 (마법 부여) ----------

    public const int ScrollSlotsPerEquipment = 3; // 장비 하나에 붙일 수 있는 스크롤 수

    // [장비 부위][마법 슬롯 번호]. 빈 슬롯은 null
    private readonly MagicScrollData[,] scrolls = new MagicScrollData[4, ScrollSlotsPerEquipment];

    public MagicScrollData GetScroll(EquipSlotType slot, int index) => scrolls[(int)slot, index];

    public int CountScrolls(EquipSlotType slot)
    {
        int count = 0;
        for (int i = 0; i < ScrollSlotsPerEquipment; i++)
            if (scrolls[(int)slot, i] != null) count++;
        return count;
    }

    // 같은 스크롤은 한 장비에 한 번만 붙일 수 있음
    public bool HasScroll(EquipSlotType slot, MagicScrollData scroll)
    {
        for (int i = 0; i < ScrollSlotsPerEquipment; i++)
            if (scroll != null && scrolls[(int)slot, i] == scroll) return true;
        return false;
    }

    // 어느 장비든 이 효과의 스크롤이 붙어 있는지 (MagicScrollData.effectId)
    public bool HasScrollEffect(string effectId)
    {
        foreach (var scroll in scrolls)
            if (scroll != null && scroll.effectId == effectId) return true;
        return false;
    }

    // 붙어 있는 마법 효과 이름들 ("냉기, 화염"). 없으면 빈 문자열
    public string GetScrollEffectText(EquipSlotType slot)
    {
        string text = "";
        for (int i = 0; i < ScrollSlotsPerEquipment; i++)
        {
            var scroll = scrolls[(int)slot, i];
            if (scroll != null) text += (text.Length > 0 ? ", " : "") + scroll.EffectLabel;
        }
        return text;
    }

    // 가진 스크롤 1개를 써서 빈 마법 슬롯에 붙임
    public bool AttachScroll(EquipSlotType slot, int index, MagicScrollData scroll, PlayerScrolls store)
    {
        if (scroll == null || store == null || index < 0 || index >= ScrollSlotsPerEquipment) return false;
        if (GetEquipped(slot) == null || scrolls[(int)slot, index] != null) return false;
        if (!scroll.FitsSlot(slot) || HasScroll(slot, scroll)) return false;
        if (!store.Spend(scroll)) return false;

        scrolls[(int)slot, index] = scroll;
        OnEquipmentChanged?.Invoke();
        return true;
    }

    // 저장 파일에서 복원할 때만 사용 (가진 스크롤을 쓰지 않음)
    public void ClearScrollsForRestore() => Array.Clear(scrolls, 0, scrolls.Length);
    public void RestoreScroll(EquipSlotType slot, int index, MagicScrollData scroll) => scrolls[(int)slot, index] = scroll;
    public void NotifySaveRestored() => OnEquipmentChanged?.Invoke();
}
