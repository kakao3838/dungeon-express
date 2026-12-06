using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MapPinFlowUI : MonoBehaviour
{
    public MapPanelController mapController;
    public GameObject selectionPanel;
    public GameObject placementPanel;
    public Image placementPinPreview;
    public Image playerMarker;
    public Transform placedPinsLayer;
    public GameObject directionPad;
    public Button removePinsButton;
    public TMP_Text removePinsButtonLabel;
    public Sprite[] pinSprites;
    public TMP_Text placementHint;

    [Header("Placement")]
    public float keyboardMoveSpeed = 520f;

    private readonly List<GameObject> renderedPins = new List<GameObject>();
    private int selectedPinType = -1;
    private bool removeMode;
    private RectTransform MapContent => mapController != null && mapController.viewer != null
        ? mapController.viewer.content : null;
    private RectTransform MapViewport => mapController != null && mapController.viewer != null
        ? mapController.viewer.viewport : null;
    private string CurrentMapId => mapController != null ? mapController.CurrentMapId : string.Empty;

    void OnEnable()
    {
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (playerMarker != null) playerMarker.gameObject.SetActive(false);
        removeMode = false;
        RefreshMapMarkers();
    }

    void OnDisable()
    {
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (placementPanel != null && placementPanel.activeSelf)
            {
                if (keyboard.fKey.wasPressedThisFrame) ConfirmPlacement();
                if (keyboard.escapeKey.wasPressedThisFrame) CancelPlacement();
            }
            else if (selectionPanel != null && selectionPanel.activeSelf && keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseSelection();
            }
        }

        if (playerMarker != null && mapController != null)
            playerMarker.gameObject.SetActive(mapController.IsInDetail);
    }

    public void OpenSelection()
    {
        if (mapController == null || !mapController.IsInDetail) return;
        removeMode = false;
        UpdateRemoveButton();
        if (directionPad != null) directionPad.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (selectionPanel != null) selectionPanel.SetActive(true);
    }

    public void CloseSelection()
    {
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (directionPad != null && mapController != null && mapController.IsInDetail)
            directionPad.SetActive(true);
    }

    public void SelectPin(int index)
    {
        if (pinSprites == null || index < 0 || index >= pinSprites.Length || pinSprites[index] == null)
            return;

        selectedPinType = index;
        removeMode = false;
        if (placementPinPreview != null)
        {
            placementPinPreview.sprite = pinSprites[index];
            placementPinPreview.gameObject.SetActive(true);
            placementPinPreview.rectTransform.anchoredPosition = Vector2.zero;
        }
        if (selectionPanel != null) selectionPanel.SetActive(false);
        if (placementPanel != null) placementPanel.SetActive(true);
        if (directionPad != null) directionPad.SetActive(true);
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
        if (placementHint != null)
            placementHint.text = "방향키로 지도를 이동한 뒤 F를 눌러 핀 위치를 저장하세요.\nESC를 누르면 취소됩니다.";
    }

    public void CancelPlacement()
    {
        selectedPinType = -1;
        if (placementPanel != null) placementPanel.SetActive(false);
        if (placementPinPreview != null) placementPinPreview.gameObject.SetActive(false);
        if (directionPad != null && mapController != null && mapController.IsInDetail)
            directionPad.SetActive(true);
        if (mapController != null && mapController.viewer != null)
            mapController.viewer.keyPanEnabled = true;
    }

    public void ToggleRemoveMode()
    {
        removeMode = !removeMode;
        UpdateRemoveButton();
        if (placementHint != null && removeMode)
            placementHint.text = "해제할 핀을 클릭하세요.\n핀 해제를 누르면 취소됩니다.";
        RefreshMapMarkers();
    }

    public void NudgeUp() => PanMap(Vector2.up);
    public void NudgeDown() => PanMap(Vector2.down);
    public void NudgeLeft() => PanMap(Vector2.left);
    public void NudgeRight() => PanMap(Vector2.right);

    private void PanMap(Vector2 direction)
    {
        if (mapController == null || !mapController.IsInDetail || mapController.viewer == null) return;
        mapController.viewer.PanBy(direction * keyboardMoveSpeed * 0.12f);
    }

    public void RefreshMapMarkers()
    {
        ClearRenderedPins();
        if (placedPinsLayer == null || string.IsNullOrEmpty(CurrentMapId))
        {
            UpdateRemoveButton();
            return;
        }

        foreach (MapPinMarker pin in MapPinStore.Pins)
        {
            if (pin == null || pin.mapId != CurrentMapId || pin.pinType < 0 ||
                pinSprites == null || pin.pinType >= pinSprites.Length || pinSprites[pin.pinType] == null)
                continue;
            var buttonObject = new GameObject("SavedPin_" + pin.pinType,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(placedPinsLayer, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(44f, 60f);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = NormalizedToMapPosition(new Vector2(pin.x, pin.y));
            var image = buttonObject.GetComponent<Image>();
            image.sprite = pinSprites[pin.pinType];
            image.preserveAspect = true;
            image.raycastTarget = true;
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                if (removeMode) RemovePin(pin);
            });
            renderedPins.Add(buttonObject);
        }

        UpdateRemoveButton();
    }

    private void ConfirmPlacement()
    {
        if (selectedPinType < 0 || string.IsNullOrWhiteSpace(CurrentMapId) || MapContent == null || MapViewport == null) return;
        Vector3 centerWorld = MapViewport.TransformPoint(MapViewport.rect.center);
        Vector2 centerScreen = RectTransformUtility.WorldToScreenPoint(null, centerWorld);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            MapContent, centerScreen, null, out Vector2 mapPosition)) return;
        Vector2 normalized = MapPositionToNormalized(mapPosition);
        MapPinStore.Add(CurrentMapId, selectedPinType, normalized);
        CancelPlacement();
        RefreshMapMarkers();
    }

    private void RemovePin(MapPinMarker pin)
    {
        if (pin == null) return;
        MapPinStore.Remove(pin);
        RefreshMapMarkers();
    }

    private void UpdateRemoveButton()
    {
        if (removePinsButton == null) return;
        bool hasPins = false;
        foreach (MapPinMarker pin in MapPinStore.Pins)
            if (pin != null && pin.mapId == CurrentMapId) { hasPins = true; break; }
        removePinsButton.gameObject.SetActive(mapController != null && mapController.IsInDetail && hasPins);
        if (removePinsButtonLabel != null)
            removePinsButtonLabel.text = removeMode ? "핀 해제 취소" : "핀 해제";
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

    private Vector2 ClampMapPosition(Vector2 position)
    {
        Rect rect = MapContent.rect;
        return new Vector2(Mathf.Clamp(position.x, rect.xMin, rect.xMax),
            Mathf.Clamp(position.y, rect.yMin, rect.yMax));
    }

    private void ClearRenderedPins()
    {
        foreach (GameObject pin in renderedPins)
            if (pin != null) Destroy(pin);
        renderedPins.Clear();
    }
}
