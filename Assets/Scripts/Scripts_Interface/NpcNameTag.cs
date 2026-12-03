using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// NPC 발밑에 이름을 띄움. 진행 중인 의뢰를 받을 NPC(의뢰인)는 노란색 + "의뢰인" 표시.
// 씬이 열릴 때 사장(QuestGiverTrigger), 납품 NPC(NPCDialogueBox), 레온(StoryInteractable "leon")에 자동으로 붙음.
// 다른 NPC에 이름을 띄우려면 이 컴포넌트를 직접 붙이고 Display Name을 적으면 됨.
public class NpcNameTag : MonoBehaviour
{
    public string displayName;
    [Tooltip("그림 맨 아래(발)에서 이만큼 아래에 이름을 띄움")]
    public float gapBelowFeet = 0.25f;
    public float fontSize = 2.2f;

    private static readonly Color NormalColor = new Color(1f, 1f, 1f, 0.95f);
    private static readonly Color ClientColor = new Color(1f, 0.85f, 0.2f, 1f);

    private TextMeshPro label;
    private QuestTurnInTrigger turnIn;
    private float nextCheck;
    private int shownState = -1; // -1 아직 안 그림, 0 일반, 1 의뢰인

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToSceneNpcs();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToSceneNpcs();

    private static void AttachToSceneNpcs()
    {
        foreach (var giver in FindObjectsByType<QuestGiverTrigger>(FindObjectsSortMode.None))
            Attach(giver.gameObject, giver.npcName);
        foreach (var box in FindObjectsByType<NPCDialogueBox>(FindObjectsSortMode.None))
            Attach(box.gameObject, box.npcName);
        foreach (var story in FindObjectsByType<StoryInteractable>(FindObjectsSortMode.None))
            if (story.interactionId == "leon") Attach(story.gameObject, "레온");
    }

    private static void Attach(GameObject npc, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || npc.GetComponent<NpcNameTag>() != null) return;
        npc.AddComponent<NpcNameTag>().displayName = name;
    }

    private void Start()
    {
        turnIn = GetComponent<QuestTurnInTrigger>();

        var go = new GameObject("NameTag");
        go.transform.SetParent(transform, false);
        label = go.AddComponent<TextMeshPro>();
        label.text = displayName;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(30, 30, 30, 255);
        label.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
        label.GetComponent<MeshRenderer>().sortingOrder = 30;
        Place();
        Refresh();
    }

    // 그림(SpriteRenderer) 맨 아래 바로 밑, 가로는 그림 가운데. NPC 크기 배율과 상관없이 같은 크기로 보이게 함
    private void Place()
    {
        Bounds? art = null;
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr.sprite == null) continue;
            if (art == null) art = sr.bounds;
            else { var b = art.Value; b.Encapsulate(sr.bounds); art = b; }
        }
        Vector3 anchor = art.HasValue
            ? new Vector3(art.Value.center.x, art.Value.min.y - gapBelowFeet, 0f)
            : transform.position + Vector3.down * gapBelowFeet;

        // 사무실처럼 화면 아래 끝이 발 바로 밑인 구간에서는 이름이 잘리지 않게 구간 안으로 올림
        foreach (var area in MapArea.All)
        {
            Bounds b = area.WorldBounds;
            if (anchor.x < b.min.x || anchor.x > b.max.x || transform.position.y < b.min.y || transform.position.y > b.max.y) continue;
            anchor.y = Mathf.Max(anchor.y, b.min.y + fontSize * 0.1f);
            break;
        }
        label.transform.position = anchor;
        // 부모 배율을 상쇄 (좌우 반전된 NPC여도 글자가 뒤집히지 않게 부호까지 맞춤)
        Vector3 scale = transform.lossyScale;
        label.transform.localScale = new Vector3(
            1f / (Mathf.Abs(scale.x) < 0.0001f ? 1f : scale.x),
            1f / (Mathf.Abs(scale.y) < 0.0001f ? 1f : scale.y), 1f);
    }

    private void Update()
    {
        if (label == null || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;
        Refresh();
    }

    private void Refresh()
    {
        bool isClient = turnIn != null && turnIn.questToComplete != null &&
            QuestManager.Instance != null && QuestManager.Instance.IsQuestActive(turnIn.questToComplete);
        int state = isClient ? 1 : 0;
        if (state == shownState) return;

        shownState = state;
        label.text = isClient ? displayName + "  <size=75%>의뢰인</size>" : displayName;
        label.color = isClient ? ClientColor : NormalColor;
    }
}
