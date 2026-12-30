using System;
using System.Collections.Generic;
using UnityEngine;

// 게임에 있는 모든 마법 스크롤 목록 (Assets/Resources/ScrollCatalog.asset).
// 저장 파일에는 스크롤 ID만 적히므로, 새 스크롤을 만들면 꼭 이 목록에도 넣어야 불러올 수 있음
[CreateAssetMenu(menuName = "Dungeon Express/Scroll Catalog")]
public class ScrollCatalog : ScriptableObject
{
    public const string ResourcePath = "ScrollCatalog";
    public List<MagicScrollData> allScrolls = new List<MagicScrollData>();

    public static ScrollCatalog Load() => Resources.Load<ScrollCatalog>(ResourcePath);

    public MagicScrollData FindById(string scrollId)
    {
        if (string.IsNullOrEmpty(scrollId)) return null;
        foreach (var scroll in allScrolls)
            if (scroll != null && scroll.scrollId == scrollId) return scroll;
        return null;
    }

    // 저장할 때 사용. 목록에 없는 스크롤을 저장하면 다시 불러올 수 없으므로 미리 막음
    public string RequireId(MagicScrollData scroll)
    {
        if (scroll == null || string.IsNullOrWhiteSpace(scroll.scrollId) || FindById(scroll.scrollId) != scroll)
            throw new InvalidOperationException("ScrollCatalog에 등록되지 않은 스크롤입니다: " + (scroll != null ? scroll.name : "null"));
        return scroll.scrollId;
    }
}
