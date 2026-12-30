using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("체력 설정 (하트 개수 단위)")]
    public int maxHearts = 3;
    public float invincibilityDuration = 1f;

    [Header("부활")]
    [Tooltip("죽은 뒤 이 시간이 지나면 첫 스폰 위치에서 부활 (Die 애니메이션 길이가 약 1.8초)")]
    public float respawnDelay = 2.2f;
    public float respawnInvincibilityDuration = 1.5f;

    [Header("낙사")]
    [Tooltip("씬에서 가장 낮은 바닥(콜라이더)보다 이만큼 더 아래로 떨어지면 죽음")]
    public float fallDeathMargin = 12f;

    public int CurrentHearts { get; private set; }
    public bool IsDead => isDead;

    // 테스트용 HP 무한: 켜 두면 맞거나 떨어져도 하트가 줄지 않음 (피격 연출·넉백은 그대로)
    // 에디터 메뉴 "Dungeon Express/테스트/HP 무한" 또는 플레이 중 F8로 켜고 끔. 정식 빌드에서는 항상 꺼짐
    // 테스트 배포용: 스크립팅 심볼 TEST_INFINITE_HP를 넣고 빌드하면 빌드에서도 켜진 채로 시작 (F8로 끌 수 있음)
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TEST_INFINITE_HP
#if TEST_INFINITE_HP && !UNITY_EDITOR
    public static bool InfiniteHp = true;
#else
    public static bool InfiniteHp;
#endif
#if UNITY_EDITOR
    public const string InfiniteHpPrefKey = "DungeonExpress.Test.InfiniteHp";

    // 플레이를 시작할 때 에디터 메뉴에서 켜 둔 값을 불러옴
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void LoadInfiniteHp() => InfiniteHp = UnityEditor.EditorPrefs.GetBool(InfiniteHpPrefKey, false);
#endif
#else
    public static bool InfiniteHp => false;
