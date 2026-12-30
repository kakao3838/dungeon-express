using UnityEngine;

// 가방 칸에 거는 강화 효과. 저장 파일에 번호로 적히므로 순서를 바꾸지 말고 뒤에만 추가하세요.
public enum BagSlotEffect
{
    Protect, // 품질 보호: 모든 상황
    Fire,    // 화염 저항
    Impact,  // 충격 저항 (낙하)
    Water    // 방수
}

// 가방 강화 규칙 (PC '가방 강화' 화면). 숫자를 바꾸고 싶으면 이 파일의 상수만 고치면 됩니다.
public static class BagUpgradeRules
{
    // 슬롯 확장
    public const int MaxSlots = 20;
    public const int SlotsPerExpand = 2;
    public const int ExpandCost = 100; // 기획 '돈 수치 조정': 기본 강화 한 번에 100

    // 슬롯 강화
    public const int EffectCount = 4;
    public const int PercentPerLevel = 10; // 한 번 강화할 때마다 줄어드는 품질 감소량(%)
    public const int MaxLevel = 5;
    public const int UpgradeCost = 100;

    public static int SlotsAfterExpand(int slots) => Mathf.Max(slots, Mathf.Min(MaxSlots, slots + SlotsPerExpand));

    // 이 효과가 해당 피해 원인에 적용되는지
    public static bool Applies(BagSlotEffect effect, DamageCause cause)
    {
        switch (effect)
        {
            case BagSlotEffect.Protect: return true;
            case BagSlotEffect.Fire: return cause == DamageCause.Fire;
            case BagSlotEffect.Impact: return cause == DamageCause.Fall;
            case BagSlotEffect.Water: return cause == DamageCause.Water;
            default: return false;
        }
    }

    public static string NameOf(BagSlotEffect effect)
    {
        switch (effect)
        {
            case BagSlotEffect.Protect: return "품질 보호";
            case BagSlotEffect.Fire: return "화염 저항";
            case BagSlotEffect.Impact: return "충격 저항";
            case BagSlotEffect.Water: return "방수";
            default: return "";
        }
    }

    public static string DescriptionOf(BagSlotEffect effect)
    {
        switch (effect)
        {
            case BagSlotEffect.Protect: return "모든 상황에서 받는 품질 감소를 줄여줍니다.";
            case BagSlotEffect.Fire: return "화염에 의한 품질 감소를 줄여줍니다.";
            case BagSlotEffect.Impact: return "낙하 충격에 의한 품질 감소를 줄여줍니다.";
            case BagSlotEffect.Water: return "물에 의한 품질 감소를 줄여줍니다.";
            default: return "";
        }
    }
}
