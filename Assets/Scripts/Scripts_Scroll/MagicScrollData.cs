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
}