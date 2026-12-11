using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 지도 이미지를 보여주고 확대/이동하는 뷰어. (Viewport 오브젝트에 붙임)
//  Viewport(이 스크립트 + RectMask2D) > Content(확대/이동되는 부분) > 지도 이미지
// 조작: 마우스 휠 = 확대/축소, 드래그 또는 WASD/방향키 = 이동
public class MapViewer : MonoBehaviour, IDragHandler
{
    public RectTransform viewport;
    public RectTransform content;
    public Image mapImage;

    [Header("조작")]
    public float maxZoom = 6f;        // 처음 크기 대비 최대 배율
    public float wheelStep = 1.15f;   // 휠 한 칸당 배율
    public float keyPanSpeed = 600f;  // WASD/방향키 이동 속도
    public bool keyPanEnabled = true; // 핀 위치를 고를 때는 끌 예정

    private float zoom = 1f; // 1 = 처음 크기
    private Canvas rootCanvas;
    public bool PointerDragging { get; private set; }
    private bool pointerStartedInMap;
    private Vector2 pointerStart;
    private Vector2 previousPointer;
    public float detailOverscan = 1.35f;

    private float ScaleFactor
    {
        get
        {
            if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
            return rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        }
    }

    // fitHeight가 false면 전체가 한 화면에 보이게, true면 높이를 맞추고 좌우로 이동하게 (긴 지도용)
    public void SetMap(Sprite sprite, bool fitHeight)
    {
        mapImage.sprite = sprite;

        Vector2 view = viewport.rect.size;
        Vector2 src = sprite.rect.size;
        float scale = fitHeight
            ? Mathf.Max(view.x / src.x, view.y / src.y) * detailOverscan
            : Mathf.Min(view.x / src.x, view.y / src.y);

        content.sizeDelta = src * scale;
        zoom = 1f;
        // Begin centered; panning stays within the viewport bounds.
        content.anchoredPosition = Vector2.zero;
        ApplyView();
    }

    void Update()
    {
        HandleMouseWheel();
        HandlePinModeDrag();
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyPanEnabled) return;

        Vector2 dir = Vector2.zero;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) dir.x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) dir.x += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) dir.y -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) dir.y += 1f;
        if (dir == Vector2.zero) return;

        // Move the map in the same direction as the pressed key.
        // 태블릿이 열려 있으면 Time.timeScale이 0이라서 unscaledDeltaTime을 써야 움직임
        PanBy(dir * keyPanSpeed * Time.unscaledDeltaTime);
    }

    public void KeepPointVisible(Vector3 worldPoint)
    {
        if (viewport == null || content == null) return;
        Vector2 point = viewport.InverseTransformPoint(worldPoint);
        Rect bounds = viewport.rect;
        const float margin = 24f;
        Vector2 clamped = new Vector2(
            Mathf.Clamp(point.x, bounds.xMin + margin, bounds.xMax - margin),
            Mathf.Clamp(point.y, bounds.yMin + margin, bounds.yMax - margin));
        Vector3 shift = viewport.TransformVector(clamped - point);
        Vector3 localShift = content.parent.InverseTransformVector(shift);
        content.anchoredPosition += new Vector2(localShift.x, localShift.y);
        ApplyView();
    }

    public void PanBy(Vector2 offset)
    {
        if (content == null || viewport == null) return;
        // Convert the requested on-screen direction into the content parent's
        // local axes. This keeps left/right/up/down intuitive even when an
        // ancestor RectTransform has a flipped or rotated transform.
        Transform contentParent = content.parent;
        if (contentParent != null)
        {
            Vector3 localRight = contentParent.InverseTransformVector(Vector3.right);
            Vector3 localUp = contentParent.InverseTransformVector(Vector3.up);
            if (localRight.sqrMagnitude > 0f) localRight.Normalize();
            if (localUp.sqrMagnitude > 0f) localUp.Normalize();

            Vector3 localOffset = localRight * offset.x + localUp * offset.y;
            // Panning controls move the viewed map area; the image itself must
            // travel opposite the requested viewing direction.
            content.anchoredPosition -= new Vector2(localOffset.x, localOffset.y);
        }
        else
        {
            content.anchoredPosition -= offset;
        }
        ApplyView();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!keyPanEnabled || e.button != PointerEventData.InputButton.Left) return;
        // Dragging follows the pointer, unlike keyboard/pad view navigation.
        PanBy(-e.delta / ScaleFactor);
    }

    private void HandlePinModeDrag()
    {
        var mouse = Mouse.current;
        if (keyPanEnabled || mouse == null || viewport == null)
        {
            pointerStartedInMap = false;
            PointerDragging = false;
            return;
        }
        Vector2 pointer = mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame)
        {
            pointerStartedInMap = RectTransformUtility.RectangleContainsScreenPoint(viewport, pointer, null);
            pointerStart = previousPointer = pointer;
            PointerDragging = false;
        }
        if (pointerStartedInMap && mouse.leftButton.isPressed)
        {
            if ((pointer - pointerStart).sqrMagnitude > 36f) PointerDragging = true;
            if (PointerDragging) PanBy(-(pointer - previousPointer) / ScaleFactor);
            previousPointer = pointer;
        }
        if (mouse.leftButton.wasReleasedThisFrame) pointerStartedInMap = false;
        else if (!mouse.leftButton.isPressed) PointerDragging = false;
    }

    private void HandleMouseWheel()
    {
        var mouse = Mouse.current;
        if (mouse == null || viewport == null || content == null) return;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Approximately(scroll, 0f)) return;
        Vector2 pointer = mouse.position.ReadValue();
        if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, pointer, null)) return;

        // Wheel zoom is independent of keyboard panning and UI raycast targets.
        ZoomAt(scroll > 0f ? wheelStep : 1f / wheelStep, pointer);
    }

    // 마우스 아래의 지도 위 점이 그대로 마우스 아래에 있도록 확대/축소 (Canvas가 Screen Space - Overlay라 카메라는 null)
    void ZoomAt(float factor, Vector2 screenPos)
    {
        float newZoom = Mathf.Clamp(zoom * factor, 1f, maxZoom);
        if (Mathf.Approximately(newZoom, zoom)) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screenPos, null, out Vector2 local);
        Vector2 fromCenter = local - viewport.rect.center;
        Vector2 pointOnMap = (fromCenter - content.anchoredPosition) / zoom;

        zoom = newZoom;
        content.anchoredPosition = fromCenter - pointOnMap * zoom;
        ApplyView();
    }

    // 배율을 적용하고, 지도가 창 밖으로 너무 벗어나지 않게 위치를 맞춤
    void ApplyView()
    {
        zoom = Mathf.Clamp(zoom, 1f, maxZoom);
        content.localScale = new Vector3(zoom, zoom, 1f);

        Vector2 over = (content.sizeDelta * zoom - viewport.rect.size) * 0.5f;
        float maxX = Mathf.Max(0f, over.x);
        float maxY = Mathf.Max(0f, over.y);

        Vector2 p = content.anchoredPosition;
        p.x = Mathf.Clamp(p.x, -maxX, maxX);
        p.y = Mathf.Clamp(p.y, -maxY, maxY);
        content.anchoredPosition = p;
    }
}
