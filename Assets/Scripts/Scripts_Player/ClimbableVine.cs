using UnityEngine;

/// <summary>
/// Marks a trigger collider as a vine that the player can climb.
/// Add this component and a Collider2D with Is Trigger enabled to a vine object.
/// </summary>
public sealed class ClimbableVine : MonoBehaviour
{
    [Header("Entry / Exit")]
    [Tooltip("덩굴 아래 끝에서 위쪽 입력으로 매달릴 수 있는지 여부")]
    [SerializeField] private bool canEnterFromBottom = true;
    [Tooltip("덩굴 위쪽 지면에서 아래쪽 입력으로 진입할 수 있는지 여부")]
    [SerializeField] private bool canEnterFromTop = true;
    [Tooltip("덩굴 위쪽 끝에서 안전한 발판으로 올라갈 수 있는지 여부")]
    [SerializeField] private bool canExitAtTop = true;

    private Collider2D vineCollider;

    public bool CanEnterFromBottom => canEnterFromBottom;
    public bool CanEnterFromTop => canEnterFromTop;
    public bool CanExitAtTop => canExitAtTop;

    public Bounds VisualBounds
    {
        get
        {
            if (TryGetVisualBounds(out Bounds visual)) return visual;
            return vineCollider != null ? vineCollider.bounds : new Bounds(transform.position, Vector3.zero);
        }
    }

    public Bounds Bounds
    {
        get
        {
            Bounds area = vineCollider != null ? vineCollider.bounds : new Bounds(transform.position, Vector3.zero);
            // Scene overrides may leave the trigger larger than the visible vine.
            if (TryGetVisualBounds(out Bounds visual))
            {
                Vector3 min = area.min;
                Vector3 max = area.max;
                min.y = Mathf.Max(min.y, visual.min.y);
                max.y = Mathf.Max(min.y, Mathf.Min(max.y, visual.max.y));
                area.SetMinMax(min, max);
            }
            return area;
        }
    }

    private bool TryGetVisualBounds(out Bounds visual)
    {
        bool found = false;
        visual = default;
        foreach (SpriteRenderer renderer in GetComponentsInChildren<SpriteRenderer>())
        {
            if (!renderer.enabled || renderer.sprite == null) continue;
            if (!found) { visual = renderer.bounds; found = true; }
            else visual.Encapsulate(renderer.bounds);
        }
        return found;
    }

    private void Awake()
    {
        vineCollider = GetComponent<Collider2D>();
    }

    public float CenterX
    {
        get
        {
            return vineCollider != null ? vineCollider.bounds.center.x : transform.position.x;
        }
    }

    public bool ContainsPoint(Vector2 worldPoint)
    {
        return vineCollider != null && vineCollider.bounds.Contains(worldPoint);
    }
}
