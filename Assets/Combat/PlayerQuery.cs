using UnityEngine;

/// <summary>Finds the current run's player and tests whether enemy attacks reach their hitbox.</summary>
public static class PlayerQuery
{
    static Object cachedObject;
    static Collider2D hitbox;

    public static IPlayer Player
    {
        get
        {
            IPlayer current = GameManager.Instance != null
                ? GameManager.Instance.Player
                : Object.FindAnyObjectByType<VSPlayer>();
            Object currentObject = current as Object;
            if (currentObject == null) return null;

            if (currentObject != cachedObject)
            {
                cachedObject = currentObject;
                hitbox = current.transform.GetComponent<BoxCollider2D>();
            }
            return current;
        }
    }

    /// <summary>Center of the player's hitbox (falls back to their pivot).</summary>
    public static Vector2 Center
    {
        get
        {
            IPlayer player = Player;
            if (player == null) return Vector2.zero;
            return hitbox != null ? (Vector2)hitbox.bounds.center : (Vector2)player.transform.position;
        }
    }

    /// <summary>True if a circle at <paramref name="point"/> touches the living player's hitbox.</summary>
    public static bool IsWithin(Vector2 point, float radius)
    {
        IPlayer player = Player;
        if (player == null || player.Health.IsDead) return false;
        Vector2 closest = hitbox != null ? hitbox.ClosestPoint(point) : (Vector2)player.transform.position;
        return (closest - point).sqrMagnitude <= radius * radius;
    }

    /// <summary>Damages the player if the circle reaches them. Returns true on a hit.</summary>
    public static bool TryHit(Vector2 point, float radius, int damage, float knockback = 0f, float knockbackDuration = 0.15f)
    {
        if (!IsWithin(point, radius)) return false;
        IPlayer player = Player;
        player.TakeDamage(damage);
        if (knockback > 0f) player.ApplyKnockback(Center - point, knockback, knockbackDuration);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        cachedObject = null;
        hitbox = null;
    }
}
