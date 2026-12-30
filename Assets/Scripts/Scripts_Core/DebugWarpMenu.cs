using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// 테스트용 맵 이동 창. F7로 열고 닫음.
// (WebGL 빌드의 기본 IMGUI 글꼴에는 한글이 없어서 창 글자는 영어로 둠)
// 에디터, Development Build, 또는 테스트 배포 심볼(TEST_INFINITE_HP)을 넣은 빌드에서만 동작하고 정식 빌드에는 들어가지 않음.
// - 위: 씬 이동 (사무실, 튜토리얼 던전, 정글 던전)
// - 아래: 지금 씬의 구간(MapArea) 목록. 누르면 그 구간의 맵 이동 도착 지점으로 순간이동
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TEST_INFINITE_HP
public class DebugWarpMenu : MonoBehaviour
{
    private static readonly string[] Scenes = { "TownScene", "DungeonScene", "JungleDungeonScene" };

    private bool open;
    private Vector2 scroll;
    private readonly List<KeyValuePair<string, Transform>> spots = new List<KeyValuePair<string, Transform>>();
    private bool holdingPause;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("DebugWarpMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<DebugWarpMenu>();
    }

    private void Awake() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDestroy() { SceneManager.sceneLoaded -= OnSceneLoaded; SetOpen(false); }
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SetOpen(false);

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f7Key.wasPressedThisFrame) SetOpen(!open);
    }

    private void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        if (open) CollectSpots();
        // 창이 떠 있는 동안 게임을 멈춰 둠 (클릭이 공격으로 나가지 않게)
        if (open && !holdingPause) { holdingPause = true; GamePause.Push(); }
        else if (!open && holdingPause) { holdingPause = false; GamePause.Pop(); }
    }

    // 구간마다 맵 이동 도착 지점 하나를 이동 위치로 씀 (도착 지점은 바닥 위에 있어 안전함)
    private void CollectSpots()
    {
        spots.Clear();
        var used = new HashSet<MapArea>();
        foreach (var point in FindObjectsByType<MapTransitionPoint>(FindObjectsSortMode.None))
        {
            MapArea area = point.MapArea;
            if (area == null || !used.Add(area)) continue;
            string label = string.IsNullOrEmpty(area.MapId) ? area.name : area.MapId;
            spots.Add(new KeyValuePair<string, Transform>(label, point.ArrivalPoint));
        }
        spots.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }

    private void OnGUI()
    {
        if (!open) return;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.height / 720f));
        GUILayout.BeginArea(new Rect(20, 20, 320, 640), "Test Warp (F7)", GUI.skin.window);

        GUILayout.Label("Scenes");
        foreach (var scene in Scenes)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) continue;
            if (GUILayout.Button(scene)) { SetOpen(false); SceneManager.LoadScene(scene); return; }
        }

        GUILayout.Space(8);
        GUILayout.Label("Main Quest 2 (test)");
        if (StoryManager.Instance != null && StoryManager.Instance.main2 != null)
        {
            if (GUILayout.Button("Skip to: talk to Boss -> get Main 2"))
            {
                StoryManager.Instance.DebugPrepareMain2(false);
                SetOpen(false);
                if (SceneManager.GetActiveScene().name != SaveFlowCoordinator.OfficeScene) SceneManager.LoadScene(SaveFlowCoordinator.OfficeScene);
                return;
            }
            if (GUILayout.Button("Start Main 2 + go to Luca"))
            {
                StoryManager.Instance.DebugPrepareMain2(true);
                SetOpen(false);
                StartCoroutine(GoToLuca());
                return;
            }
        }
        else GUILayout.Label("(open the office scene first)");

        GUILayout.Space(8);
        GUILayout.Label("Magic scroll (test)");
        if (FindFirstObjectByType<PlayerScrolls>() == null) GUILayout.Label("(open the office scene first)");
        else if (GUILayout.Button("Open PC equip upgrade (fire scroll in hand)"))
        {
            SetOpen(false);
            StartCoroutine(OpenScrollEnchant());
            return;
        }
        else if (GUILayout.Button("Open PC bag upgrade (+1000 gold)"))
        {
            SetOpen(false);
            StartCoroutine(OpenBagUpgrade());
            return;
        }

        GUILayout.Space(8);
        GUILayout.Label("Areas in " + SceneManager.GetActiveScene().name );
        scroll = GUILayout.BeginScrollView(scroll);
        if (spots.Count == 0) GUILayout.Label("(no areas)");
        foreach (var spot in spots)
        {
            if (spot.Value != null && GUILayout.Button(spot.Key)) { WarpTo(spot.Value.position); break; }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // 화염저항 스크롤을 가지고만 있고 장비에는 안 붙인 상태로 만든 뒤, 사무실 PC의 장비 강화 탭을 엶
    // (여러 번 눌러도 매번 같은 상태에서 시작하도록 붙어 있던 화염저항은 떼어 냄)
    private System.Collections.IEnumerator OpenScrollEnchant()
    {
        // 튜토리얼이나 메인 1-1 연출이 PC 화면과 겹치지 않게 먼저 끝난 상태로 만듦
        if (StoryManager.Instance != null) StoryManager.Instance.DebugPrepareMain2(false);
        if (SceneManager.GetActiveScene().name != SaveFlowCoordinator.OfficeScene)
            SceneManager.LoadScene(SaveFlowCoordinator.OfficeScene);

        PCBoardUI board = null;
        PlayerEquipment equipment = null;
        for (int i = 0; i < 300 && (board == null || equipment == null); i++) // 씬이 준비될 때까지 최대 약 5초
        {
            yield return null;
            board = FindFirstObjectByType<PCBoardUI>();
            equipment = FindFirstObjectByType<PlayerEquipment>();
        }
        var catalog = ScrollCatalog.Load();
        var fire = catalog != null ? catalog.FindById("scroll_fire_resist") : null;
        var scrollStore = equipment != null ? equipment.GetComponent<PlayerScrolls>() : null;
        if (board == null || scrollStore == null || fire == null || QuestManager.Instance == null)
        {
            Debug.LogWarning("[DebugWarpMenu] PC 화면이나 화염저항 스크롤을 찾지 못했어요.");
            yield break;
        }

        foreach (EquipSlotType slot in System.Enum.GetValues(typeof(EquipSlotType)))
            for (int i = 0; i < PlayerEquipment.ScrollSlotsPerEquipment; i++)
                if (equipment.GetScroll(slot, i) == fire) equipment.RestoreScroll(slot, i, null);
        equipment.NotifySaveRestored(); // 태블릿 장비 화면도 새로 그림
        if (scrollStore.GetCount(fire) == 0) scrollStore.Add(fire);

        QuestManager.Instance.SetFlag(QuestManager.FlagEquipmentUpgrade);
        if (!board.IsOpen) board.Open();
        board.ShowEquipTab();
        // 화염저항은 헬멧용이라, 헬멧을 골라서 목록에 바로 보이게 함
        var enchant = board.GetComponentInChildren<ScrollEnchantUI>();
        if (enchant != null) enchant.SelectGear(EquipSlotType.Head);
    }

    // 골드를 1000 주고 사무실 PC의 가방 강화 탭을 엶
    private System.Collections.IEnumerator OpenBagUpgrade()
    {
        if (StoryManager.Instance != null) StoryManager.Instance.DebugPrepareMain2(false);
        if (SceneManager.GetActiveScene().name != SaveFlowCoordinator.OfficeScene)
            SceneManager.LoadScene(SaveFlowCoordinator.OfficeScene);

        PCBoardUI board = null;
        PlayerWallet wallet = null;
        for (int i = 0; i < 300 && (board == null || wallet == null); i++) // 씬이 준비될 때까지 최대 약 5초
        {
            yield return null;
            board = FindFirstObjectByType<PCBoardUI>();
            wallet = FindFirstObjectByType<PlayerWallet>();
        }
        if (board == null || wallet == null || QuestManager.Instance == null)
        {
            Debug.LogWarning("[DebugWarpMenu] PC 화면이나 플레이어를 찾지 못했어요.");
            yield break;
        }
        wallet.AddGold(1000);
        QuestManager.Instance.SetFlag(QuestManager.FlagBagUpgrade);
        if (!board.IsOpen) board.Open();
        board.ShowBagTab();
    }

    // 정글 던전을 열고(이미 열려 있으면 그대로) 루카 옆으로 이동
    private System.Collections.IEnumerator GoToLuca()
    {
        const string jungle = "JungleDungeonScene";
        if (SceneManager.GetActiveScene().name != jungle)
        {
            SceneManager.LoadScene(jungle);
            yield return null;
        }
        for (int i = 0; i < 300; i++) // 씬과 플레이어가 준비될 때까지 최대 약 5초
        {
            yield return null;
            StoryInteractable luca = null;
            foreach (var story in FindObjectsByType<StoryInteractable>(FindObjectsSortMode.None))
                if (story.interactionId == StoryManager.IdLuca) { luca = story; break; }
            if (luca == null || FindFirstObjectByType<PlayerController>() == null) continue;
            WarpTo(luca.transform.position + new Vector3(-1.4f, 0.5f, 0f));
            yield break;
        }
        Debug.LogWarning("[DebugWarpMenu] 루카를 찾지 못했어요 (메인 2를 이미 끝냈으면 루카는 사라져 있어요).");
    }

    private void WarpTo(Vector3 position)
    {
        var player = PersistentPlayer.Instance != null
            ? PersistentPlayer.Instance.GetComponent<PlayerController>()
            : FindFirstObjectByType<PlayerController>();
        if (player == null) return;

        var body = player.GetComponent<Rigidbody2D>();
        player.transform.position = position;
        if (body != null) { body.position = position; body.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();

        // 도착한 구간으로 카메라 범위도 바꿈
        foreach (var area in MapArea.All)
            if (area.WorldBounds.Contains(new Vector3(position.x, position.y, area.WorldBounds.center.z))) { area.SetCurrent(); break; }
        CameraFollow.Instance?.SnapToTarget();
        SetOpen(false);
    }
}
#endif
