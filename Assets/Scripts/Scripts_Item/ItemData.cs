using UnityEngine;

public enum ItemType
{
    Normal,         // 기본 - 일반 배송 품목
    RocketDelivery, // 로켓배송 - 짧은 시간 내 배송 필요 (신선식품류)
    HeatSensitive,  // 고온x - 고온 환경 시 화재 위험에 취약 (양초류)
    WaterSensitive, // 수분x - 물에 젖으면 품질 저하 (편지류)
    Fragile         // 파손주의 - 충격 시 내용물 파손 위험 (유리병류)
}

[CreateAssetMenu(fileName = "NewItem", menuName = "Dungeon Express/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("기본 정보")]
    public string itemName;
    [Tooltip("고유 ID (저장/불러오기용). 한 번 정하면 바꾸지 마세요. 예: glass_bottle")]
    public string itemId;
    public ItemType itemType;

    [Header("품질 관련 (배달 방식에 따른 감점 산정 시 사용)")]
    [Tooltip("민감도")]
    public float sensitivity = 1f;

    [Header("표시용 (인벤토리 UI)")]
    public Sprite icon;
    [TextArea] public string description;
    [Range(0, 100)] public int quality;
    public bool isLocked;

    public enum Rarity { Common, Rare, Epic, Legendary }
    public Rarity rarity;

    // 의뢰 물품 카드 등 UI에 보여줄 특성 라벨 (기획서 워딩)
    public static string GetTraitLabel(ItemType type)
    {
        switch (type)
        {
            case ItemType.Normal: return "일반";
            case ItemType.RocketDelivery: return "빠른 배송";
            case ItemType.HeatSensitive: return "고온 주의";
            case ItemType.WaterSensitive: return "물 주의";
            case ItemType.Fragile: return "충격 주의";
            default: return "";
        }
    }

    // 특성 설명 (기획서 워딩)
    public static string GetTraitDescription(ItemType type)
    {
        switch (type)
        {
            case ItemType.RocketDelivery: return "제한 시간 내에 배송하지 않으면 품질 저하";
            case ItemType.HeatSensitive: return "고온 환경 및 화염 공격에 노출 시 품질 저하";
            case ItemType.WaterSensitive: return "물에 노출 시 품질 저하";
            case ItemType.Fragile: return "낙하 및 강한 충격 시 품질 저하";
            default: return "";
        }
    }
}
