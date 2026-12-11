using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class MapPanelController : MonoBehaviour
{
    [Header("Map Data")]
    public MapData mapDataAsset;
    public MapViewer viewer;
    public TMP_Text areaTitle;
    public GameObject enlargeButton;
    public GameObject shrinkButton;
    public GameObject noDataText;
    public GameObject pinAddButton;

    private const string DataResourcePath = "MapData";
    private MapData data;
    private bool inDetail;
    private int areaIndex;

    public bool IsInDetail => inDetail;
    public string CurrentMapId => inDetail && data != null && data.areas != null &&
        areaIndex >= 0 && areaIndex < data.areas.Length && data.areas[areaIndex] != null
        ? data.areas[areaIndex].areaName : string.Empty;

    void OnEnable()
    {
        data = mapDataAsset != null ? mapDataAsset : Resources.Load<MapData>(DataResourcePath);
        areaIndex = 0;
        ShowOverview();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (inDetail && keyboard != null && keyboard.escapeKey.wasPressedThisFrame &&
            !MenuManager.EscapeConsumed)
        {
            MapPinFlowUI pinFlow = GetComponent<MapPinFlowUI>();
            if (pinFlow != null && pinFlow.HasActiveInteraction)
                pinFlow.CancelCurrentInteraction();
            else
                ShowOverview();
            MenuManager.EscapeConsumed = true;
        }
    }

    public void ShowOverview()
    {
        inDetail = false;
        MapPinFlowUI pinFlow = GetComponent<MapPinFlowUI>();
        pinFlow?.ResetForOverview();
        bool hasImage = data != null && data.overviewMap != null;
        MapAreaData currentArea = data != null && data.areas != null &&
            areaIndex >= 0 && areaIndex < data.areas.Length
            ? data.areas[areaIndex] : null;
        bool hasArea = currentArea != null;

        if (noDataText != null) noDataText.SetActive(!hasImage);
        if (viewer != null) viewer.gameObject.SetActive(hasImage);
        if (areaTitle != null)
        {
            areaTitle.text = hasArea ? currentArea.areaName : string.Empty;
            areaTitle.gameObject.SetActive(hasArea);
        }
        if (enlargeButton != null) enlargeButton.SetActive(hasImage && hasArea);
        if (shrinkButton != null) shrinkButton.SetActive(false);
        if (pinAddButton != null) pinAddButton.SetActive(false);
        if (pinFlow != null && pinFlow.directionPad != null) pinFlow.directionPad.SetActive(false);
        if (hasImage && viewer != null) viewer.SetMap(data.overviewMap, false);
        GetComponent<MapPinFlowUI>()?.RefreshMapMarkers();
    }

    public void ShowDetail()
    {
        if (data == null || data.areas == null || areaIndex < 0 || areaIndex >= data.areas.Length) return;
        MapAreaData area = data.areas[areaIndex];
        if (area == null) return;
        if (area.detailMap == null)
        {
            Debug.LogError("Detail map sprite is missing for map area: " + area.areaName, this);
            return;
        }

        inDetail = true;
        if (areaTitle != null)
        {
            areaTitle.text = area.areaName;
            areaTitle.gameObject.SetActive(true);
        }
        if (enlargeButton != null) enlargeButton.SetActive(false);
        if (shrinkButton != null) shrinkButton.SetActive(true);
        if (pinAddButton != null) pinAddButton.SetActive(true);
        MapPinFlowUI pinFlow = GetComponent<MapPinFlowUI>();
        if (pinFlow != null && pinFlow.directionPad != null) pinFlow.directionPad.SetActive(false);
        if (viewer != null)
        {
            viewer.gameObject.SetActive(true);
            viewer.SetMap(area.detailMap, true);
        }
        pinFlow?.ResetForDetail();
        pinFlow?.RefreshMapMarkers();
    }
}
