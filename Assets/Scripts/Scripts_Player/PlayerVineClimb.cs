using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class PlayerVineClimb : MonoBehaviour
{
    [Header("Climb Settings")]
    [SerializeField] private float climbSpeed = 3f;
    [SerializeField] private float centerSnapSpeed = 12f;
    [SerializeField] private float exitJumpForce = 8f;
    [SerializeField] private float regrabDelay = 0.3f;
    [SerializeField] private float topExitReach = 0.8f;
    [SerializeField] private float horizontalExitReach = 0.8f;
    [SerializeField] private float blockedClimbClearance = 0.15f;
    [SerializeField] private float topEntrySearchDepth = 5f;
    [SerializeField] private float topEntryHorizontalReach = 0.6f;

    private readonly HashSet<Collider2D> nearbyVines = new HashSet<Collider2D>();
    private readonly HashSet<Collider2D> ignoredVineGroundColliders = new HashSet<Collider2D>();
    private readonly RaycastHit2D[] climbObstructionHits = new RaycastHit2D[8];
    private Collider2D bodyCollider;
    private float regrabAfter;

    private Rigidbody2D rb;
    private PlayerController playerController;
    private Animator animator;
    private ClimbableVine currentVine;
    private float normalGravityScale;
    private float verticalInput;
    private bool isClimbing;
    private bool isEnteringVineFromTop;
    private bool hasClimbingParameter;

    private float GripY => bodyCollider.bounds.min.y + bodyCollider.bounds.size.y * 0.9f;

    public bool IsClimbing => isClimbing;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        foreach (Collider2D candidate in GetComponents<Collider2D>())
            if (candidate.enabled && !candidate.isTrigger) { bodyCollider = candidate; break; }
        playerController = GetComponent<PlayerController>();
        animator = GetComponent<Animator>();
        normalGravityScale = rb.gravityScale;
        hasClimbingParameter = HasAnimatorParameter("IsClimbing");
    }

    private void Update()
    {
        if (SaveSlotWindow.BlocksGameplayInput) { verticalInput = 0f; return; }
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            verticalInput = 0f;
            return;
        }

        verticalInput = 0f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            verticalInput = 1f;
        else if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            verticalInput = -1f;

        if (!isClimbing) RefreshVine();
        if (!isClimbing && verticalInput < 0f && Time.time >= regrabAfter &&
            playerController != null &&
            playerController.enabled && !playerController.InputLocked &&
            !(NPCDialogueMenu.Instance != null && NPCDialogueMenu.Instance.IsOpen) &&
            TryStartTopEntry())
        {
            return;
        }

        if (!isClimbing && Time.time >= regrabAfter && playerController != null &&
            playerController.enabled && !playerController.InputLocked &&
            !(NPCDialogueMenu.Instance != null && NPCDialogueMenu.Instance.IsOpen) &&
            currentVine != null &&
            Mathf.Abs(verticalInput) > 0.01f &&
            CanEnterCurrentVine())
        {
            StartClimbing();
        }

        if (isClimbing && keyboard.spaceKey.wasPressedThisFrame)
        {
            StopClimbing(true);
            regrabAfter = Time.time + regrabDelay;
        }

        if (isClimbing && animator != null)
            animator.speed = Mathf.Abs(verticalInput) > 0.01f ? 1f : 0f;
    }

    private void FixedUpdate()
    {
        if (!isClimbing)
            return;

        if (currentVine == null) { StopClimbing(false); return; }

        if (!isEnteringVineFromTop && verticalInput < 0f && IsBlockedBelow() && IsNearVineBottom())
        {
            StopClimbing(false);
            rb.linearVelocity = Vector2.zero;
            regrabAfter = Time.time + regrabDelay;
            return;
        }

        bool blockedAbove = verticalInput > 0f && IsBlockedAbove();
        if (verticalInput > 0f)
        {
            bool nearVineTop = bodyCollider != null &&
                bodyCollider.bounds.max.y >= currentVine.Bounds.max.y - topExitReach;
            if (currentVine.CanExitAtTop &&
                (nearVineTop || blockedAbove) && TryExitOntoPlatform()) return;
        }

        if (isEnteringVineFromTop)
        {
            float entryHorizontalCorrection = Mathf.Clamp(
                (currentVine.CenterX - rb.position.x) * centerSnapSpeed,
                -centerSnapSpeed,
                centerSnapSpeed);
            rb.linearVelocity = new Vector2(entryHorizontalCorrection, verticalInput < 0f ? -climbSpeed : 0f);

            if (GripY <= currentVine.Bounds.max.y && GripY >= currentVine.Bounds.min.y)
            {
                isEnteringVineFromTop = false;
            }
            return;
        }

        // Continue onto a neighbouring segment only if it also reaches the hands.
        RefreshVine();
        if (currentVine == null) { StopClimbing(false); return; }
        IgnoreGroundAlongCurrentVine();

        // 발 피벗 대신 몸통의 겹침으로 판단하고, 연결된 다른 덩굴도 확인합니다.
        if (bodyCollider == null || !bodyCollider.bounds.Intersects(currentVine.Bounds))
        {
            RefreshVine();
            if (currentVine != null) return;
            StopClimbing(false);
            return;
        }

        float horizontalCorrection = Mathf.Clamp(
            (currentVine.CenterX - rb.position.x) * centerSnapSpeed,
            -centerSnapSpeed,
            centerSnapSpeed
        );

        float verticalSpeed = verticalInput * climbSpeed;
        // If exiting is unsafe (for example, the target overlaps stacked ground
        // tiles), hold below the overhead ground instead of climbing into it.
        if (verticalSpeed > 0f && blockedAbove)
            verticalSpeed = 0f;
        if (verticalSpeed > 0f)
            verticalSpeed = Mathf.Min(verticalSpeed,
                Mathf.Max(0f, currentVine.Bounds.max.y - GripY) / Time.fixedDeltaTime);

        rb.linearVelocity = new Vector2(
            horizontalCorrection,
            verticalSpeed
        );
        if (animator != null) animator.speed = Mathf.Abs(verticalSpeed) > 0.01f ? 1f : 0f;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        ClimbableVine vine = other.GetComponent<ClimbableVine>();
        if (vine == null)
            vine = other.GetComponentInParent<ClimbableVine>();

        if (vine != null) nearbyVines.Add(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.GetComponentInParent<ClimbableVine>() != null) nearbyVines.Add(other);
    }

    private void RefreshVine()
    {
        currentVine = null;
        float nearest = float.PositiveInfinity;
        foreach (Collider2D candidate in nearbyVines)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy ||
                bodyCollider == null || !candidate.bounds.Intersects(bodyCollider.bounds)) continue;
            ClimbableVine vine = candidate.GetComponentInParent<ClimbableVine>();
            if (vine == null || !vine.isActiveAndEnabled) continue;
            if (GripY > vine.Bounds.max.y + 0.03f || GripY < vine.Bounds.min.y) continue;
            float distance = Mathf.Abs(candidate.bounds.center.x - rb.position.x);
            if (distance < nearest || (Mathf.Abs(distance - nearest) < 0.01f &&
                currentVine != null && verticalInput > 0f && vine.Bounds.max.y > currentVine.Bounds.max.y))
            { nearest = distance; currentVine = vine; }
        }
    }

    // Only step onto a nearby, upward-facing surface with enough room for the body.
    private bool TryExitOntoPlatform()
    {
        if (bodyCollider == null || playerController == null || currentVine == null) return false;
        Bounds body = bodyCollider.bounds;
        float visibleTop = currentVine.VisualBounds.max.y;
        float verticalSearchReach = Mathf.Max(topExitReach, visibleTop - body.max.y + topExitReach);
        float direction = playerController.IsFacingRight ? 1f : -1f;
        // Search around the visible vine top as well as the trigger top. Scene colliders
        // can be shorter than the rendered vine, especially where the vine meets a platform.
        float centerX = currentVine.CenterX;
        float reach = body.extents.x + horizontalExitReach;
        float rayTop = Mathf.Max(body.max.y, visibleTop) + topExitReach;
        float rayBottom = body.min.y - topExitReach;
        float rayDistance = rayTop - rayBottom;
        for (int sample = 0; sample <= 12; sample++)
        {
            float offset = sample == 0 ? 0f : ((sample + 1) / 2) * reach / 6f;
            float x = centerX + offset * direction * (sample % 2 == 1 ? 1f : -1f);
            Vector2 origin = new Vector2(x, rayTop);
            foreach (RaycastHit2D hit in Physics2D.RaycastAll(origin, Vector2.down,
                rayDistance, playerController.groundLayer))
            {
                if (hit.collider.isTrigger || hit.collider.attachedRigidbody == rb || hit.normal.y < 0.7f ||
                    hit.point.y < body.min.y - topExitReach ||
                    hit.point.y > body.max.y + verticalSearchReach) continue;
                Vector2 targetCenter = new Vector2(x, hit.point.y + body.extents.y + 0.05f);
                bool blocked = false;
                foreach (Collider2D obstacle in Physics2D.OverlapBoxAll(targetCenter,
                    (Vector2)body.size * 0.98f, 0f))
                {
                    if (!obstacle.isTrigger && obstacle.attachedRigidbody != rb &&
                        !Physics2D.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer) &&
                        !Physics2D.GetIgnoreCollision(bodyCollider, obstacle)) { blocked = true; break; }
                }
                if (blocked) continue;
                // Ground along the vine can be temporarily ignored by Physics2D. Before
                // restoring those collisions, reject destinations embedded in two or
                // more ground tiles so the player cannot be snapped into a tile stack.
                if (HasMultipleGroundTilesAt(targetCenter, (Vector2)body.size * 0.98f))
                    continue;

                // Preserve the body's offset from its root and place its feet on the surface.
                rb.position += targetCenter - (Vector2)body.center;
                StopClimbing(false);
                playerController.StopForMenu();
                rb.linearVelocity = Vector2.zero;
                regrabAfter = Time.time + regrabDelay;
                return true;
            }
        }
        return false;
    }

    private bool HasMultipleGroundTilesAt(Vector2 center, Vector2 size)
    {
        if (playerController == null) return false;

        Bounds destination = new Bounds(center, size);
        int groundCount = 0;
        var countedTilemaps = new HashSet<Tilemap>();

        foreach (Collider2D ground in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            if (ground == null || ground.isTrigger || ground.attachedRigidbody == rb ||
                (playerController.groundLayer.value & (1 << ground.gameObject.layer)) == 0)
                continue;

            TilemapCollider2D tilemapCollider = ground.GetComponent<TilemapCollider2D>();
            if (tilemapCollider == null)
                tilemapCollider = ground.GetComponentInParent<TilemapCollider2D>();

            Tilemap tilemap = tilemapCollider != null
                ? tilemapCollider.GetComponent<Tilemap>() ?? tilemapCollider.GetComponentInParent<Tilemap>()
                : null;

            if (tilemap == null)
            {
                // Non-tilemap ground colliders each count as one ground piece.
                groundCount++;
            }
            else if (countedTilemaps.Add(tilemap))
            {
                groundCount += CountOverlappingGroundTiles(tilemap, destination, 2 - groundCount);
            }

            if (groundCount >= 2) return true;
        }

        return false;
    }

    private static int CountOverlappingGroundTiles(Tilemap tilemap, Bounds destination, int limit)
    {
        if (tilemap == null || limit <= 0) return 0;

        Vector3Int min = tilemap.WorldToCell(destination.min);
        Vector3Int max = tilemap.WorldToCell(destination.max);
        int count = 0;

        // Expand one cell to cover rotated/scaled grid boundaries, then use world
        // bounds to count only tiles that actually overlap the candidate body.
        for (int x = min.x - 1; x <= max.x + 1; x++)
        for (int y = min.y - 1; y <= max.y + 1; y++)
        {
            int zMin = Mathf.Min(min.z, max.z) - 1;
            int zMax = Mathf.Max(min.z, max.z) + 1;
            for (int z = zMin; z <= zMax; z++)
            {
                Vector3Int cell = new Vector3Int(x, y, z);
                if (!tilemap.HasTile(cell) || tilemap.GetColliderType(cell) == Tile.ColliderType.None)
                    continue;

                Bounds tileBounds = GetTileWorldBounds(tilemap, cell);
                const float epsilon = 0.01f;
                if (destination.min.x < tileBounds.max.x - epsilon &&
                    destination.max.x > tileBounds.min.x + epsilon &&
                    destination.min.y < tileBounds.max.y - epsilon &&
                    destination.max.y > tileBounds.min.y + epsilon)
                {
                    count++;
                    if (count >= limit) return count;
                }
            }
        }

        return count;
    }

    private static Bounds GetTileWorldBounds(Tilemap tilemap, Vector3Int cell)
    {
        Vector3 p0 = tilemap.CellToWorld(cell);
        Vector3 px = tilemap.CellToWorld(cell + Vector3Int.right);
        Vector3 py = tilemap.CellToWorld(cell + Vector3Int.up);
        Vector3 pxy = tilemap.CellToWorld(cell + Vector3Int.right + Vector3Int.up);
        Vector3 min = Vector3.Min(Vector3.Min(p0, px), Vector3.Min(py, pxy));
        Vector3 max = Vector3.Max(Vector3.Max(p0, px), Vector3.Max(py, pxy));
        return new Bounds((min + max) * 0.5f, max - min);
    }

    private bool IsBlockedAbove()
    {
        if (bodyCollider == null || playerController == null) return false;

        var filter = new ContactFilter2D();
        filter.SetLayerMask(playerController.groundLayer);
        filter.useTriggers = false;
        int hitCount = bodyCollider.Cast(Vector2.up, filter, climbObstructionHits,
            Mathf.Max(0.08f, blockedClimbClearance));
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = climbObstructionHits[i];
            if (hit.collider != null && hit.normal.y < -0.5f)
                return true;
        }
        return false;
    }

    private bool IsBlockedBelow()
    {
        if (bodyCollider == null || playerController == null) return false;

        var filter = new ContactFilter2D();
        filter.SetLayerMask(playerController.groundLayer);
        filter.useTriggers = false;
        int hitCount = bodyCollider.Cast(Vector2.down, filter, climbObstructionHits, 0.08f);
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = climbObstructionHits[i];
            if (hit.collider != null && hit.normal.y > 0.5f)
                return true;
        }
        return false;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        nearbyVines.Remove(other);
        ClimbableVine vine = other.GetComponent<ClimbableVine>();
        if (vine == null)
            vine = other.GetComponentInParent<ClimbableVine>();

        if (vine == null || vine != currentVine)
            return;

        RefreshVine();
        if (isClimbing && currentVine == null)
            StopClimbing(false);
    }

    private void StartClimbing(bool playClimbingAnimation = true)
    {
        isClimbing = true;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        IgnoreGroundAlongCurrentVine();

        if (playerController != null)
            playerController.enabled = false;

        SetClimbingAnimation(playClimbingAnimation);
    }

    private bool TryStartTopEntry()
    {
        if (bodyCollider == null || playerController == null || topEntrySearchDepth <= 0f)
            return false;

        Bounds body = bodyCollider.bounds;
        float width = body.size.x + topEntryHorizontalReach * 2f;
        Vector2 searchCenter = new Vector2(body.center.x,
            body.min.y - topEntrySearchDepth * 0.5f + 0.05f);
        Vector2 searchSize = new Vector2(width, topEntrySearchDepth + 0.1f);
        ClimbableVine closestVine = null;
        float closestDistance = float.PositiveInfinity;

        // Don't depend on the object's layer here. Some ground-buried vine instances
        // are placed on Default or Ground, but still carry the ClimbableVine marker.
        foreach (Collider2D candidate in Physics2D.OverlapBoxAll(searchCenter, searchSize, 0f))
        {
            if (candidate == null || !candidate.isTrigger || !candidate.enabled) continue;
            ClimbableVine vine = candidate.GetComponent<ClimbableVine>();
            if (vine == null) vine = candidate.GetComponentInParent<ClimbableVine>();
            if (vine == null || !vine.isActiveAndEnabled || !vine.CanEnterFromTop) continue;

            Bounds visible = vine.VisualBounds;
            float horizontalDistance = Mathf.Abs(vine.CenterX - body.center.x);
            float verticalGap = body.min.y - visible.max.y;
            if (horizontalDistance > body.extents.x + topEntryHorizontalReach ||
                // Foliage can extend above the soil and overlap the player's feet.
                // Allow that overlap, while rejecting vines that are clearly above
                // the player or do not extend down to the ground being stood on.
                verticalGap < -body.size.y * 0.75f || verticalGap > topEntrySearchDepth ||
                candidate.bounds.min.y > body.min.y + 0.1f) continue;

            float distance = horizontalDistance + Mathf.Max(0f, verticalGap);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestVine = vine;
            }
        }

        if (closestVine == null) return false;

        currentVine = closestVine;
        Bounds vineBounds = closestVine.Bounds;
        float targetGripY = Mathf.Clamp(vineBounds.max.y - 0.05f, vineBounds.min.y, vineBounds.max.y);
        Vector2 snappedPosition = rb.position;
        snappedPosition.x += closestVine.CenterX - body.center.x;
        snappedPosition.y += targetGripY - GripY;
        rb.position = snappedPosition;
        rb.linearVelocity = Vector2.zero;

        StartClimbing();
        isEnteringVineFromTop = true;
        return true;
    }

    private bool CanEnterCurrentVine()
    {
        if (currentVine == null || bodyCollider == null)
            return false;

        Bounds vineBounds = currentVine.Bounds;
        Bounds playerBounds = bodyCollider.bounds;
        const float endpointTolerance = 0.25f;

        if (verticalInput > 0f &&
            playerBounds.min.y <= vineBounds.min.y + endpointTolerance)
            return currentVine.CanEnterFromBottom;

        if (verticalInput < 0f &&
            playerBounds.max.y >= vineBounds.max.y - endpointTolerance)
            return currentVine.CanEnterFromTop;

        return true;
    }

    private void IgnoreGroundAlongCurrentVine()
    {
        if (!isClimbing || currentVine == null || bodyCollider == null || playerController == null)
            return;

        Bounds vine = currentVine.Bounds;
        Bounds body = bodyCollider.bounds;
        Vector2 corridorSize = new Vector2(
            vine.size.x + body.size.x,
            vine.size.y + body.size.y);

        foreach (Collider2D ground in Physics2D.OverlapBoxAll(
            vine.center, corridorSize, 0f, playerController.groundLayer))
        {
            if (ground == null || ground.isTrigger || ground.attachedRigidbody == rb ||
                Physics2D.GetIgnoreLayerCollision(gameObject.layer, ground.gameObject.layer) ||
                Physics2D.GetIgnoreCollision(bodyCollider, ground))
                continue;

            Physics2D.IgnoreCollision(bodyCollider, ground, true);
            ignoredVineGroundColliders.Add(ground);
        }
    }

    private void RestoreVineGroundCollisions()
    {
        if (bodyCollider != null)
            foreach (Collider2D ground in ignoredVineGroundColliders)
                if (ground != null)
                    Physics2D.IgnoreCollision(bodyCollider, ground, false);

        ignoredVineGroundColliders.Clear();
    }

    private bool IsNearVineBottom()
    {
        if (bodyCollider == null || currentVine == null) return false;
        return bodyCollider.bounds.min.y <= currentVine.Bounds.min.y + 0.2f;
    }

    private void StopClimbing(bool jumpAway)
    {
        isClimbing = false;
        isEnteringVineFromTop = false;
        RestoreVineGroundCollisions();
        rb.gravityScale = normalGravityScale;

        if (animator != null)
            animator.speed = 1f;

        if (playerController != null)
            playerController.enabled = true;

        SetClimbingAnimation(false);

        if (jumpAway)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, exitJumpForce);
    }

    private void OnDisable()
    {
        if (isClimbing)
            StopClimbing(false);
    }

    public void CancelClimbForKnockback()
    {
        if (isClimbing)
            StopClimbing(false);

        // 넉백 직후 재잡기를 잠시 막습니다. 조작기가 다시 켜지기 전에는 잡지 않습니다.
        regrabAfter = Time.time + regrabDelay;
    }

    private void SetClimbingAnimation(bool value)
    {
        if (animator != null && hasClimbingParameter)
            animator.SetBool("IsClimbing", value);
    }

    private bool HasAnimatorParameter(string parameterName)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName)
                return true;
        }

        return false;
    }
}
