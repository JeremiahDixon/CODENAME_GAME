using UnityEngine;

/// <summary>
/// Base for enemies that animate with a SpriteFlipbook instead of an Animator and hurt the player by
/// touching them. Subclasses implement Tick() with their behaviour.
/// </summary>
public abstract class SimpleEnemy : Enemy
{
    [Header("Contact damage")]
    [SerializeField] protected float contactRadius = 0.3f;
    [SerializeField] protected float contactCooldown = 0.8f;

    float contactTimer;

    protected float DistanceToPlayer =>
        playerPos != null ? Vector2.Distance(transform.position, PlayerQuery.Center) : float.MaxValue;

    protected Vector2 DirectionToPlayer =>
        playerPos != null ? (PlayerQuery.Center - (Vector2)transform.position).normalized : Vector2.zero;

    protected override void OnEnable()
    {
        base.OnEnable();
        contactTimer = 0f;
    }

    protected virtual void Update()
    {
        if (!GameManager.IsPlaying || playerPos == null) return;
        if (contactTimer > 0f) contactTimer -= Time.deltaTime;
        // While a swarm or ring steers it, skip its own behaviour (dives, fuses, hops) but still hurt on touch.
        if (IsForcedMoving) TryContactDamage();
        else Tick(Time.deltaTime);
    }

    /// <summary>Per-frame behaviour while gameplay is running and there is a player.</summary>
    protected abstract void Tick(float dt);

    protected void MoveTowards(Vector2 target, float moveSpeed, float dt)
    {
        transform.position = Vector2.MoveTowards(transform.position, target, moveSpeed * dt);
    }

    protected void Move(Vector2 velocity, float dt)
    {
        transform.position += (Vector3)(velocity * dt);
    }

    /// <summary>Hurts the player if touching them and the contact cooldown has passed.</summary>
    protected bool TryContactDamage(int damage, float radius)
    {
        if (contactTimer > 0f) return false;
        if (!PlayerQuery.TryHit(transform.position, radius, damage)) return false;
        contactTimer = contactCooldown;
        return true;
    }

    protected bool TryContactDamage() => TryContactDamage(strength, contactRadius);

    /// <summary>Sets the sprite's alpha without touching its tint (e.g. the freeze colour).</summary>
    protected void SetAlpha(float alpha)
    {
        Color color = spriteRenderer.color;
        color.a = alpha;
        spriteRenderer.color = color;
    }
}
