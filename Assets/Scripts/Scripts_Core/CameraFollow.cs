using UnityEngine;

// Main Camera에 붙이세요.
// 플레이어가 씬 시작 때 바로 있지 않고 나중에 생성되는 경우(ScenePlayerSpawner 등)에도
// 자동으로 찾아서 따라갑니다.
public class CameraFollow : MonoBehaviour
{
    [Header("따라가기 설정")]
    [Tooltip("클수록 플레이어를 빠르게 따라감 (프레임 속도와 상관없이 같은 느낌)")]
    public float followSharpness = 10f;
    public Vector3 offset = new Vector3(0f, 0f, -10f); // 2D라 보통 Z는 -10

    [Header("가는 방향 미리 보기")]
    [Tooltip("움직이는 방향으로 화면을 이만큼 더 보여 줌 (0이면 끔)")]
    public float lookAheadDistance = 1.2f;
    [Tooltip("클수록 미리 보기가 빨리 따라옴")]
    public float lookAheadSharpness = 1.5f;
    [Tooltip("반대 방향으로 이 시간(초) 이상 계속 걸어야 미리 보기 방향이 바뀜 (잠깐 뒤돌기·공격 방향 전환에 화면이 흔들리지 않게)")]
    public float lookAheadTurnDelay = 0.3f;

    [Header("범위 제한 (플레이어가 있는 MapArea 기준)")]
    [Tooltip("켜면 화면 왼쪽/오른쪽/아래쪽이 현재 구간의 타일 바깥을 비추지 않도록 막습니다")]
    public bool clampToMapArea = true;

    private Camera cam;
    private Transform target;
    private MapArea currentArea;
    private PlayerController targetController;
    private bool hasSnappedToTarget;
    private Vector3 followPosition; // 흔들림을 뺀 카메라 위치
    private float lookAhead;
    private float lookDirection = 1f; // 미리 보기 방향 (1 오른쪽, -1 왼쪽). 멈춰도 유지됨
    private float turnTimer;

    private float shakeStrength;
    private float shakeDuration;
    private float shakeLeft;

    public static CameraFollow Instance { get; private set; }

    // 지금 카메라 범위를 정하는 구간. 플레이어가 구간 안에서 땅을 밟을 때만 바뀜 (낙사 부활 위치를 찾는 데도 씀)
    public MapArea CurrentArea => currentArea;

    void Awake()
    {
        Instance = this;
    }

    void LateUpdate()
    {
        // 아직 타겟(플레이어)을 못 찾았으면 계속 찾아봄
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
                SnapToTarget();
            }
            else
            {
                return; // 아직 플레이어가 없으면 이번 프레임은 대기
            }
        }

        if (!hasSnappedToTarget)
        {
            SnapToTarget();
            return;
        }

        if (targetController == null) targetController = target.GetComponent<PlayerController>();
        // 멈춰도 미리 보기를 되돌리지 않고, 반대쪽으로 한동안 계속 걸었을 때만 방향을 바꿈
        // (멈출 때마다·잠깐 뒤돌 때마다 화면이 왔다 갔다 하지 않게)
        if (targetController != null && targetController.enabled)
        {
            float facing = targetController.IsFacingRight ? 1f : -1f;
            if (facing != lookDirection && targetController.IsMoving)
            {
                turnTimer += Time.deltaTime;
                if (turnTimer >= lookAheadTurnDelay)
                {
                    lookDirection = facing;
                    turnTimer = 0f;
                }
            }
            else
            {
                turnTimer = 0f;
            }
        }
        lookAhead = Mathf.Lerp(lookAhead, lookDirection * lookAheadDistance, Blend(lookAheadSharpness));

        Vector3 desiredPosition = target.position + offset + Vector3.right * lookAhead;
        followPosition = ClampToMapArea(Vector3.Lerp(followPosition, desiredPosition, Blend(followSharpness)));
        transform.position = followPosition + ShakeOffset();
    }

    static float Blend(float sharpness)
    {
        return 1f - Mathf.Exp(-sharpness * Time.deltaTime);
    }

    // 타격처럼 순간적인 충격이 있을 때 화면을 잠깐 흔듦
    public void Shake(float strength, float duration)
    {
        shakeStrength = strength;
        shakeDuration = duration;
        shakeLeft = duration;
    }

    // 게임이 순간 정지(히트 스톱)해도 흔들리도록 실제 시간을 씀
    Vector3 ShakeOffset()
    {
        if (shakeLeft <= 0f || GamePause.IsPaused) return Vector3.zero;

        shakeLeft -= Time.unscaledDeltaTime;
        float fade = Mathf.Clamp01(shakeLeft / shakeDuration);
        Vector2 jitter = Random.insideUnitCircle * (shakeStrength * fade);
        return new Vector3(jitter.x, jitter.y, 0f);
    }

    // 플레이어가 있는 구간(MapArea)의 타일 범위 밖이 화면에 보이지 않게 카메라 위치를 제한
    // 좌우: 구간 양 끝, 아래: 가장 낮은 타일 바닥까지. 위쪽은 점프 공간이 필요해서 제한하지 않음
    Vector3 ClampToMapArea(Vector3 position)
    {
        if (!clampToMapArea || target == null || MapArea.All.Count == 0) return position;

        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null || !cam.orthographic) return position;

        // 구간은 플레이어가 다른 구간 안에서 땅을 밟았을 때만 바꿈 (맵 이동·부활은 SnapToTarget이 다시 고름).
        // 공중에서 가장 가까운 구간으로 바로 바꾸면, 구멍으로 떨어질 때 그 아래에 있는 다른 맵이 잠깐 보였음
        MapArea closest = MapArea.FindClosest(target.position);
        bool grounded = targetController == null || targetController.IsGrounded;
        if (currentArea == null || !currentArea.isActiveAndEnabled || (grounded && IsInside(closest, target.position)))
            currentArea = closest;
        MapArea area = currentArea;
        if (area == null) return position;

        Bounds bounds = area.WorldBounds;
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        // 구간이 화면보다 좁으면 가운데에 고정
        if (bounds.size.x <= halfWidth * 2f)
        {
            position.x = bounds.center.x;
        }
        else
        {
            position.x = Mathf.Clamp(position.x, bounds.min.x + halfWidth, bounds.max.x - halfWidth);
        }

        position.y = Mathf.Max(position.y, bounds.min.y + halfHeight);
        return position;
    }

    static bool IsInside(MapArea area, Vector3 point)
    {
        if (area == null) return false;
        Bounds b = area.WorldBounds;
        // 가장 높은 타일 위에 서 있으면 발이 범위 바로 위라서 0.5칸까지는 안으로 봄
        return b.size != Vector3.zero && b.SqrDistance(new Vector3(point.x, point.y, b.center.z)) < 0.25f;
    }

    public void SnapToTarget()
    {
        currentArea = null; // 순간이동(맵 이동·부활) 뒤에는 도착한 곳 기준으로 다시 고름
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
        }

        if (target != null)
        {
            if (targetController == null) targetController = target.GetComponent<PlayerController>();
            lookDirection = targetController == null || targetController.IsFacingRight ? 1f : -1f;
            lookAhead = lookDirection * lookAheadDistance;
            turnTimer = 0f;
            shakeLeft = 0f;
            followPosition = ClampToMapArea(target.position + offset + Vector3.right * lookAhead);
            transform.position = followPosition;
            hasSnappedToTarget = true;
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
