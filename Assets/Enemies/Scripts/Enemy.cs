using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base enemy: stats from an EnemySO, damage/death, freeze, knockback, separation from other
/// enemies, and returning to whichever pool spawned it.
/// Death is announced through GameEvents.EnemyKilled; the enemy doesn't know about score or UI.
/// </summary>
public class Enemy : MonoBehaviour, IEnemy
{
    protected const string RUNNING = "isRunning";
    const float SOUND_FX_VOLUME = 0.05f;
    const float OFFSCREEN_VIEWPORT_MARGIN = 0.1f;
    const float COMMON_DROP_CHANCE = 15f;   // percent: loot[0]
    const float SECONDARY_DROP_FROM = 50f;  // percent: loot[1] when roll >= this

    [SerializeField] protected EnemySO enemySo;
    [SerializeField] protected AudioClip[] damagedClips;
    [SerializeField] protected LayerMask whatIsPlayer;
    [Tooltip("Radius used to push overlapping enemies apart.")]
    [SerializeField] protected float detectionRadius;
    [SerializeField] protected float separationStrength;
    [SerializeField] protected LayerMask enemyLayer;
    [SerializeField] protected bool canBeKnockedBack = true;
    [Tooltip("Colour of the shards this enemy bursts into when it dies.")]
    [SerializeField] protected Color juiceColor = new Color(1f, 0.92f, 0.82f);

    protected int hp;
    protected int maxHp;
    protected int strength;
    protected float speed;
    protected float currentSpeed;
    protected bool facingRight;

    protected Animator anim;
    protected SpriteRenderer spriteRenderer;
    protected IPlayer player;
    protected Transform playerPos;

    IEnemyPool pool;
    Coroutine freezeRoutine;
    bool dying;
    float vulnerableUntil;
    float vulnerableMultiplier = 1f;

    Vector2 knockbackDirection;
    float knockbackTimeLeft;
    float knockbackSpeed;

    // Forced movement (swarms crossing the screen, rings closing in): the enemy's own movement is
    // paused (currentSpeed 0) and it slides along forcedDirection instead.
    Vector2 forcedDirection;
    float forcedSpeed;
    float forcedTimeLeft;
    bool forcedLeavesScreen;

    Vector3 baseScale;
    EliteAura eliteAura;

    static readonly List<Collider2D> overlapBuffer = new List<Collider2D>();

    public EnemySO Data => enemySo;
    public EnemyLevel Level => enemySo.Level;
    public int ScoreValue => enemySo.ScoreValue;
    public bool CanBeKnockedBack => canBeKnockedBack;
    public bool IsFreezable => enemySo.IsFreezable;
    public int CurrentHp => hp;
    public int MaxHp => maxHp;
    public Color JuiceColor => juiceColor;
    /// <summary>Active and not in the middle of dying.</summary>
    public bool IsAlive => !dying && gameObject.activeInHierarchy;
    /// <summary>True while a freeze effect holds this enemy in place.</summary>
    public bool IsFrozen => freezeRoutine != null;
    /// <summary>XP and score multiplier: above 1 for elites.</summary>
    public float RewardMultiplier { get; private set; } = 1f;
    public bool IsElite => RewardMultiplier > 1f;
    /// <summary>True while a swarm or ring is steering this enemy instead of its own AI.</summary>
    public bool IsForcedMoving => forcedTimeLeft > 0f;

    protected virtual void Awake()
    {
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        Vector3 scale = transform.localScale;
        baseScale = new Vector3(Mathf.Abs(scale.x), scale.y, scale.z);
    }

    /// <summary>Called by whatever spawns the enemy, before it is activated.</summary>
    public void Init(IEnemyPool owner, IPlayer target)
    {
        pool = owner;
        SetTarget(target);
    }

