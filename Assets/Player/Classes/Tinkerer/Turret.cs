using UnityEngine;

/// <summary>
/// A sentry deployed by the Tinkerer. Shoots the nearest enemy in range until it winds down.
/// Benefits from the player's attack speed, damage and projectile count.
/// </summary>
public class Turret : MonoBehaviour
{
    [SerializeField] GameObject boltPrefab;
    [SerializeField] float range = 6f;
    [SerializeField] float fireInterval = 0.6f;
    [SerializeField] float boltSpeed = 9f;
    [SerializeField] int boltDamage = 18;
    [SerializeField] float spreadDegrees = 8f;

    const float WIND_DOWN_WARNING = 1.5f;

    IPlayer owner;
    float lifeLeft;
    float cooldown;
    SpriteRenderer spriteRenderer;

    public bool IsActive => gameObject.activeSelf;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Deploy(IPlayer player, float lifetime)
    {
        owner = player;
        lifeLeft = lifetime;
        cooldown = 0.3f;
        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        FxUtil.Burst(transform.position, 0.7f, new Color(1f, 0.85f, 0.4f, 0.6f), 0.25f, ringOnly: true);
    }

    public void Shutdown()
    {
        FxUtil.Burst(transform.position, 0.5f, new Color(0.7f, 0.7f, 0.7f, 0.6f), 0.25f);
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (!GameManager.IsPlaying || owner == null) return;

        float dt = Time.deltaTime;
        lifeLeft -= dt;
        if (lifeLeft <= 0f) { Shutdown(); return; }

        // Blink when about to expire.
        if (spriteRenderer != null && lifeLeft < WIND_DOWN_WARNING)
        {
            spriteRenderer.color = Mathf.Repeat(lifeLeft, 0.25f) < 0.125f ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }

        cooldown -= dt;
        if (cooldown > 0f) return;

        Transform target = CombatQuery.NearestEnemy(transform.position, range);
        if (target == null) { cooldown = 0.15f; return; }

        // Cluster Works (Tinkerer ascension): turrets fire half again as fast.
        cooldown = owner.Stats.ScaleCooldown(fireInterval) / (owner.Stats.IsAscended ? 1.5f : 1f);
        Fire(target.position);
    }

    void Fire(Vector2 targetPosition)
    {
        Vector2 aim = (targetPosition - (Vector2)transform.position).normalized;
        int shots = Mathf.Max(1, owner.Stats[StatType.ProjectileCount].IntValue);
        for (int i = 0; i < shots; i++)
        {
            float angle = (i - (shots - 1) / 2f) * spreadDegrees;
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * aim;
            PrefabPool.Get<PlayerBolt>(boltPrefab, transform.position).Launch(owner, direction * boltSpeed, Mathf.Max(1, Mathf.RoundToInt(boltDamage * owner.Stats.Get(StatType.ClassAbilityDamage))));
        }

        // Face the target (sprites face right by default).
        if (spriteRenderer != null) spriteRenderer.flipX = aim.x < 0f;
    }
}
