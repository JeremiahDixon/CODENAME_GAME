using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared numbers for powerup weapons: Hourglass speeds them all up, Crystal Ball grows their areas.</summary>
public static class WeaponTuning
{
    /// <summary>Seconds between attacks after the owner's Attack Speed.</summary>
    public static float Interval(IPlayer owner, float baseSeconds) =>
        owner != null ? owner.Stats.ScaleCooldown(baseSeconds) : baseSeconds;

    /// <summary>Radius after the owner's Area multiplier.</summary>
    public static float Area(IPlayer owner, float baseRadius) =>
        owner != null ? baseRadius * owner.Stats.AreaMultiplier : baseRadius;

    /// <summary>Extra copies from Double Projectile (ProjectileCount above 1).</summary>
    public static int ExtraProjectiles(IPlayer owner) =>
        owner != null ? Mathf.Max(0, owner.Stats[StatType.ProjectileCount].IntValue - 1) : 0;

    /// <summary>Scale that draws <paramref name="sprite"/> <paramref name="worldSize"/> units wide.</summary>
    public static float ScaleFor(Sprite sprite, float worldSize)
    {
        if (sprite == null) return worldSize;
        float width = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        return width > 0.0001f ? worldSize / width : worldSize;
    }
}

/// <summary>
/// A damaging patch on the ground (Holy Water puddles, Cataclysm fire, Eternal Tempest static). Ticks
/// area damage, optionally heals the player standing in it, then fades. Code-only: needs no prefab.
/// </summary>
public class GroundHazard : MonoBehaviour
{
    const float FADE_SECONDS = 0.35f;
    const float HEAL_COOLDOWN = 0.5f; // shared by every hazard, so overlapping puddles don't stack heals

    static float nextHealTime;

    IPlayer owner;
    float radius;
    int damage;
    float tick;
    float timer;
    float life;
    float duration;
    int healPerTick;
    SpriteRenderer fill, edge;
    Color fillColor, edgeColor;
    readonly List<SpriteRenderer> extras = new List<SpriteRenderer>();

    public static GroundHazard Spawn(Vector2 position, float radius, int damagePerTick, float tickSeconds, float seconds,
        IPlayer owner, Color color, string flipbookSheet = null, int healPerTick = 0)
    {
        var go = new GameObject("GroundHazard");
        go.transform.position = position;
        var hazard = go.AddComponent<GroundHazard>();
        hazard.Init(radius, damagePerTick, tickSeconds, seconds, owner, color, flipbookSheet, healPerTick);
        return hazard;
    }

    void Init(float r, int dmg, float tickSeconds, float seconds, IPlayer player, Color color, string sheet, int heal)
    {
        owner = player;
        radius = r;
        damage = dmg;
        tick = Mathf.Max(0.1f, tickSeconds);
        timer = 0.05f;
        duration = life = Mathf.Max(0.2f, seconds);
        healPerTick = heal;
        fillColor = color;
        edgeColor = new Color(color.r, color.g, color.b, Mathf.Min(0.3f, color.a * 2f));

        fill = FxUtil.CreateSprite("Fill", FxUtil.Circle, transform.position, radius * 2f, fillColor, FxUtil.GROUND_LAYER, -14);
        fill.transform.SetParent(transform, true);
        edge = FxUtil.CreateSprite("Edge", FxUtil.Ring, transform.position, radius * 2f, edgeColor, FxUtil.GROUND_LAYER, -13);
        edge.transform.SetParent(transform, true);

        if (!string.IsNullOrEmpty(sheet))
        {
            int flames = Mathf.Clamp(Mathf.RoundToInt(radius * 3f), 2, 6);
            for (int i = 0; i < flames; i++)
            {
                Vector2 offset = Random.insideUnitCircle * radius * 0.6f;
                SpriteRenderer flame = FxUtil.CreateSprite("Flame", null, (Vector2)transform.position + offset, 1f, Color.white, FxUtil.GROUND_LAYER, -12);
                flame.transform.SetParent(transform, true);
                flame.transform.localScale = Vector3.one * 3f;
                flame.gameObject.AddComponent<SpriteFlipbook>().Configure(sheet, 0, -1, 10f + i);
                extras.Add(flame);
            }
        }
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        float fade = Mathf.Clamp01(life / FADE_SECONDS) * Mathf.Clamp01((duration - life) / 0.12f);
        fill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * fade);
        edge.color = new Color(edgeColor.r, edgeColor.g, edgeColor.b, edgeColor.a * fade);
        foreach (SpriteRenderer flame in extras) if (flame != null) flame.color = new Color(1f, 1f, 1f, fade);

        timer -= dt;
        if (timer > 0f) return;
        timer = tick;

        if (damage > 0) CombatQuery.DamageArea(transform.position, radius, damage, owner);

        if (healPerTick > 0 && owner != null && Time.time >= nextHealTime && !owner.Health.IsDead
            && owner.Health.Current < owner.Health.Max
            && ((Vector2)owner.transform.position - (Vector2)transform.position).sqrMagnitude <= radius * radius)
        {
            nextHealTime = Time.time + HEAL_COOLDOWN;
            owner.Heal(healPerTick);
        }
    }
}