    protected virtual void OnEnable()
    {
        // Scaled when spawned, so enemies already on screen keep the health they came in with.
        maxHp = EnemyScaling.ScaleHealth(enemySo.MaxHp, this is Boss);
        hp = maxHp;
        strength = enemySo.Strength;
        speed = enemySo.RollSpeed();
        currentSpeed = speed;
        dying = false;
        vulnerableUntil = 0f;
        knockbackTimeLeft = 0f;
        freezeRoutine = null;
        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        forcedTimeLeft = 0f;
        RewardMultiplier = 1f;
        transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x) * baseScale.x, baseScale.y, baseScale.z); // undo elite size, keep facing
        if (eliteAura != null) eliteAura.gameObject.SetActive(false);

        if (player == null && GameManager.Instance != null) SetTarget(GameManager.Instance.Player);
    }

    void SetTarget(IPlayer target)
    {
        player = target;
        playerPos = target?.transform;
    }

    protected virtual void FixedUpdate()
    {
        PreventOverlap();

        if (knockbackTimeLeft > 0f)
        {
            transform.position += (Vector3)(knockbackDirection * knockbackSpeed * Time.fixedDeltaTime);
            knockbackTimeLeft -= Time.fixedDeltaTime;
        }

        if (forcedTimeLeft > 0f)
        {
            if (freezeRoutine == null) transform.position += (Vector3)(forcedDirection * forcedSpeed * Time.fixedDeltaTime);
            forcedTimeLeft -= Time.fixedDeltaTime;
            if (forcedTimeLeft <= 0f) EndForcedMove();
        }

        if (IsOffscreen())
        {
            // A swarm that has crossed the screen leaves for good.
            if (forcedLeavesScreen && IsForcedMoving) ReturnToPool();
            else if (RespawnsWhenOffscreen) RespawnOrRelease();
        }
    }

    /// <summary>Overrides this enemy's own movement: it slides along <paramref name="direction"/> at
    /// <paramref name="moveSpeed"/> for <paramref name="seconds"/>, then goes back to normal. With
    /// <paramref name="leavesScreen"/>, it's removed (no kill) when it slides off-screen.</summary>
    public void BeginForcedMove(Vector2 direction, float moveSpeed, float seconds, bool leavesScreen)
    {
        forcedDirection = direction.normalized;
        forcedSpeed = moveSpeed;
        forcedTimeLeft = seconds;
        forcedLeavesScreen = leavesScreen;
        currentSpeed = 0f;
        if (Mathf.Abs(forcedDirection.x) > 0.1f && (forcedDirection.x > 0f) != facingRight) Flip();
    }

    void EndForcedMove()
    {
        forcedTimeLeft = 0f;
        if (freezeRoutine == null) currentSpeed = speed;
    }

    /// <summary>Turns this (just spawned) enemy into an elite: more health, bigger, a golden aura,
    /// more XP and score, and both of its loot drops.</summary>
    public void MakeElite(float healthMultiplier, float rewardMultiplier, float size)
    {
        maxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * healthMultiplier));
        hp = maxHp;
        RewardMultiplier = Mathf.Max(1.01f, rewardMultiplier);
        Vector3 scale = transform.localScale;
        transform.localScale = new Vector3(scale.x * size, scale.y * size, scale.z);
        if (eliteAura == null) eliteAura = EliteAura.Attach(this, spriteRenderer);
        eliteAura.gameObject.SetActive(true);
    }

    /// <summary>Whether this enemy is recycled to the screen edge when it wanders off-screen.</summary>
    protected virtual bool RespawnsWhenOffscreen => true;

    void PreventOverlap()
    {
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer, useTriggers = true };
        Physics2D.OverlapCircle(transform.position, detectionRadius, filter, overlapBuffer);

        foreach (Collider2D other in overlapBuffer)
        {
            if (other.gameObject == gameObject) continue;
            Vector2 directionAway = (transform.position - other.transform.position).normalized;
            transform.position += (Vector3)(directionAway * separationStrength * Time.fixedDeltaTime);
        }
    }

    bool IsOffscreen()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 viewport = cam.WorldToViewportPoint(transform.position);
        return viewport.x < -OFFSCREEN_VIEWPORT_MARGIN || viewport.x > 1f + OFFSCREEN_VIEWPORT_MARGIN
            || viewport.y < -OFFSCREEN_VIEWPORT_MARGIN || viewport.y > 1f + OFFSCREEN_VIEWPORT_MARGIN;
    }

    void RespawnOrRelease()
    {
        if (pool != null) pool.Respawn(this);
    }

    /// <summary>Takes <paramref name="multiplier"/>x damage for <paramref name="seconds"/> (e.g. the Hourglass's Shattered Moment).</summary>
    public void MakeVulnerable(float multiplier, float seconds)
    {
        vulnerableMultiplier = Mathf.Max(1f, multiplier);
        vulnerableUntil = Time.time + seconds;
    }

    public virtual void TakeDamage(int damage)
    {
        if (dying) return;
        if (damage > 0 && Time.time < vulnerableUntil) damage = Mathf.RoundToInt(damage * vulnerableMultiplier);
        if (DevCheats.OneHitKills && !(this is Boss) && damage > 0) damage = Mathf.Max(damage, hp);
        damage = LimitDamage(damage);

        hp -= damage;
        Juice.EnemyHit(this, spriteRenderer, damage);
        if (damagedClips.Length > 0)
        {
            AudioClip clip = damagedClips[Random.Range(0, damagedClips.Length)];
            SoundManager.Instance.PlaySoundEffect(clip, transform, SOUND_FX_VOLUME);
        }
        if (hp <= 0) Die();
    }

    /// <summary>Last chance to cap a hit (after vulnerability). Bosses use it so one big hit can't skip a phase.</summary>
    protected virtual int LimitDamage(int damage) => damage;

    /// <summary>Restores health, up to max (e.g. from a healer enemy).</summary>
    public virtual void Heal(int amount)
    {
        if (dying || amount <= 0) return;
        hp = Mathf.Min(maxHp, hp + amount);
    }

    /// <summary>Removes the enemy without counting it as a kill (no score, loot or kill event), e.g. after it explodes.</summary>
    protected void DespawnWithoutReward()
    {
        if (dying) return;
        dying = true;
        DetachStuckProjectiles();
        ReturnToPool();
    }

    /// <summary>Announces the kill, drops loot and returns the enemy to its pool.</summary>
    protected virtual void Die()
    {
        dying = true;
        GameEvents.RaiseEnemyKilled(this);
        if (IsElite) DropEliteLoot();
        else DropLoot(Random.Range(0f, 100f));
        OnDied();
        DetachStuckProjectiles();
        ReturnToPool();
    }

    /// <summary>Hook for subclasses to reset their own state on death.</summary>
    protected virtual void OnDied() { }

    protected virtual void DropLoot(float roll)
    {
        GameObject[] loot = enemySo.Loot;
        if (loot == null || loot.Length == 0) return;

        // Luck widens both drop windows: loot[0] on low rolls, loot[1] on high rolls.
        float luck = player != null ? player.Stats.Get(StatType.LootChanceMultiplier) : 1f;
        float commonChance = COMMON_DROP_CHANCE * luck;
        float secondaryChance = (100f - SECONDARY_DROP_FROM) * luck;

        if (roll < commonChance)
        {
            SpawnLoot(loot[0]);
        }
        else if (roll >= 100f - secondaryChance && loot.Length > 1)
        {
            SpawnLoot(loot[1]);
        }
    }

    void DropEliteLoot()
    {
        GameObject[] loot = enemySo.Loot;
        if (loot != null) foreach (GameObject prefab in loot) SpawnLoot(prefab);
        Juice.Shards(transform.position, new Color(1f, 0.85f, 0.35f), 40, 6f, 0.16f);
        Juice.Shake(0.35f);
    }

    void SpawnLoot(GameObject prefab)
    {
        if (prefab == null) return;
        if (prefab.GetComponent<HealthPod>() != null)
        {
            // The Ashen Candle stops health pods dropping; otherwise they're rate limited (see HealthPod).
            if (RunSession.Modifiers.noHealthPods || !HealthPod.TryClaimDrop()) return;
        }
        Instantiate(prefab, transform.position, Quaternion.identity);
    }

    void DetachStuckProjectiles()
    {
        foreach (Projectile projectile in GetComponentsInChildren<Projectile>())
        {
            projectile.transform.SetParent(null);
            projectile.gameObject.SetActive(false);
        }
    }

    protected void ReturnToPool()
    {
        if (pool != null) pool.Release(this);
        else gameObject.SetActive(false);
    }

    public void Freeze(float time)
    {
        if (!gameObject.activeInHierarchy) return;
        if (freezeRoutine != null) StopCoroutine(freezeRoutine);
        freezeRoutine = StartCoroutine(FreezeFor(time));
    }

    IEnumerator FreezeFor(float time)
    {
        spriteRenderer.color = Color.blue;
        currentSpeed = 0;
        yield return new WaitForSeconds(time);
        spriteRenderer.color = Color.white;
        currentSpeed = IsForcedMoving ? 0f : speed;
        freezeRoutine = null;
    }

    public void ApplyKnockback(Vector2 direction, float force, float duration)
    {
        knockbackDirection = direction.normalized;
        knockbackSpeed = force;
        knockbackTimeLeft = duration;
    }

    protected void FacePlayer()
    {
        if (playerPos == null) return;
        if (playerPos.position.x > transform.position.x && !facingRight) Flip();
        else if (playerPos.position.x < transform.position.x && facingRight) Flip();
    }

    protected void Flip()
    {
        facingRight = !facingRight;
        Vector3 scale = transform.localScale;
        scale.x *= -1;
        transform.localScale = scale;
    }
}
