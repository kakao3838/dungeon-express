using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "Dungeon Express/Pickup Notice Settings")]
public class PickupNoticeSettings : ScriptableObject
{
    [Tooltip("한글이 나오는 글꼴 (예: MalgunGothic SDF)")]
    public TMP_FontAsset font;
    public float fontSize = 30f;
    public float showSeconds = 2.5f; // 보이는 시간
    public float fadeSeconds = 0.4f; // 사라지는 데 걸리는 시간
    public int maxLines = 5;         // 한꺼번에 보이는 최대 줄 수
}