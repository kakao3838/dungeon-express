using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public class MapTransitionPoint : MonoBehaviour
{
    [SerializeField] private string connectionId;
    [SerializeField] private Transform arrivalPoint;
    [SerializeField] private MapArea mapArea;
    [SerializeField] private float transitionLockDuration = 0.2f;

    [Header("맵 전환 시간 (초)")]
    [SerializeField, Min(0)] private float fadeOutDuration;
    [SerializeField, Min(0)] private float blackoutDuration;
    [SerializeField, Min(0)] private float fadeInDuration;

    private static MapTransitionPoint activeTransition;
    private static Image fadeOverlay;
    private Collider2D transitionCollider;
    private float nextAllowedTransitionTime;

    public string ConnectionId => connectionId;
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
        if (activeTransition == this)
        {
            StopAllCoroutines();
            EndTransition();
        }
        MapTransitionRegistry.Unregister(this);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        GameObject player = other.attachedRigidbody != null
            ? other.attachedRigidbody.gameObject
            : other.transform.root.gameObject;

        if (!isActiveAndEnabled || activeTransition != null ||
            !player.CompareTag("Player") || Time.time < nextAllowedTransitionTime) return;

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
        GamePause.Push();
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
            playerRigidbody.linearVelocity = Vector2.zero;
            playerRigidbody.angularVelocity = 0f;
        }
        else
        {
            player.transform.SetPositionAndRotation(target.position, target.rotation);
        }

        nextAllowedTransitionTime = Time.time + transitionLockDuration;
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
    }
}