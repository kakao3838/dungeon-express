using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("이동 설정")]
    [Tooltip("걷기 속도")]
    public float moveSpeed = 5f;
    [Tooltip("Shift를 누르고 있을 때의 달리기 속도")]
    public float runSpeed = 7f;
    public float jumpForce = 12f;
    [Tooltip("떨어질 때 중력 배율. 클수록 체공 시간이 짧아집니다")]
    public float fallGravityMultiplier = 2f;
    [Tooltip("점프 키를 일찍 떼면 올라가는 속도를 이 배율만큼 더 빨리 줄입니다 (짧은 점프)")]
    public float lowJumpGravityMultiplier = 2.5f;

    [Header("점프 입력 여유")]
    [Tooltip("발판에서 떨어진 직후에도 이 시간(초) 안에는 점프할 수 있음 (코요테 타임)")]
    public float coyoteTime = 0.1f;
    [Tooltip("착지하기 직전에 누른 점프를 이 시간(초) 동안 기억했다가 착지하면 바로 점프 (점프 버퍼)")]
    public float jumpBufferTime = 0.12f;
    [Tooltip("떨어지는 속도가 이보다 빨랐을 때만 착지 소리를 냄")]
    public float landSoundMinFallSpeed = 4f;

    [Header("몬스터 위에 올라탔을 때")]
    [Tooltip("몬스터 머리 위에 서 있게 되면 이 속도로 옆으로 밀려 내려옴 (몬스터를 밟고 서 있지 못하게)")]
    public float slideOffMonsterSpeed = 4f;

    [Header("바닥 체크")]
    [Tooltip("발밑에 빈 오브젝트를 자식으로 만들어서 여기에 연결하세요.")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.15f;
    public LayerMask groundLayer;

    private Rigidbody2D rb;
    private Animator animator;
    private float moveInput;
    private bool isGrounded;
    private bool isRunning;
    private bool jumpHeld;
    private bool facingRight = true;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool wasGrounded = true;
    private float lowestFallVelocity;
    private float slideOffTimer;
    private float slideOffDirection;
    private readonly List<Collider2D> groundHits = new List<Collider2D>();
    private Collider2D bodyCollider;
    private readonly ContactPoint2D[] contactBuffer = new ContactPoint2D[8];

    [HideInInspector] public bool InputLocked; // true면 키 입력을 무시하고 ScriptedMove(-1~1)로만 움직임 (튜토리얼 연출용)
    [HideInInspector] public float ScriptedMove;

    public bool IsFacingRight => facingRight;
    public bool IsGrounded => isGrounded;
    public bool IsMoving => Mathf.Abs(moveInput) > 0.01f;

    private bool IsDialogueOpen => NPCDialogueMenu.Instance != null && NPCDialogueMenu.Instance.IsOpen;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        foreach (var col in GetComponents<Collider2D>())
            if (col.enabled && !col.isTrigger) { bodyCollider = col; break; }
    }

    // 덩굴타기·메뉴 등으로 꺼졌다 켜질 때 예전에 남은 점프 여유 시간이 쓰이지 않게 비움
    void OnEnable()
    {
        coyoteTimer = 0f;
        jumpBufferTimer = 0f;
        wasGrounded = true;
        lowestFallVelocity = 0f;
    }

    void Update()
    {
        if (SaveSlotWindow.BlocksGameplayInput) { StopForMenu(); return; }
        var keyboard = Keyboard.current;
        if (keyboard == null && !InputLocked && !IsDialogueOpen) return;

        // 좌우 이동 입력 (WASD + 화살표 둘 다 지원)
        // 튜토리얼 연출 중에는 키보드 대신 ScriptedMove로 움직임
        moveInput = 0f;
        if (IsDialogueOpen)
        {
            isRunning = false;
            jumpHeld = false;
        }
        else if (InputLocked)
        {
            moveInput = ScriptedMove;
            isRunning = false;
            jumpHeld = false;
        }
        else
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput = -1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput = 1f;
            isRunning = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            jumpHeld = keyboard.spaceKey.isPressed;
        }

        // 이동 방향에 따라 바라보는 방향 갱신
        if (moveInput > 0f && !facingRight) Flip();
        else if (moveInput < 0f && facingRight) Flip();

        if (animator != null)
        {
            animator.SetBool("IsMoving", moveInput != 0f);
            animator.SetBool("IsRunning", isRunning && moveInput != 0f);
        }

        // 바닥에 닿아있는지 체크
        if (groundCheck != null)
        {
            isGrounded = IsTouchingGround();
        }

        if (animator != null) animator.SetBool("IsGrounded", isGrounded);

        PlayLandingSound();
        HandleJump(keyboard);
    }

    // 대화·저장·맵 이동·골드 같은 감지용 영역(트리거)은 바닥이 아님.
    // 늪만은 트리거여도 점프해서 빠져나올 수 있게 바닥으로 침
    // 발 폭 전체로 검사해서 발판 모서리에 걸쳐 서 있어도 바닥으로 봄 (예전엔 발 중앙만 봐서 모서리에서 점프 자세로 깜빡였음)
    bool IsTouchingGround()
    {
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(groundLayer);
        int count;
        if (bodyCollider != null)
        {
            var size = new Vector2(bodyCollider.bounds.size.x * 0.85f, groundCheckRadius * 2f);
            count = Physics2D.OverlapBox(groundCheck.position, size, 0f, filter, groundHits);
        }
        else count = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, filter, groundHits);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = groundHits[i];
            if (!hit.isTrigger || hit.GetComponent<SwampSink>() != null) return true;
        }
        return false;
    }

    // 바닥에 있거나 막 떨어진 직후(코요테 타임)이고, 점프를 방금 눌렀거나 눌러 둔(점프 버퍼) 상태면 점프
    void HandleJump(Keyboard keyboard)
    {
        // 위로 올라가는 중(일방통행 발판을 통과하는 중 등)에는 여유 시간을 다시 채우지 않음
        if (isGrounded && rb.linearVelocity.y <= 0.05f) coyoteTimer = coyoteTime;
        else coyoteTimer -= Time.deltaTime;

        bool canInput = !IsDialogueOpen && !InputLocked && keyboard != null;
        if (!canInput)
        {
            jumpBufferTimer = 0f;
            return;
        }

        if (keyboard.spaceKey.wasPressedThisFrame) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= Time.deltaTime;

        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            AudioManager.Play(Sfx.Jump);
        }
    }

    void PlayLandingSound()
    {
        if (!isGrounded)
        {
            lowestFallVelocity = Mathf.Min(lowestFallVelocity, rb.linearVelocity.y);
        }
        else
        {
            if (!wasGrounded && lowestFallVelocity < -landSoundMinFallSpeed) AudioManager.Play(Sfx.Land);
            lowestFallVelocity = 0f;
        }
        wasGrounded = isGrounded;
    }

    void FixedUpdate()
    {
        if (SaveSlotWindow.BlocksGameplayInput) { StopForMenu(); return; }
        // 대화가 Update 이후에 열려도 다음 물리 프레임부터 즉시 멈춥니다.
        if (IsDialogueOpen) moveInput = 0f;

        float speed = isRunning ? runSpeed : moveSpeed;
        Vector2 velocity = new Vector2(moveInput * speed, rb.linearVelocity.y);

        // 몬스터 머리 위에 올라탄 상태면 옆으로 밀어서 내려오게 함
        if (slideOffTimer > 0f)
        {
            slideOffTimer -= Time.fixedDeltaTime;
            velocity.x = slideOffDirection * Mathf.Max(slideOffMonsterSpeed, Mathf.Abs(velocity.x));
        }

        // 덩굴을 탈 때(중력 0)는 건드리지 않고, 일반 중력일 때만 점프를 더 짧고 즉각적으로 만듦
        if (rb.gravityScale > 0f)
        {
            if (velocity.y < 0f)
                velocity.y += Physics2D.gravity.y * rb.gravityScale * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime;
            else if (velocity.y > 0f && !jumpHeld)
                velocity.y += Physics2D.gravity.y * rb.gravityScale * (lowJumpGravityMultiplier - 1f) * Time.fixedDeltaTime;
        }

        rb.linearVelocity = velocity;
    }

    // 몬스터 위에 서 있으면(몬스터와 닿은 면이 발밑) 몬스터 중심에서 먼 쪽으로 밀어냄
    void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.collider.GetComponentInParent<Monster>() == null) return;

        int count = collision.GetContacts(contactBuffer);
        for (int i = 0; i < count; i++)
        {
            if (contactBuffer[i].normal.y < 0.5f) continue; // 옆이나 아래에서 닿은 건 그대로 둠

            float dx = transform.position.x - collision.collider.bounds.center.x;
            slideOffDirection = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : (facingRight ? 1f : -1f);
            slideOffTimer = 0.1f;
            return;
        }
    }

    void Flip()
    {
        facingRight = !facingRight;
        if (animator != null) animator.SetBool("FacingRight", facingRight);
    }

    // 바로 아래의 실제 바닥 위에 세움 (스폰 지점이 공중에 있어도 떨어지는 자세로 시작하지 않게).
    // 트리거(문·대화 범위 등)와 플레이어 자신은 건너뜀. 바닥을 못 찾으면 false
    public bool SnapToGround(float searchUp = 0.5f, float searchDown = 20f)
    {
        Physics2D.SyncTransforms();
        var col = GetComponent<Collider2D>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        Vector2 origin = (Vector2)transform.position + Vector2.up * searchUp;
        var hits = Physics2D.RaycastAll(origin, Vector2.down, searchDown, groundLayer);
        foreach (var hit in hits)
        {
            if (hit.collider.isTrigger || hit.collider.transform.root == transform.root) continue;
            float feetOffset = col != null ? transform.position.y - col.bounds.min.y : 0f;
            Vector3 pos = transform.position;
            pos.y = hit.point.y + feetOffset + 0.02f;
            transform.position = pos;
            Physics2D.SyncTransforms();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            isGrounded = true;
            wasGrounded = true;
            lowestFallVelocity = 0f;
            if (animator != null) animator.SetBool("IsGrounded", true);
            return true;
        }
        return false;
    }

    public void StopForMenu()
    {
        moveInput = 0f;
        isRunning = false;
        jumpHeld = false;
        coyoteTimer = 0f;
        jumpBufferTimer = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (animator != null)
        {
            animator.SetBool("IsMoving", false);
            animator.SetBool("IsRunning", false);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
    }
}
