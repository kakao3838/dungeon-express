using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public class MapTransitionPoint : MonoBehaviour
{
    public enum PointType
    {
        [InspectorName("일반(자동 이동)")] Normal = 0,
        [InspectorName("상호작용(F)")] Interact = 1
    }

    private enum EntryDirection
    {
        [InspectorName("제한 없음")] Any,
        [InspectorName("왼쪽")] Left,
        [InspectorName("오른쪽")] Right,
        [InspectorName("위쪽")] Up,
        [InspectorName("아래쪽")] Down
    }

    [Header("맵 연결")]
    [SerializeField] private string connectionId;
    [Tooltip("일반은 접촉 시, 상호작용은 범위 안에서 F를 누를 때 이동. 두 방식 모두 진입 방향 적용")]
    [SerializeField, InspectorName("포인트 종류")] private PointType pointType;
    [SerializeField] private Transform arrivalPoint;
    [SerializeField] private MapArea mapArea;

    [Header("진입 설정")]
    [Tooltip("이 지점에서 출발할 때 허용할 월드 이동 방향. 대각선 이동은 선택한 축의 속도로 판정")]
    [SerializeField, InspectorName("진입 방향")] private EntryDirection entryDirection;
    [SerializeField, Min(0), InspectorName("재이동 제한 시간 (초)")] private float transitionLockDuration = 0.2f;

    [Header("맵 전환 시간 (초)")]
    [SerializeField, Min(0)] private float fadeOutDuration;
    [SerializeField, Min(0)] private float blackoutDuration;
    [SerializeField, Min(0)] private float fadeInDuration;

    private static MapTransitionPoint activeTransition;
    private static Image fadeOverlay;
    private Collider2D transitionCollider;
    private Rigidbody2D waitingForDirection;
    private Rigidbody2D interactionBody;
    private GameObject prompt;
    private float nextAllowedTransitionTime;

    private Vector2 EntryAxis => entryDirection switch
    {
        EntryDirection.Left => Vector2.left,
        EntryDirection.Right => Vector2.right,
        EntryDirection.Up => Vector2.up,
        EntryDirection.Down => Vector2.down,
        _ => Vector2.zero
    };

    public string ConnectionId => connectionId;
    public PointType Type => pointType;
    public Transform ArrivalPoint => arrivalPoint != null ? arrivalPoint : transform;
    public MapArea MapArea => mapArea;

    void Awake()
    {
        transitionCollider = GetComponent<Collider2D>();
        transitionCollider.isTrigger = true;

        if (mapArea == null)
        {
            mapArea = GetComponentInParent<MapArea>();
        }
    }

    void OnEnable()
    {
        MapTransitionRegistry.Register(this);
    }

    void OnDisable()
    {
        interactionBody = null;
        if (prompt != null) prompt.SetActive(false);
        waitingForDirection = null;
        if (activeTransition == this)
        {
            StopAllCoroutines();
            EndTransition();
        }
        MapTransitionRegistry.Unregister(this);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        GameObject player = body != null ? body.gameObject : other.transform.root.gameObject;
        if (!player.CompareTag("Player")) return;

        waitingForDirection = null;
        if (pointType == PointType.Interact)
        {
            interactionBody = body;
            return;
        }
        if (!CanStartTransition()) return;
        if (entryDirection != EntryDirection.Any && (body == null || !MatchesDirection(body)))
        {
            waitingForDirection = body;
            return;
        }

        TryTransition(player);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (pointType == PointType.Interact)
        {
            if (interactionBody == null && other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player"))
                interactionBody = other.attachedRigidbody;
            return;
        }
        // 방향이 맞지 않았던 진입만 재검사해 도착 직후 자동 왕복 방지
        if (waitingForDirection == null || other.attachedRigidbody != waitingForDirection ||
            !CanStartTransition() || !MatchesDirection(waitingForDirection)) return;

        GameObject player = waitingForDirection.gameObject;
        waitingForDirection = null;
        TryTransition(player);
    }

    void Update()
    {
        // 플레이어 콜라이더가 여러 개여도 마지막 접촉이 끝날 때까지 유지
        if (interactionBody != null && !interactionBody.IsTouching(transitionCollider))
            interactionBody = null;

        bool available = pointType == PointType.Interact && interactionBody != null &&
            CanStartTransition() && InteractionInput.CanUseDoor &&
            (entryDirection == EntryDirection.Any || MatchesDirection(interactionBody));

        if (!available)
        {
            if (prompt != null && prompt.activeSelf) prompt.SetActive(false);
            return;
        }

        if (prompt == null) prompt = InteractionInput.CreatePrompt(transform);
        Bounds bounds = transitionCollider.bounds;
        prompt.transform.position = new Vector3(bounds.center.x, bounds.max.y, transform.position.z);
        if (!prompt.activeSelf) prompt.SetActive(true);
        if (InteractionInput.Pressed)
        {
            prompt.SetActive(false);
            TryTransition(interactionBody.gameObject);
        }
    }

    bool CanStartTransition() =>
        isActiveAndEnabled && activeTransition == null && Time.time >= nextAllowedTransitionTime;

    bool MatchesDirection(Rigidbody2D body) => Vector2.Dot(body.linearVelocity, EntryAxis) > 0f;

    void TryTransition(GameObject player)
    {
        MapTransitionPoint destination = MapTransitionRegistry.GetDestination(this);
        if (destination == null)
        {
            Debug.LogWarning($"[MapTransition] '{name}' cannot transition because Connection ID '{connectionId}' does not have exactly 2 points.", this);
            return;
        }

        if (fadeOutDuration + blackoutDuration + fadeInDuration <= 0f)
            MovePlayer(player, destination);
        else
            StartCoroutine(Transition(player, destination));
    }

    IEnumerator Transition(GameObject player, MapTransitionPoint destination)
    {
        if (fadeOverlay == null) fadeOverlay = CreateFadeOverlay();
        activeTransition = this;
        GamePause.Push(preservePlayerMotion: true);
        try
        {
            fadeOverlay.gameObject.SetActive(true);
            yield return Fade(0f, 1f, fadeOutDuration);
            if (player == null || destination == null || !destination.isActiveAndEnabled) yield break;

            MovePlayer(player, destination);
            if (blackoutDuration > 0f) yield return new WaitForSecondsRealtime(blackoutDuration);
            yield return Fade(1f, 0f, fadeInDuration);
        }
        finally
        {
            EndTransition();
        }
    }

    void EndTransition()
    {
        if (activeTransition != this) return;
        activeTransition = null;
        if (fadeOverlay != null) fadeOverlay.gameObject.SetActive(false);
        GamePause.Pop();
    }

    static IEnumerator Fade(float from, float to, float duration)
    {
        // 게임 정지 중에도 진행되도록 실제 시간 사용
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        fadeOverlay.color = new Color(0f, 0f, 0f, to);
    }

    static Image CreateFadeOverlay()
    {
        // 모든 이동 지점이 씬 안에서 화면 하나를 공유
        var canvas = new GameObject("Map Transition", typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var image = new GameObject("Fade", typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(canvas.transform, false);
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.sizeDelta = Vector2.zero;
        image.raycastTarget = false;
        return image;
    }

    void MovePlayer(GameObject player, MapTransitionPoint destination)
    {
        Transform target = destination.ArrivalPoint;
        Rigidbody2D playerRigidbody = player.GetComponent<Rigidbody2D>();

        if (playerRigidbody != null)
        {
            // 정지 중에는 다음 물리 프레임 전에 카메라가 읽을 좌표도 갱신
            player.transform.position = new Vector3(target.position.x, target.position.y, player.transform.position.z);
            playerRigidbody.position = target.position;
            playerRigidbody.rotation = target.eulerAngles.z;
            playerRigidbody.angularVelocity = 0f;
        }
        else
        {
            player.transform.SetPositionAndRotation(target.position, target.rotation);
        }

        nextAllowedTransitionTime = Time.time + transitionLockDuration;
        destination.waitingForDirection = null;
        destination.nextAllowedTransitionTime = Time.time + transitionLockDuration;
        destination.mapArea?.SetCurrent();
        CameraFollow.Instance?.SnapToTarget();
    }

    void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            Debug.LogWarning($"[MapTransition] '{name}' has an empty Connection ID.", this);
        }

        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null && !collider.isTrigger)
        {
            Debug.LogWarning($"[MapTransition] '{name}' requires a Trigger Collider2D.", this);
        }

        if (!Application.isPlaying)
        {
            MapTransitionRegistry.ValidateScene();
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(ArrivalPoint.position, 0.15f);

        if (entryDirection == EntryDirection.Any) return;
        Bounds bounds = GetComponent<Collider2D>().bounds;
        Vector3 arrow = EntryAxis * Mathf.Max(bounds.extents.x, bounds.extents.y);
        Vector3 tip = bounds.center + arrow;
        Vector3 wing = Vector3.Cross(Vector3.forward, arrow) * 0.2f;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(bounds.center, tip);
        Gizmos.DrawLine(tip, tip - arrow * 0.3f + wing);
        Gizmos.DrawLine(tip, tip - arrow * 0.3f - wing);
    }
}
