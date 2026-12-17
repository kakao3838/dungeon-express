using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Saves the existing PC board canvas as a prefab, then places that prefab in TownScene
/// and connects it to OfficePC and TutorialManager. The prefab is the source of truth
/// for the UI layout; this builder never reconstructs the UI hierarchy.
/// </summary>
public static class PCBoardBuilder
{
    private const string PrefabPath = "Assets/Prefab/PC/PCBoardCanvas.prefab";

    [MenuItem("Dungeon Express/Save PC Board as Prefab")]
    public static void SaveCurrentCanvasAsPrefab()
    {
        if (!IsTownSceneActive()) return;

        PCBoardUI board = FindSceneBoard();
        if (board == null)
        {
            EditorUtility.DisplayDialog(
                "PC Board prefab",
                "TownScene에서 PCBoardCanvas를 찾을 수 없습니다.",
                "확인");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<PCBoardUI>(PrefabPath) != null)
        {
            EditorUtility.DisplayDialog(
                "PC Board prefab",
                "프리팹이 이미 있습니다. 기존 프리팹을 덮어쓰지 않았습니다.\n" + PrefabPath,
                "확인");
            return;
        }

        SaveSceneCanvasAsPrefab(board);
        LinkBoard(board);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Debug.Log("[PCBoardBuilder] Existing PCBoardCanvas saved as " + PrefabPath);
    }

    [MenuItem("Dungeon Express/Build PC Board")]
    public static void Build()
    {
        if (!IsTownSceneActive()) return;

        BuildAndLink();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    /// <summary>
    /// Uses the saved prefab. On first use, saves the existing scene canvas as the
    /// prefab and connects that same object, preserving its current UI and references.
    /// </summary>
    public static void BuildAndLink()
    {
        PCBoardUI prefab = AssetDatabase.LoadAssetAtPath<PCBoardUI>(PrefabPath);
        PCBoardUI board = FindSceneBoard();

        if (prefab == null)
        {
            if (board == null)
            {
                throw new System.InvalidOperationException(
                    "PCBoardCanvas prefab is missing and no scene canvas is available to save. " +
                    "Restore PCBoardCanvas in TownScene, then run 'Save PC Board as Prefab'.");
            }

            SaveSceneCanvasAsPrefab(board);
            prefab = AssetDatabase.LoadAssetAtPath<PCBoardUI>(PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("Could not create PC board prefab at " + PrefabPath);

            board = FindSceneBoard();
        }

        if (board == null)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(
                prefab.gameObject,
                EditorSceneManager.GetActiveScene()) as GameObject;
            if (instance == null)
                throw new System.InvalidOperationException("Could not instantiate PC board prefab at " + PrefabPath);

            board = instance.GetComponent<PCBoardUI>();
        }
        else if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(board.gameObject) != PrefabPath)
        {
            throw new System.InvalidOperationException(
                "A PCBoardCanvas scene object already exists but is not an instance of " + PrefabPath +
                ". It was left untouched. Replace that object with the prefab in TownScene, then retry.");
        }

        LinkBoard(board);
    }

    private static bool IsTownSceneActive()
    {
        if (EditorSceneManager.GetActiveScene().name == "TownScene") return true;

        EditorUtility.DisplayDialog(
            "PC Board prefab",
            "TownScene을 연 뒤 실행해 주세요.",
            "확인");
        return false;
    }

    private static PCBoardUI FindSceneBoard()
    {
        PCBoardUI[] boards = Object.FindObjectsByType<PCBoardUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (PCBoardUI candidate in boards)
        {
            if (candidate.gameObject.name == "PCBoardCanvas") return candidate;
        }

        return null;
    }

    private static void SaveSceneCanvasAsPrefab(PCBoardUI board)
    {
        string folder = Path.GetDirectoryName(PrefabPath);
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAssetAndConnect(
            board.gameObject,
            PrefabPath,
            InteractionMode.UserAction);

        if (saved == null)
            throw new System.InvalidOperationException("Could not save PC board prefab at " + PrefabPath);
    }

    private static void LinkBoard(PCBoardUI board)
    {
        if (board == null) throw new System.ArgumentNullException(nameof(board));

        foreach (OfficePC pc in Object.FindObjectsByType<OfficePC>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            pc.board = board;
            EditorUtility.SetDirty(pc);
        }

        foreach (TutorialManager manager in Object.FindObjectsByType<TutorialManager>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            manager.pcBoard = board;
            EditorUtility.SetDirty(manager);
        }

        EditorUtility.SetDirty(board);
    }
}
