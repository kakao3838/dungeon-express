using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EquipmentSlotUI : MonoBehaviour
{
    public Image iconImage;
    public GameObject selectedFrame;
    public Button button;

    private TMP_Text gradeLabel;
    private GameObject gradeBadge;

    public EquipmentData Item { get; private set; }
    private EquipmentPanelController panel;
    private EquipSlotType slotType;

    public void Setup(EquipmentData item, EquipSlotType slot, EquipmentPanelController controller)
    {
        Item = item;
        slotType = slot;
        panel = controller;

        CacheGradeLabel();
        if (gradeBadge != null)
            gradeBadge.SetActive(item != null);
        if (gradeLabel != null)
            gradeLabel.text = item != null ? EquipmentData.GetGradeLabel(item.grade) : string.Empty;

        bool hasIcon = item != null && item.icon != null;
        iconImage.enabled = hasIcon;
        if (hasIcon) iconImage.sprite = item.icon;
    }

    private void CacheGradeLabel()
    {
        if (gradeLabel != null) return;

        Transform badge = transform.Find("Icon (1)");
        if (badge == null) return;

        gradeBadge = badge.gameObject;
        gradeLabel = badge.GetComponentInChildren<TMP_Text>(true);
    }

    public void SetSelected(bool on)
    {
        if (selectedFrame != null)
            selectedFrame.SetActive(on);
    }

    public void OnClick() => panel.Select(this, slotType);
}
