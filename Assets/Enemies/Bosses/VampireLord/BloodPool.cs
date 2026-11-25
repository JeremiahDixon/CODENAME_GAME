using UnityEngine;

/// <summary>
/// A pool of blood that seeps up from the ground (marked first), then hurts the player every tick
/// while they stand in it, before drying up. Created in code with <see cref="Spawn"/>.
/// </summary>
public class BloodPool : MonoBehaviour
{
    static readonly Color WarningColor = new Color(0.8f, 0.05f, 0.1f, 0.15f);
    static readonly Color PoolColor = new Color(0.55f, 0f, 0.05f, 0.55f);

    float radius;
    float warnLeft;
    float lifeLeft;
    float tickInterval;
    float tickTimer;
    int damage;
    SpriteRenderer pool;

    public static BloodPool Spawn(Vector2 position, float radius, float warnTime, float duration, int damagePerTick, float tickInterval)
    {
        SpriteRenderer marker = FxUtil.Telegraph(position, radius, WarningColor);
        BloodPool bloodPool = marker.gameObject.AddComponent<BloodPool>();
        bloodPool.name = "BloodPool";
        bloodPool.pool = marker;
        bloodPool.radius = radius;
        bloodPool.warnLeft = warnTime;
        bloodPool.lifeLeft = duration;
        bloodPool.damage = damagePerTick;
        bloodPool.tickInterval = tickInterval;
        marker.transform.localScale = Vector3.one * radius * 0.6f;
        return bloodPool;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;
        float dt = Time.deltaTime;

        if (warnLeft > 0f)
        {
            warnLeft -= dt;
            transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.one * radius * 2f, radius * 4f * dt);
            if (warnLeft <= 0f)
            {
                transform.localScale = Vector3.one * radius * 2f;
                pool.color = PoolColor;
                FxUtil.Burst(transform.position, radius, new Color(0.8f, 0.05f, 0.1f, 0.6f), 0.25f, ringOnly: true);
            }
            return;
        }

        lifeLeft -= dt;
        if (lifeLeft < 1f)
        {
            Color color = pool.color;
            color.a = PoolColor.a * Mathf.Clamp01(lifeLeft);
            pool.color = color;
        }
        if (lifeLeft <= 0f) { Destroy(gameObject); return; }

        tickTimer -= dt;
        if (tickTimer <= 0f && PlayerQuery.IsWithin(transform.position, radius * 0.85f))
        {
            tickTimer = tickInterval;
            PlayerQuery.TryHit(transform.position, radius, damage);
        }
    }
}
