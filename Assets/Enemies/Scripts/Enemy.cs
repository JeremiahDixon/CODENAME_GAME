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
    protected bool IsFrozen => freezeRoutine != null;

    protected virtual void Awake()
    {
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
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

        if (RespawnsWhenOffscreen && IsOffscreen()) RespawnOrRelease();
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

        hp -= damage;
        Juice.EnemyHit(this, spriteRenderer, damage);
        if (damagedClips.Length > 0)
        {
            AudioClip clip = damagedClips[Random.Range(0, damagedClips.Length)];
            SoundManager.Instance.PlaySoundEffect(clip, transform, SOUND_FX_VOLUME);
        }
        if (hp <= 0) Die();
    }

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
        DropLoot(Random.Range(0f, 100f));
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

    void SpawnLoot(GameObject prefab)
    {
        if (prefab == null) return;
        // The Ashen Candle stops health pods dropping.
        if (RunSession.Modifiers.noHealthPods && prefab.GetComponent<HealthPod>() != null) return;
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
        currentSpeed = speed;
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
