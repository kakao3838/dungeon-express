using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public static class InteractionInput
{
    private const Key InteractionKey = Key.F;
    public static bool Pressed => Keyboard.current != null && Keyboard.current[InteractionKey].wasPressedThisFrame;

    public static bool CanUseDoor =>
        !SaveSlotWindow.BlocksGameplayInput && !GamePause.IsPaused &&
        !MenuManager.IsMenuOpen && !TutorialManager.InputLocked &&
        (NPCDialogueMenu.Instance == null || !NPCDialogueMenu.Instance.IsOpen);

    // 레온 등 씬에 만들어 둔 F 안내와 같은 모양 (흰 상자 + 굵은 "F")
    public static GameObject CreatePrompt(Transform parent)
    {
        var root = new GameObject("Prompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        root.transform.SetParent(parent, false);
        var rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(90f, 90f);
        // 부모(예: 크기 0.15인 NPC 프리팹)의 배율을 상쇄해서 어떤 NPC에서든 같은 크기로 보이게 함
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(parent.lossyScale.x));
        rect.localScale = new Vector3(0.01f / parentScale, 0.01f / Mathf.Max(0.0001f, Mathf.Abs(parent.lossyScale.y)), 1f);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        root.GetComponent<Image>().raycastTarget = false;
        var outline = root.GetComponent<Outline>();
        outline.effectColor = new Color(0.1f, 0.1f, 0.1f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        var labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(root.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        var label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = InteractionKey.ToString();
        label.fontSize = 56f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        label.raycastTarget = false;

        root.SetActive(false);
        return root;
    }
}