#endif

    private const int FireResistReduction = 1; // 화염저항 스크롤이 줄여 주는 하트 수 (임시 수치)

    // UI(하트 아이콘)가 이 이벤트를 구독해서 currentHearts, maxHearts를 받아 갱신하면 됨
    public event Action<int, int> OnHealthChanged;
    public event Action OnDamaged;
    public event Action OnDeath;

    private bool isInvincible;
    private float invincibilityTimer;
    private Animator animator;
    private bool isDead;
    private Vector3 respawnPosition;
    private Vector3 lastGroundedPosition;
    private PlayerController controller;
    private float fallDeathY = float.NegativeInfinity;
    private float originalGravityScale;

    void Awake()
    {
        CurrentHearts = maxHearts;
        animator = GetComponent<Animator>();
        respawnPosition = transform.position;
        lastGroundedPosition = transform.position;
        controller = GetComponent<PlayerController>();
        var body = GetComponent<Rigidbody2D>();
        if (body != null) originalGravityScale = body.gravityScale;
        CalculateFallDeathY();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 씬이 바뀔 때마다 그 씬의 첫 스폰 위치(SpawnPoint)를 부활 위치로 기억
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GameObject spawnPoint = GameObject.Find("SpawnPoint");
        respawnPosition = spawnPoint != null ? spawnPoint.transform.position : transform.position;
        lastGroundedPosition = respawnPosition;

        // 씬이 막 로드된 시점에는 콜라이더 범위가 아직 비어 있을 수 있어서 한 프레임 뒤에 다시 계산
        fallDeathY = float.NegativeInfinity;
        CalculateFallDeathY();
        StartCoroutine(RecalculateFallDeathYNextFrame());
    }

    IEnumerator RecalculateFallDeathYNextFrame()
    {
        yield return null;
        CalculateFallDeathY();
    }

    // 씬에서 가장 낮은 바닥을 기준으로 낙사 높이를 정함
    // 타일맵은 콜라이더가 만들어지기 전에도 알 수 있는 타일 범위(localBounds)를 사용
    void CalculateFallDeathY()
    {
        float lowest = float.PositiveInfinity;

        foreach (var tilemap in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tilemap.GetComponent<TilemapCollider2D>() == null) continue;

            tilemap.CompressBounds();
            Bounds local = tilemap.localBounds;
            if (local.size == Vector3.zero) continue;

            lowest = Mathf.Min(lowest, tilemap.transform.TransformPoint(local.min).y);
        }

        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c is TilemapCollider2D || c is CompositeCollider2D) continue;
            if (c.isTrigger || c.gameObject == gameObject) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            lowest = Mathf.Min(lowest, c.bounds.min.y);
        }

        fallDeathY = float.IsInfinity(lowest) ? float.NegativeInfinity : lowest - fallDeathMargin;
    }

    void Update()
    {
        if (!isDead && controller != null && controller.IsGrounded) lastGroundedPosition = transform.position;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TEST_INFINITE_HP
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
        {
            InfiniteHp = !InfiniteHp;
#if UNITY_EDITOR
            UnityEditor.EditorPrefs.SetBool(InfiniteHpPrefKey, InfiniteHp);
#endif
            Debug.Log($"[테스트] HP 무한 {(InfiniteHp ? "켜짐" : "꺼짐")}");
        }
#endif

        if (!isDead && transform.position.y < fallDeathY)
        {
            FallDeath();
            return;
        }

        if (!isInvincible) return;

        invincibilityTimer -= Time.deltaTime;
        if (invincibilityTimer <= 0f)
        {
            isInvincible = false;
        }
    }

    public void TakeDamage(int amount)
    {
        TakeDamage(amount, DamageCause.Generic);
    }

    // cause에 따라 가방 물품의 특성별 품질 감소가 달라짐 (함정 불 → Fire 등)
    public void TakeDamage(int amount, DamageCause cause)
    {
        if (isDead || isInvincible || CurrentHearts <= 0) return;

        // 화염저항 스크롤: 불 피해를 줄임. 0이 되면 아예 맞지 않은 것으로 봄
        if (cause == DamageCause.Fire)
        {
            var equipment = GetComponent<PlayerEquipment>();
            if (equipment != null && equipment.HasScrollEffect(MagicScrollData.EffectFireResist)) amount -= FireResistReduction;
            if (amount <= 0) return;
        }

        if (InfiniteHp)
        {
            // 하트·물품 품질은 그대로 두고 피격 반응(연출·넉백·무적 시간)만 줌
            OnDamaged?.Invoke();
            AudioManager.Play(Sfx.Hurt);
            isInvincible = true;
            invincibilityTimer = invincibilityDuration;
            return;
        }

        int before = CurrentHearts;
        CurrentHearts = Mathf.Max(0, CurrentHearts - amount);
        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
        OnDamaged?.Invoke();
        ApplyQualityLoss(before - CurrentHearts, cause);

        if (CurrentHearts <= 0)
        {
            Die();
        }
        else
        {
            AudioManager.Play(Sfx.Hurt);
            isInvincible = true;
            invincibilityTimer = invincibilityDuration;
        }
    }

    // 하트를 잃은 만큼 가방 안 물품의 품질을 깎음 (규칙은 QualityRules)
    void ApplyQualityLoss(int heartsLost, DamageCause cause)
    {
        if (heartsLost <= 0) return;

        var inventory = GetComponent<Inventory>();
        if (inventory == null) return;

        inventory.ReduceQuality(item => QualityRules.LossFor(item, heartsLost, cause), cause);
    }

    public void Heal(int amount)
    {
        if (isDead || CurrentHearts <= 0) return;

        CurrentHearts = Mathf.Min(maxHearts, CurrentHearts + amount);
        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
    }

    // 낙사 부활 위치: 떨어지기 전에 있던 맵(구간)에서, 마지막으로 땅을 밟은 곳과 가장 가까운 맵 이동 도착 지점.
    // 맵 이동 지점이 없는 구간이면 그 씬의 시작 위치 (예전에는 어디서 떨어져도 던전 입구로 돌아갔음)
    Vector3 FallRespawnPosition()
    {
        MapArea area = CameraFollow.Instance != null ? CameraFollow.Instance.CurrentArea : null;
        if (area == null) return respawnPosition;

        MapTransitionPoint best = null;
        float bestDistance = float.MaxValue;
        foreach (var point in FindObjectsByType<MapTransitionPoint>(FindObjectsSortMode.None))
        {
            if (point.MapArea != area) continue;
            float distance = Vector2.SqrMagnitude((Vector2)point.ArrivalPoint.position - (Vector2)lastGroundedPosition);
            if (distance < bestDistance) { bestDistance = distance; best = point; }
        }
        return best != null ? best.ArrivalPoint.position : respawnPosition;
    }

    // 맵 밖으로 떨어지면 무적과 상관없이 하트를 하나 잃고 시작 위치로 돌아감.
    // 남은 하트가 없으면 일반 사망과 같이 처리
    void FallDeath()
    {
        int before = CurrentHearts;
        if (!InfiniteHp)
        {
            CurrentHearts = Mathf.Max(0, CurrentHearts - 1);
            OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
        }
        OnDamaged?.Invoke();
        ApplyQualityLoss(before - CurrentHearts, DamageCause.Fall);

        var rb = GetComponent<Rigidbody2D>();

        if (CurrentHearts > 0)
        {
            AudioManager.Play(Sfx.Hurt);
            transform.position = FallRespawnPosition();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
            CameraFollow.Instance?.SnapToTarget(); // 카메라가 떨어진 구간에 남아 있지 않게 부활 위치로 바로 옮김
            isInvincible = true;
            invincibilityTimer = respawnInvincibilityDuration;
            return;
        }

        Die();

        // 계속 추락하지 않도록 그 자리에 멈춰 둠 (부활할 때 중력 복구)
        if (rb != null) rb.gravityScale = 0f;
    }

    void Die()
    {
        isDead = true;
        AudioManager.Play(Sfx.Death);

        if (animator != null)
        {
            // 공중에서 죽으면 IsGrounded=false 때문에 Any State -> Jump 전환이 Die를 덮어쓰므로 미리 정리
            animator.ResetTrigger("Attack");
            animator.SetBool("IsMoving", false);
            animator.SetBool("IsGrounded", true);
            animator.SetTrigger("Die");
        }

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        var controller = GetComponent<PlayerController>();
        if (controller != null) controller.enabled = false;

        var attack = GetComponent<PlayerAttack>();
        if (attack != null) attack.enabled = false;

        OnDeath?.Invoke();
        StartCoroutine(RespawnRoutine());
    }

    IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);

        // 사망 화면(아이템 손실, 사무실 부활)을 맡는 DeathManager가 있으면 거기서 처리하고,
        // 없는 씬(던전만 단독 실행 등)에서는 예전처럼 그 씬의 시작 위치에서 바로 부활
        if (DeathManager.Instance != null)
        {
            yield return DeathManager.Instance.RunDeath(this);
            yield break;
        }

        RespawnAt(respawnPosition);
    }

    // 지정한 위치에서 부활: 하트를 모두 채우고 조작/공격을 다시 켬 (DeathManager가 사무실 위치를 넘겨서 부름)
    public void RespawnAt(Vector3 position)
    {
        transform.position = position;

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        var controller = GetComponent<PlayerController>();
        var attack = GetComponent<PlayerAttack>();
        if (rb != null) rb.gravityScale = originalGravityScale;
        if (controller != null) controller.enabled = true;
        if (attack != null) attack.enabled = true;

        CurrentHearts = maxHearts;
        isDead = false;
        isInvincible = true;
        invincibilityTimer = respawnInvincibilityDuration;

        if (animator != null)
        {
            // Die 상태에서는 나가는 전환이 없어서 직접 Idle로 되돌림
            bool facingRight = controller == null || controller.IsFacingRight;
            animator.ResetTrigger("Die");
            animator.Play(facingRight ? "Idle_R" : "Idle_L", 0, 0f);
        }

        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
    }
}
