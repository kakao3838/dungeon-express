using UnityEngine;

// 늪 타일맵(트리거)에 붙임. 늪에 처음 올라서면 holdTime 동안은 수면 위에 서 있을 수 있고,
// 그 뒤부터 천천히 가라앉음. 늪 안에서도 바닥으로 쳐서 점프로 빠져나올 수 있음 (PlayerController.IsTouchingGround)
public class SwampSink : MonoBehaviour
{
    [Tooltip("늪에 올라선 뒤 가라앉기 시작할 때까지 밟고 서 있을 수 있는 시간(초)")]
    [SerializeField] private float holdTime = 1.2f;
    [SerializeField] private float sinkSpeed = 0.5f;
    [SerializeField] private float sinkAcceleration = 30f;
    [Tooltip("발이 수면에서 이만큼보다 더 깊이 들어가 있으면 수면 위로 끌어올리지 않음 (이미 빠진 상태)")]
    [SerializeField] private float maxLiftDepth = 0.6f;

    private Collider2D swampCollider;
    private float standTimer;
    private float lastStepTime = -1f;
    private ContactFilter2D surfaceFilter;
    private readonly RaycastHit2D[] surfaceHits = new RaycastHit2D[8];

    private void Awake()
    {
        swampCollider = GetComponent<Collider2D>();
        surfaceFilter = new ContactFilter2D().NoFilter(); // 늪은 트리거라 트리거도 맞아야 함
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsPlayer(other)) standTimer = 0f;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayer(other)) standTimer = 0f;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        if (body == null || body.GetComponentInParent<PlayerController>() == null)
            return;

        // 플레이어 콜라이더가 여러 개여도 물리 한 스텝에 한 번만 처리
        if (Mathf.Approximately(lastStepTime, Time.fixedTime)) return;
        lastStepTime = Time.fixedTime;

        Vector2 velocity = body.linearVelocity;

        // 공중에 뜬 늪에 아래에서 머리가 닿으면 일반 타일 천장처럼 막고 아래로 밀어냄 (빨려 들어가지 않게)
        if (TryGetUnderside(other, out float undersideY))
        {
            float overlap = other.bounds.max.y - undersideY;
            if (overlap > 0f) body.position -= new Vector2(0f, overlap + 0.01f);
            if (velocity.y > 0f) velocity.y = 0f;
            body.linearVelocity = velocity;
            standTimer = 0f;
            return;
        }

        if (velocity.y > 0.5f) return; // 점프해서 빠져나가는 중에는 붙잡지 않음

        float gravityStep = Physics2D.gravity.y * body.gravityScale * Time.fixedDeltaTime;

        // 올라선 직후에는 수면 위에 세워 둠
        if (standTimer < holdTime && TryGetSurface(other, out float surfaceY))
        {
            standTimer += Time.fixedDeltaTime;
            float depth = surfaceY - other.bounds.min.y;
            if (depth > 0f && depth <= maxLiftDepth)
                body.position += new Vector2(0f, depth);
            velocity.y = -gravityStep; // 다음 스텝의 중력을 상쇄해서 제자리에 서 있게 함
            body.linearVelocity = velocity;
            return;
        }

        // 버틸 수 있는 시간이 지나면 천천히 가라앉음
        velocity.y = Mathf.MoveTowards(
            velocity.y,
            -sinkSpeed,
            sinkAcceleration * Time.fixedDeltaTime) - gravityStep;
        body.linearVelocity = velocity;
    }

    // 플레이어 발 바로 위에서 아래로 쏴서 이 늪의 수면 높이를 찾음. 발이 이미 깊이 빠져 있으면 false
    private bool TryGetSurface(Collider2D player, out float surfaceY)
    {
        surfaceY = 0f;
        if (swampCollider == null) return false;

        const float probeHeight = 1f;
        Bounds b = player.bounds;
        Vector2 origin = new Vector2(b.center.x, b.min.y + probeHeight);
        int count = Physics2D.Raycast(origin, Vector2.down, surfaceFilter, surfaceHits, probeHeight + maxLiftDepth);
        for (int i = 0; i < count; i++)
        {
            if (surfaceHits[i].collider != swampCollider) continue;
            if (surfaceHits[i].distance <= 0f) return false; // 시작점이 이미 늪 안 = 수면보다 한참 아래
            surfaceY = surfaceHits[i].point.y;
            return true;
        }
        return false;
    }

    // 플레이어 몸 중심이 늪 밖(아래)이고 바로 위에 늪이 있으면 그 늪의 아랫면 높이를 돌려줌.
    // 중심이 이미 늪 안이면(위에서 빠진 경우) false
    private bool TryGetUnderside(Collider2D player, out float undersideY)
    {
        undersideY = 0f;
        if (swampCollider == null) return false;

        Bounds b = player.bounds;
        int count = Physics2D.Raycast(b.center, Vector2.up, surfaceFilter, surfaceHits, b.extents.y + 0.5f);
        for (int i = 0; i < count; i++)
        {
            if (surfaceHits[i].collider != swampCollider) continue;
            if (surfaceHits[i].distance <= 0f) return false;
            undersideY = surfaceHits[i].point.y;
            return true;
        }
        return false;
    }

    private static bool IsPlayer(Collider2D other)
    {
        return other.attachedRigidbody != null && other.attachedRigidbody.GetComponentInParent<PlayerController>() != null;
    }
}
