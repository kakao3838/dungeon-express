using UnityEditor;

// 테스트용 치트 메뉴. 켜 둔 값은 EditorPrefs에 저장돼서 다음 플레이에도 유지됨
public static class TestCheatsMenu
{
    const string InfiniteHpMenu = "Dungeon Express/테스트/HP 무한";

    [MenuItem(InfiniteHpMenu)]
    static void ToggleInfiniteHp()
    {
        bool on = !EditorPrefs.GetBool(PlayerHealth.InfiniteHpPrefKey, false);
        EditorPrefs.SetBool(PlayerHealth.InfiniteHpPrefKey, on);
        PlayerHealth.InfiniteHp = on; // 플레이 중이면 바로 적용
        UnityEngine.Debug.Log($"[테스트] HP 무한 {(on ? "켜짐" : "꺼짐")}");
    }

    [MenuItem(InfiniteHpMenu, true)]
    static bool ToggleInfiniteHpValidate()
    {
        Menu.SetChecked(InfiniteHpMenu, EditorPrefs.GetBool(PlayerHealth.InfiniteHpPrefKey, false));
        return true;
    }
}
