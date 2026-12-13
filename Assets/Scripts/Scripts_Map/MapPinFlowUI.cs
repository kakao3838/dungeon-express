using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MapPinFlowUI : MonoBehaviour
{
    public MapPanelController mapController;
    public GameObject selectionPanel;
    public GameObject placementPanel;
    public Image placementPinPreview;
    public Sprite placementCursorSprite;
    public Image playerMarker;
    public Transform placedPinsLayer;
    public GameObject directionPad;
    public Button removePinsButton;
    public TMP_Text removePinsButtonLabel;
    public Sprite[] pinSprites;
    public TMP_Text placementHint;

    [Header("Cursor movement")]
    public float keyboardMoveSpeed = 520f;
    public float pinClickRadius = 48f;

    private enum FlowState
    {
        Idle,
        SelectingPinType,
        AddingPin,
        DeletingPin
    }

    private readonly List<GameObject> renderedPins = new List<GameObject>();
    private readonly Dictionary<MapPinMarker, Image> pinImages = new Dictionary<MapPinMarker, Image>();
    private FlowState state;
    private int selectedPinType = -1;
    private int highlightedPinTypeIndex;
    private bool keyboardConfirmingPinType;
    private MapPinMarker selectedPinToDelete;
    private Button runtimeDeleteButton;
    private TMP_Text runtimeDeleteButtonLabel;
    private Button runtimeConfirmButton;
    private TMP_Text runtimeConfirmButtonLabel;
    private int cursorStartFrame;

    private RectTransform MapContent => mapController != null && mapController.viewer != null
        ? mapController.viewer.content : null;
    private RectTransform MapViewport => mapController != null && mapController.viewer != null
        ? mapController.viewer.viewport : null;
    private string CurrentMapId => mapController != null ? mapController.CurrentMapId : string.Empty;
    private bool IsCursorActive => placementPinPreview != null && placementPinPreview.gameObject.activeSelf;
    public bool HasActiveInteraction => state != FlowState.Idle;

    void OnEnable()
    {
        state = FlowState.Idle;
        selectedPinType = -1;
        selectedPinToDelete = null;
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (directionPad != null) directionPad.SetActive(false);
        if (playerMarker != null) playerMarker.gameObject.SetActive(false);
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
        RefreshMapMarkers();
    }

    void OnDisable()
    {
        selectedPinToDelete = null;
        UpdateDeleteHighlight();
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && state == FlowState.SelectingPinType)
        {
            if (keyboard.aKey.wasPressedThisFrame) MovePinTypeSelection(-1);
            if (keyboard.dKey.wasPressedThisFrame) MovePinTypeSelection(1);
            if (keyboard.fKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                ConfirmSelectedPinType();
        }
        else if (keyboard != null && (state == FlowState.AddingPin || state == FlowState.DeletingPin))
        {
            Vector2 direction = Vector2.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
            if (direction.sqrMagnitude > 1f) direction.Normalize();
            if (direction != Vector2.zero)
                MoveCursor(direction * keyboardMoveSpeed * Time.unscaledDeltaTime / Mathf.Max(1f, MapContent != null ? MapContent.localScale.x : 1f));

            if (keyboard.fKey.wasPressedThisFrame && Time.frameCount != cursorStartFrame) ConfirmCurrentAction();
        }


        if (playerMarker != null && mapController != null)
            playerMarker.gameObject.SetActive(mapController.IsInDetail);
    }

    void LateUpdate()
    {
        if (IsCursorActive && MapContent != null && MapViewport != null)
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame &&
                Time.frameCount != cursorStartFrame && !mapController.viewer.PointerDragging)
                TryMoveCursorToPointer(mouse.position.ReadValue());
            var cursor = placementPinPreview.rectTransform;
            // Keep the original visual size even when the map is zoomed.
            float zoom = Mathf.Max(0.01f, MapContent.localScale.x);
            cursor.localScale = new Vector3(1f / zoom, 1f / zoom, 1f);
            if (!IsValidMapPosition(cursor.anchoredPosition))
                cursor.anchoredPosition = ClosestValidPosition(cursor.anchoredPosition);
            if (state == FlowState.DeletingPin) selectedPinToDelete = FindPinAtCursor();
        }
        UpdateDeleteHighlight();
    }

    private void UpdateDeleteHighlight()
    {
        foreach (var pair in pinImages)
        {
            if (pair.Value == null) continue;
            bool targeted = state == FlowState.DeletingPin && pair.Key == selectedPinToDelete;
            float pulse = targeted ? (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.5f : 0f;
            pair.Value.rectTransform.localScale = Vector3.one * (targeted ? 1.12f + pulse * 0.16f : 1f);
            pair.Value.color = targeted ? Color.Lerp(new Color(1f, 0.48f, 0.38f), new Color(1f, 0.85f, 0.45f), pulse) : Color.white;
            var outline = pair.Value.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = targeted;
                outline.effectColor = new Color(1f, 0.35f, 0.12f, 0.8f + pulse * 0.2f);
            }
        }
    }

    public void OpenSelection()
    {
        if (mapController == null || !mapController.IsInDetail) return;
        state = FlowState.SelectingPinType;
        selectedPinType = -1;
        highlightedPinTypeIndex = 0;
        selectedPinToDelete = null;
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (selectionPanel != null) selectionPanel.SetActive(true);
        if (directionPad != null) directionPad.SetActive(false);
        if (mapController.viewer != null) mapController.viewer.keyPanEnabled = false;
        FocusPinTypeButton();
        UpdateActionButtons();
    }

    public void CloseSelection()
    {
        if (selectionPanel != null) selectionPanel.SetActive(false);
        ResetPinTypeSelectionVisuals();
        if (state == FlowState.SelectingPinType) state = FlowState.Idle;
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
        UpdateActionButtons();
    }

    public void SelectPin(int index)
    {
        // Pin types are chosen with A/D and confirmed by F, Enter, or Space.
        // This public method remains on the existing button events, but ignores mouse clicks.
        if (!keyboardConfirmingPinType || state != FlowState.SelectingPinType) return;
        StartPinPlacement(highlightedPinTypeIndex);
    }

    private void StartPinPlacement(int index)
    {
        if (pinSprites == null || index < 0 || index >= pinSprites.Length || pinSprites[index] == null)
            return;
        if (mapController == null || !mapController.IsInDetail) return;

        selectedPinType = index;
        selectedPinToDelete = null;
        state = FlowState.AddingPin;
        ResetPinTypeSelectionVisuals();
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (directionPad != null) directionPad.SetActive(false);
        PlaceCursorInMap();
        if (mapController.viewer != null) mapController.viewer.keyPanEnabled = false;
        if (placementHint != null)
            placementHint.text = "\u002B \uBAA8\uC591\uC744 WASD\uB85C \uC774\uB3D9\uD558\uAC70\uB098 \uC9C0\uB3C4\uC5D0\uC11C \uC6D0\uD558\uB294 \uC704\uCE58\uB97C \uD074\uB9AD\uD558\uC138\uC694. F \uB610\uB294 \uD655\uC778 \uBC84\uD2BC\uC73C\uB85C \uD540\uC744 \uCD94\uAC00\uD569\uB2C8\uB2E4.";
        UpdateActionButtons();
    }

    private void MovePinTypeSelection(int direction)
    {
        int count = pinSprites != null ? pinSprites.Length : 0;
        if (count == 0) return;
        highlightedPinTypeIndex = (highlightedPinTypeIndex + direction + count) % count;
        FocusPinTypeButton();
    }

    private void ConfirmSelectedPinType()
    {
        keyboardConfirmingPinType = true;
        SelectPin(highlightedPinTypeIndex);
        keyboardConfirmingPinType = false;
    }

    private void FocusPinTypeButton()
    {
        if (selectionPanel == null || EventSystem.current == null) return;
        Button[] buttons = selectionPanel.GetComponentsInChildren<Button>(true);
        string targetName = "PinType_" + highlightedPinTypeIndex;
        foreach (Button button in buttons)
        {
            if (button == null || !button.gameObject.name.StartsWith("PinType_")) continue;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            bool isSelected = button.gameObject.name == targetName;
            button.transform.localScale = isSelected ? Vector3.one * 1.1f : Vector3.one;
            if (isSelected && button.interactable)
            {
                EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }
    }

    private void ResetPinTypeSelectionVisuals()
    {
        if (selectionPanel == null) return;
        foreach (Button button in selectionPanel.GetComponentsInChildren<Button>(true))
            if (button != null && button.gameObject.name.StartsWith("PinType_"))
                button.transform.localScale = Vector3.one;
    }

    public void BeginDeleteMode()
    {
        if (mapController == null || !mapController.IsInDetail) return;
        selectedPinType = -1;
        selectedPinToDelete = null;
        state = FlowState.DeletingPin;
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (directionPad != null) directionPad.SetActive(false);
        PlaceCursorInMap();
        selectedPinToDelete = FindPinAtCursor();
        if (mapController.viewer != null) mapController.viewer.keyPanEnabled = false;
        if (placementHint != null)
            placementHint.text = "\uC0AD\uC81C\uD560 \uD540 \uC704\uB85C \u002B\uB97C \uC774\uB3D9\uD558\uAC70\uB098 \uD540\uC744 \uD074\uB9AD\uD558\uC138\uC694. F \uB610\uB294 \uD655\uC778 \uBC84\uD2BC\uC73C\uB85C \uC0AD\uC81C\uD569\uB2C8\uB2E4.";
        UpdateActionButtons();
    }

    public void CancelPlacement()
    {
        CancelCurrentInteraction();
    }

    public void CancelCurrentInteraction()
    {
        state = FlowState.Idle;
        selectedPinType = -1;
        selectedPinToDelete = null;
        ResetPinTypeSelectionVisuals();
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
        UpdateActionButtons();
    }

    public void ResetForOverview()
    {
        CancelCurrentInteraction();
        if (directionPad != null) directionPad.SetActive(false);
    }

    public void ResetForDetail()
    {
        CancelCurrentInteraction();
        if (directionPad != null) directionPad.SetActive(false);
    }

    public void ToggleRemoveMode()
    {
        if (state == FlowState.DeletingPin) CancelCurrentInteraction();
        else BeginDeleteMode();
    }

    public void ConfirmPlacement()
    {
        if (state == FlowState.SelectingPinType) ConfirmSelectedPinType();
        else ConfirmCurrentAction();
    }

    public void NudgeUp() => MoveCursor(Vector2.up * keyboardMoveSpeed * 0.12f);
    public void NudgeDown() => MoveCursor(Vector2.down * keyboardMoveSpeed * 0.12f);
    public void NudgeLeft() => MoveCursor(Vector2.left * keyboardMoveSpeed * 0.12f);
    public void NudgeRight() => MoveCursor(Vector2.right * keyboardMoveSpeed * 0.12f);

    public void RefreshMapMarkers()
    {
        ClearRenderedPins();
        if (selectedPinToDelete != null && selectedPinToDelete.mapId != CurrentMapId)
        {
            selectedPinToDelete = null;
            if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        }

        if (placedPinsLayer == null || MapContent == null || string.IsNullOrEmpty(CurrentMapId))
        {
            UpdateActionButtons();
            return;
        }

        foreach (MapPinMarker pin in MapPinStore.Pins)
        {
            if (pin == null || pin.mapId != CurrentMapId || pin.pinType < 0 ||
                pinSprites == null || pin.pinType >= pinSprites.Length || pinSprites[pin.pinType] == null)
                continue;

            var pinObject = new GameObject("SavedPin_" + pin.pinType,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            pinObject.transform.SetParent(placedPinsLayer, false);
            var rect = pinObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(44f, 60f);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = NormalizedToMapPosition(new Vector2(pin.x, pin.y));

            var image = pinObject.GetComponent<Image>();
            image.sprite = pinSprites[pin.pinType];
            image.preserveAspect = true;
            image.raycastTarget = true;
            var button = pinObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => HandlePinClicked(pin));
            button.transition = Selectable.Transition.None;
            var outline = pinObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;
            pinImages.Add(pin, image);
            renderedPins.Add(pinObject);
        }

        UpdateActionButtons();
    }

    private void PlaceCursorInMap()
    {
        if (placementPinPreview == null || MapContent == null || MapViewport == null || placedPinsLayer == null)
            return;

        RectTransform cursor = placementPinPreview.rectTransform;
        cursor.SetParent(placedPinsLayer, false);
        cursor.SetAsLastSibling();
        cursor.pivot = new Vector2(0.5f, 0.5f);
        cursorStartFrame = Time.frameCount;
        placementPinPreview.maskable = false;
        cursor.anchorMin = cursor.anchorMax = new Vector2(0.5f, 0.5f);
        cursor.anchoredPosition = ClosestValidPosition(MapContent.InverseTransformPoint(MapViewport.TransformPoint(MapViewport.rect.center)));
        if (placementCursorSprite != null) placementPinPreview.sprite = placementCursorSprite;
        placementPinPreview.enabled = true;
        cursor.localScale = Vector3.one;
        placementPinPreview.preserveAspect = true;
        placementPinPreview.raycastTarget = false;
        placementPinPreview.gameObject.SetActive(true);
    }

    private void MoveCursor(Vector2 offset)
    {
        if (!IsCursorActive || MapContent == null) return;
        var cursor = placementPinPreview.rectTransform;
        Vector2 current = cursor.anchoredPosition;
        int steps = Mathf.Max(1, Mathf.CeilToInt(offset.magnitude / 0.5f));
        for (int i = 0; i < steps; i++)
        {
        current = cursor.anchoredPosition;
        Vector2 next = ClampMapPosition(current + offset / steps);
        if (IsValidMapPosition(next)) cursor.anchoredPosition = next;
        else if (IsValidMapPosition(new Vector2(next.x, current.y))) cursor.anchoredPosition = new Vector2(next.x, current.y);
        else if (IsValidMapPosition(new Vector2(current.x, next.y))) cursor.anchoredPosition = new Vector2(current.x, next.y);
        }
        mapController.viewer.KeepPointVisible(cursor.position);
        if (state == FlowState.DeletingPin) selectedPinToDelete = FindPinAtCursor();
        UpdateActionButtons();
    }

    private void TryMoveCursorToPointer(Vector2 screenPosition)
    {
        if (MapContent == null || MapViewport == null || placedPinsLayer == null ||
            !RectTransformUtility.RectangleContainsScreenPoint(MapViewport, screenPosition, null)) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                MapContent, screenPosition, null, out Vector2 mapPosition)) return;

        if (IsOverActionButton(screenPosition) || !IsValidMapPosition(mapPosition)) return;
        placementPinPreview.rectTransform.anchoredPosition = mapPosition;
        if (state == FlowState.DeletingPin) selectedPinToDelete = FindPinAtCursor();
        UpdateActionButtons();
    }

    private void HandlePinClicked(MapPinMarker pin)
    {
        if (state != FlowState.DeletingPin || pin == null || mapController.viewer.PointerDragging) return;
        Vector2 target = NormalizedToMapPosition(new Vector2(pin.x, pin.y));
        if (!IsValidMapPosition(target)) return;
        selectedPinToDelete = pin;
        placementPinPreview.rectTransform.anchoredPosition = target;
        UpdateActionButtons();
    }

    private void ConfirmCurrentAction()
    {
        if (state == FlowState.AddingPin)
        {
            if (selectedPinType < 0 || string.IsNullOrWhiteSpace(CurrentMapId) ||
                !IsCursorActive || MapContent == null) return;
            Vector2 position = placementPinPreview.rectTransform.anchoredPosition;
            if (!IsValidMapPosition(position)) return;
            Vector2 normalized = MapPositionToNormalized(position);
            MapPinStore.Add(CurrentMapId, selectedPinType, normalized);
            CancelCurrentInteraction();
            RefreshMapMarkers();
        }
        else if (state == FlowState.DeletingPin)
        {
            RemovePinAtCursor();
        }
    }

    private void RemovePinAtCursor()
    {
        MapPinMarker pin = FindPinAtCursor();
        if (pin == null) return;
        MapPinStore.Remove(pin);
        selectedPinToDelete = null;
        CancelCurrentInteraction();
        RefreshMapMarkers();
    }

    private MapPinMarker FindPinAtCursor()
    {
        if (!IsCursorActive || MapContent == null || !IsValidMapPosition(placementPinPreview.rectTransform.anchoredPosition)) return null;
        Vector2 cursorScreen = RectTransformUtility.WorldToScreenPoint(
            null, placementPinPreview.rectTransform.position);
        MapPinMarker closest = null;
        float closestDistance = pinClickRadius;

        foreach (MapPinMarker pin in MapPinStore.Pins)
        {
            if (pin == null || pin.mapId != CurrentMapId || !pinImages.ContainsKey(pin)) continue;
            Vector2 pinScreen = RectTransformUtility.WorldToScreenPoint(
                null, MapContent.TransformPoint(NormalizedToMapPosition(new Vector2(pin.x, pin.y))));
            float distance = Vector2.Distance(cursorScreen, pinScreen);
            if (distance <= closestDistance)
            {
                closestDistance = distance;
                closest = pin;
            }
        }
        return closest;
    }

    private void UpdateActionButtons()
    {
        EnsureRuntimeButtons();
        bool detail = mapController != null && mapController.IsInDetail;
        bool idle = detail && state == FlowState.Idle;
        bool adding = detail && state == FlowState.AddingPin;
        bool deleting = detail && state == FlowState.DeletingPin;

        if (mapController != null)
        {
            if (mapController.pinAddButton != null)
                mapController.pinAddButton.SetActive(idle);
            if (mapController.shrinkButton != null)
                mapController.shrinkButton.SetActive(idle);
        }

        if (runtimeDeleteButton != null)
        {
            runtimeDeleteButton.gameObject.SetActive(idle);
            SetButtonLabel(runtimeDeleteButtonLabel,
                deleting ? "\uD655\uC778" : "\uD540 \uC0AD\uC81C");
        }
        if (runtimeConfirmButton != null)
        {
            runtimeConfirmButton.gameObject.SetActive(adding || deleting || (detail && state == FlowState.SelectingPinType));
            SetButtonLabel(runtimeConfirmButtonLabel, "\uD655\uC778");
            runtimeConfirmButton.transform.SetAsLastSibling();
        }
        Transform cancel = selectionPanel != null ? FindChildRecursive(selectionPanel.transform, "CancelSelectionButton") : null;
        if (cancel != null) cancel.gameObject.SetActive(false);

        if (placementPanel != null) placementPanel.SetActive(false);
        if (directionPad != null) directionPad.SetActive(false);
    }

    private void EnsureRuntimeButtons()
    {
        if (mapController == null || mapController.pinAddButton == null || mapController.shrinkButton == null)
            return;

        if (runtimeDeleteButton == null)
        {
            runtimeDeleteButton = CreateRuntimeButton("PinDeleteButton_Runtime", "\uD540 \uC0AD\uC81C",
                HandleDeleteButtonClick, Midpoint(mapController.pinAddButton, mapController.shrinkButton),
                mapController.shrinkButton.transform.GetSiblingIndex());
            runtimeDeleteButtonLabel = runtimeDeleteButton != null
                ? runtimeDeleteButton.GetComponentInChildren<TMP_Text>(true) : null;
        }

        if (runtimeConfirmButton == null)
        {
            runtimeConfirmButton = CreateRuntimeButton("PinConfirmButton_Runtime", "\uD655\uC778",
                ConfirmPlacement, GetPosition(mapController.shrinkButton),
                mapController.pinAddButton.transform.GetSiblingIndex());
            runtimeConfirmButtonLabel = runtimeConfirmButton != null
                ? runtimeConfirmButton.GetComponentInChildren<TMP_Text>(true) : null;
        }

    }

    private void HandleDeleteButtonClick()
    {
        if (state == FlowState.Idle) BeginDeleteMode();
    }

    private Button CreateRuntimeButton(string objectName, string label, UnityAction action,
        Vector2 anchoredPosition, int siblingIndex, GameObject template = null, Transform targetParent = null)
    {
        GameObject source = template != null ? template : mapController.pinAddButton;
        Transform parent = targetParent != null ? targetParent : mapController.pinAddButton.transform.parent;
        if (source == null || parent == null) return null;
        GameObject clone = Instantiate(source, parent, false);
        clone.name = objectName;
        clone.SetActive(false);

        Button visualButton = clone.GetComponent<Button>();
        if (visualButton != null) visualButton.enabled = false;
        var eventTrigger = clone.GetComponent<EventTrigger>();
        if (eventTrigger == null) eventTrigger = clone.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener(_ => action.Invoke());
        eventTrigger.triggers.Add(entry);

        var labelText = clone.GetComponentInChildren<TMP_Text>(true);
        SetButtonLabel(labelText, label);
        var rect = clone.GetComponent<RectTransform>();
        if (rect != null) rect.anchoredPosition = anchoredPosition;
        clone.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
        return visualButton;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null) return null;
        if (root.name == childName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }

    private static Vector2 GetPosition(GameObject button)
    {
        var rect = button != null ? button.GetComponent<RectTransform>() : null;
        return rect != null ? rect.anchoredPosition : Vector2.zero;
    }

    private static Vector2 Midpoint(GameObject first, GameObject second)
    {
        return (GetPosition(first) + GetPosition(second)) * 0.5f;
    }

    private static void SetButtonLabel(TMP_Text label, string value)
    {
        if (label != null) label.text = value;
    }

    private Vector2 NormalizedToMapPosition(Vector2 normalized)
    {
        Rect rect = MapContent.rect;
        return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, normalized.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalized.y));
    }

    private Vector2 MapPositionToNormalized(Vector2 position)
    {
        Rect rect = MapContent.rect;
        return new Vector2(Mathf.InverseLerp(rect.xMin, rect.xMax, position.x),
            Mathf.InverseLerp(rect.yMin, rect.yMax, position.y));
    }

    private Rect VisibleMapRect()
    {
        Rect r = MapContent.rect;
        var corners = new Vector3[4];
        MapViewport.GetWorldCorners(corners);
        Vector3 a = MapContent.InverseTransformPoint(corners[0]);
        Vector3 b = MapContent.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(Mathf.Max(r.xMin, Mathf.Min(a.x,b.x)), Mathf.Max(r.yMin, Mathf.Min(a.y,b.y)),
            Mathf.Min(r.xMax, Mathf.Max(a.x,b.x)), Mathf.Min(r.yMax, Mathf.Max(a.y,b.y)));
    }

    private Vector2 ClampMapPosition(Vector2 position)
    {
        Rect r = MapContent.rect;
        return new Vector2(Mathf.Clamp(position.x,r.xMin,r.xMax), Mathf.Clamp(position.y,r.yMin,r.yMax));
    }

    private bool IsValidMapPosition(Vector2 position)
    {
        if ((ClampMapPosition(position) - position).sqrMagnitude > 0.001f) return false;
        Sprite sprite = mapController.viewer.mapImage.sprite;
        if (sprite == null || !sprite.texture.isReadable) return false;
        Vector2 uv = MapPositionToNormalized(position);
        Rect r = sprite.rect;
        int x = Mathf.Clamp(Mathf.FloorToInt(r.x + uv.x * r.width), (int)r.xMin, (int)r.xMax - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(r.y + uv.y * r.height), (int)r.yMin, (int)r.yMax - 1);
        return sprite.texture.GetPixel(x,y).a >= 0.5f;
    }

    private Vector2 ClosestValidPosition(Vector2 desired)
    {
        desired = ClampMapPosition(desired);
        if (IsValidMapPosition(desired)) return desired;
        Rect r = VisibleMapRect();
        Vector2 best = desired;
        float distance = float.PositiveInfinity;
        for (float y = r.yMin; y <= r.yMax; y += 2f)
            for (float x = r.xMin; x <= r.xMax; x += 2f)
            {
                Vector2 candidate = new Vector2(x,y);
                float d = (candidate - desired).sqrMagnitude;
                if (d < distance && IsValidMapPosition(candidate)) { best = candidate; distance = d; }
            }
        return best;
    }

    private bool IsOverActionButton(Vector2 screenPosition)
    {
        return runtimeConfirmButton != null && runtimeConfirmButton.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)runtimeConfirmButton.transform, screenPosition, null);
    }

    private void ClearRenderedPins()
    {
        foreach (GameObject pin in renderedPins)
            if (pin != null) Destroy(pin);
        renderedPins.Clear();
        pinImages.Clear();
    }
}