/// <summary>
/// A code-only projectile for powerup weapons: flies straight or homes in, hits what it touches
/// (piercing a few targets), can freeze, and calls back when it ends so evolutions can add blasts.
/// </summary>
public class AbilityProjectile : MonoBehaviour
{
    IPlayer owner;
    int damage;
    Vector2 velocity;
    float speed;
    Transform homingTarget;
    float turnRate;
    float life;
    float hitRadius;
    int hitsLeft;
    float critBonus;
    float freezeChance;
    float freezeSeconds;
    float spinSpeed;
    float facingOffset;
    bool faceVelocity;
    float knockback;
    readonly HashSet<GameObject> alreadyHit = new HashSet<GameObject>();

    /// <summary>Called with the hit position each time it damages something.</summary>
    public System.Action<Vector2> Hit;
    /// <summary>Called with its position when it runs out of time or hits.</summary>
    public System.Action<Vector2> Ended;

    public static AbilityProjectile Spawn(Sprite sprite, Vector2 position, float worldSize, Color tint, IPlayer owner,
        Vector2 direction, float speed, int damage, float lifetime, float hitRadius = 0.3f, int targets = 1)
    {
        SpriteRenderer renderer = FxUtil.CreateSprite("AbilityProjectile", sprite != null ? sprite : FxUtil.Circle,
            position, 1f, tint, FxUtil.OVERLAY_LAYER, 12);
        renderer.transform.localScale = Vector3.one * WeaponTuning.ScaleFor(renderer.sprite, worldSize);
        var projectile = renderer.gameObject.AddComponent<AbilityProjectile>();
        projectile.owner = owner;
        projectile.speed = speed;
        projectile.velocity = direction.normalized * speed;
        projectile.damage = damage;
        projectile.life = lifetime;
        projectile.hitRadius = hitRadius;
        projectile.hitsLeft = Mathf.Max(1, targets);
        return projectile;
    }

    public AbilityProjectile Homing(Transform target, float turn)
    {
        homingTarget = target;
        turnRate = turn;
        return this;
    }

    public AbilityProjectile Spin(float degreesPerSecond)
    {
        spinSpeed = degreesPerSecond;
        return this;
    }

    /// <summary>Points the sprite along its flight; <paramref name="spriteAngle"/> is the angle the art faces at rest.</summary>
    public AbilityProjectile FaceFlight(float spriteAngle)
    {
        faceVelocity = true;
        facingOffset = spriteAngle;
        return this;
    }

    public AbilityProjectile Freezing(float chance, float seconds)
    {
        freezeChance = chance;
        freezeSeconds = seconds;
        return this;
    }

    public AbilityProjectile Crit(float bonus)
    {
        critBonus = bonus;
        return this;
    }

    public AbilityProjectile Knockback(float force)
    {
        knockback = force;
        return this;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { End(); return; }

        if (homingTarget != null)
        {
            if (!CombatQuery.IsAliveTarget(homingTarget)) homingTarget = null;
            else
            {
                Vector2 desired = ((Vector2)homingTarget.position - (Vector2)transform.position).normalized * speed;
                velocity = Vector2.Lerp(velocity, desired, turnRate * dt).normalized * speed;
            }
        }

        transform.position += (Vector3)(velocity * dt);
        if (faceVelocity && velocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - facingOffset);
        else if (spinSpeed != 0f)
            transform.Rotate(0f, 0f, spinSpeed * dt);

        GameObject target = CombatQuery.FirstTarget(transform.position, hitRadius, alreadyHit);
        if (target == null) return;

        alreadyHit.Add(target);
        Vector2 origin = (Vector2)transform.position - velocity.normalized * 0.5f;
        IEnemy enemy = PlayerDamage.Apply(target, damage, owner, origin, knockback, 0.12f, critBonus);
        if (enemy != null && freezeChance > 0f && enemy.IsFreezable && target.activeInHierarchy && Random.value < freezeChance)
        {
            float bonus = owner != null ? owner.Stats.Get(StatType.FreezeTimeBonus) : 0f;
            enemy.Freeze(freezeSeconds + bonus);
        }
        Hit?.Invoke(transform.position);

        hitsLeft--;
        if (hitsLeft <= 0) End();
    }

    void End()
    {
        Ended?.Invoke(transform.position);
        Ended = null;
        Destroy(gameObject);
    }
}

/// <summary>A marked blast that goes off after a short delay (Cluster Works bomblets).</summary>
public class DelayedBlast : MonoBehaviour
{
    IPlayer owner;
    float delay;
    float radius;
    int damage;
    Color color;
    SpriteRenderer marker;

    public static void Spawn(Vector2 position, float delaySeconds, float radius, int damage, IPlayer owner, Color color)
    {
        var go = new GameObject("DelayedBlast");
        go.transform.position = position;
        var blast = go.AddComponent<DelayedBlast>();
        blast.owner = owner;
        blast.delay = delaySeconds;
        blast.radius = radius;
        blast.damage = damage;
        blast.color = color;
        blast.marker = FxUtil.Telegraph(position, radius, new Color(color.r, color.g, color.b, 0.15f));
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;
        delay -= Time.deltaTime;
        if (delay > 0f) return;

        if (marker != null) Destroy(marker.gameObject);
        CombatQuery.DamageArea(transform.position, radius, damage, owner, 2f, 0.15f);
        FxUtil.Burst(transform.position, radius, color, 0.25f);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (marker != null) Destroy(marker.gameObject);
    }
}
