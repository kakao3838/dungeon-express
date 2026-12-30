using UnityEngine;

public enum ScrollTarget { Weapon, Head, Body, Shoes, Bag }

// 마법 스크롤 한 종류의 데이터
[CreateAssetMenu(menuName = "Dungeon Express/Magic Scroll Data")]
public class MagicScrollData : ScriptableObject
{
    [Tooltip("고유 ID (저장/불러오기용). 한 번 정하면 바꾸지 마세요. 예: scroll_fire_resist")]
    public string scrollId;
    public string scrollName;    // 예: 화염저항 마법 스크롤
    public ScrollTarget target;  // 어느 장비(또는 가방)를 강화하는 스크롤인지
    public Sprite icon;          // 없어도 됨 (나중에 채움)
    [TextArea] public string description;
    [Tooltip("나중에 효과를 연결할 때 쓰는 식별자. 예: fire_resist")]
    public string effectId;

    // 효과 식별자 (effectId에 적는 값)
    public const string EffectFireResist = "fire_resist";

    // "화염저항 마법 스크롤" → "화염저항". 장비의 '마법 효과' 칸에 짧게 보여줄 이름
    public string EffectLabel => string.IsNullOrEmpty(scrollName)
        ? "" : scrollName.Replace("마법 스크롤", "").Replace("스크롤", "").Trim();

    // 이 스크롤을 붙일 수 있는 장비 부위인지 (가방 스크롤은 어느 장비에도 못 붙임)
    public bool FitsSlot(EquipSlotType slot)
    {
        switch (target)
        {
            case ScrollTarget.Weapon: return slot == EquipSlotType.Weapon;
            case ScrollTarget.Head: return slot == EquipSlotType.Head;
            case ScrollTarget.Body: return slot == EquipSlotType.Body;
            case ScrollTarget.Shoes: return slot == EquipSlotType.Shoes;
            default: return false;
        }
    }
}
