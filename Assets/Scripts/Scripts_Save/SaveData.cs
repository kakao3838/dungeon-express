using System;
using System.Collections.Generic;

// 저장 슬롯 하나의 전체 데이터
[Serializable]
public class SaveData
{
    public int version = 1;
    public string savedAtUtc;
    public float playTimeSeconds;
    // Slot summary. Chapter 0 means tutorial / before the main story.
    public int chapter;
    public string mainQuestId;
    public string mainQuestName;

    // Last activated respawn checkpoint. Empty values are allowed for older saves.
    public string checkpointSceneName;
    public string checkpointId;

    // PlayerWallet.Gold
    public int gold;

    // Inventory
    public int maxSlots = 2;
    public float qualityLossMultiplier = 1f;

    // 가방 칸 강화 (강화한 것만). 이전 버전 저장 파일에는 없어서 빈 목록으로 읽힘
    public List<SavedBagUpgrade> bagUpgrades = new List<SavedBagUpgrade>();

    // 목록 순서가 가방 칸 순서. 한 항목은 아이템 한 개.
    public List<SavedItem> items = new List<SavedItem>();

    // Inventory.LostItems
    public List<SavedItem> lostItems = new List<SavedItem>();

    // PlayerEquipment
    public List<SavedEquipment> equipped = new List<SavedEquipment>();

    // PlayerScrolls (가진 스크롤, 이미 연 보물상자). 이전 버전 저장 파일에는 없어서 빈 목록으로 읽힘
    public List<SavedScroll> scrolls = new List<SavedScroll>();
    public List<string> openedChestIds = new List<string>();

    // PlayerEquipment (장비에 붙인 스크롤)
    public List<SavedAttachedScroll> attachedScrolls = new List<SavedAttachedScroll>();

    // QuestManager
    // 진행 목록 순서를 유지해야 마지막 의뢰가 추적 대상으로 복원됨.
    public List<string> activeQuestIds = new List<string>();
    public List<string> completedQuestIds = new List<string>();
    public List<string> pinnedQuestIds = new List<string>();
    public List<string> flags = new List<string>();

    // QuestManager가 보관하는 의뢰별 납품 품질 기록
    public List<SavedQuestDelivery> deliveredQualities = new List<SavedQuestDelivery>();

    // TutorialManager의 세션 내 상태
    public bool tutorialCompleted;
    public bool dungeonGuideShown;
}

// 가방 아이템과 분실물에 공통으로 사용
[Serializable]
public class SavedItem
{
    // ItemData.itemId
    public string itemId;

    // 가방: Inventory.GetQuality(index)
    // 분실물: LostItem.quality
    public int quality = 100;
}

// 가방 칸 하나에 건 강화 효과 하나
[Serializable]
public class SavedBagUpgrade
{
    public int slot; // 가방 칸 번호 (0부터)
    public BagSlotEffect effect;
    public int level;
}

// 장착 중인 장비
[Serializable]
public class SavedEquipment
{
    // EquipmentData에는 아직 없는 필드.
    public string equipmentId;

    public EquipSlotType slotType;
    public UpgradeGrade grade;
    public string magicEffect;
}

// 가진 마법 스크롤 한 종류
[Serializable]
public class SavedScroll
{
    public string scrollId; // MagicScrollData.scrollId
    public int count;
}

// 장비에 붙인 마법 스크롤 하나
[Serializable]
public class SavedAttachedScroll
{
    public EquipSlotType slotType;
    public int index; // 마법 슬롯 번호 (0부터)
    public string scrollId;
}

// 의뢰별 납품 물품의 평균 품질
[Serializable]
public class SavedQuestDelivery
{
    public string questId;

    // QuestData.requiredItems 순서와 같음
    public int[] qualities = new int[0];
}
