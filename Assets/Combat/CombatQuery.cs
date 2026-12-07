using System.Collections.Generic;
using UnityEngine;

/// <summary>Area damage and target finding for player abilities.</summary>
public static class CombatQuery
{
    const string ENEMY_LAYER = "Enemy";

    static readonly List<Collider2D> buffer = new List<Collider2D>();
    static readonly HashSet<GameObject> seen = new HashSet<GameObject>();
    static int enemyMask = -1;

    public static int EnemyMask => enemyMask >= 0 ? enemyMask : enemyMask = LayerMask.GetMask(ENEMY_LAYER);

    static ContactFilter2D EnemyFilter => new ContactFilter2D { useLayerMask = true, layerMask = EnemyMask, useTriggers = true };

    /// <summary>
    /// Damages every enemy and Damagable within <paramref name="radius"/>, scaled by the owner's damage
    /// multiplier. Returns how many targets were hit.
    /// </summary>
    public static int DamageArea(Vector2 center, float radius, int baseDamage, IPlayer owner,
        float knockbackForce = 0f, float knockbackDuration = 0.15f)
    {
        Physics2D.OverlapCircle(center, radius, EnemyFilter, buffer);
        // Copy first: a kill can trigger other effects that run their own queries.
        Collider2D[] hits = buffer.ToArray();
        seen.Clear();
        int count = 0;
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            GameObject target = hit.gameObject;
            if (!seen.Add(target) || !target.activeInHierarchy) continue;
            if (!target.TryGetComponent(out IEnemy _) && !target.TryGetComponent(out Damagable _)) continue;

            PlayerDamage.Apply(target, baseDamage, owner, center, knockbackForce, knockbackDuration);
            count++;
        }
        return count;
    }

    /// <summary>Damages each target in the area that isn't in <paramref name="alreadyHit"/>, adding it there.</summary>
    public static void DamageAreaOnce(Vector2 center, float radius, int baseDamage, IPlayer owner, HashSet<GameObject> alreadyHit,
        float knockbackForce = 0f, float knockbackDuration = 0.15f)
    {
        Physics2D.OverlapCircle(center, radius, EnemyFilter, buffer);
        Collider2D[] hits = buffer.ToArray();
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            GameObject target = hit.gameObject;
            if (!target.activeInHierarchy || alreadyHit.Contains(target)) continue;
            if (!target.TryGetComponent(out IEnemy _) && !target.TryGetComponent(out Damagable _)) continue;

            alreadyHit.Add(target);
            PlayerDamage.Apply(target, baseDamage, owner, center, knockbackForce, knockbackDuration);
        }
    }

    /// <summary>A living target within <paramref name="radius"/> that isn't in <paramref name="exclude"/>, or null.</summary>
    public static GameObject FirstTarget(Vector2 center, float radius, HashSet<GameObject> exclude)
    {
        Physics2D.OverlapCircle(center, radius, EnemyFilter, buffer);
        foreach (Collider2D hit in buffer)
        {
            if (!IsTargetable(hit)) continue;
            if (exclude != null && exclude.Contains(hit.gameObject)) continue;
            return hit.gameObject;
        }
        return null;
    }

    /// <summary>Nearest living enemy within range that isn't <paramref name="except"/>, or null.</summary>
    public static Transform NearestEnemyExcept(Vector2 from, float range, Transform except)
    {
        Physics2D.OverlapCircle(from, range, EnemyFilter, buffer);
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Collider2D hit in buffer)
        {
            if (!IsTargetable(hit) || hit.transform == except) continue;
            float distance = ((Vector2)hit.transform.position - from).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = hit.transform;
            }
        }
        return best;
    }

    /// <summary>Nearest living enemy within range, or null.</summary>
    public static Transform NearestEnemy(Vector2 from, float range)
    {
        Physics2D.OverlapCircle(from, range, EnemyFilter, buffer);
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Collider2D hit in buffer)
        {
            if (!IsTargetable(hit)) continue;
            float distance = ((Vector2)hit.transform.position - from).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = hit.transform;
            }
        }
        return best;
    }

    /// <summary>Fills <paramref name="results"/> with living enemies within range (unordered).</summary>
    public static void EnemiesInRange(Vector2 from, float range, List<Transform> results)
    {
        results.Clear();
        Physics2D.OverlapCircle(from, range, EnemyFilter, buffer);
        foreach (Collider2D hit in buffer)
        {
            if (IsTargetable(hit) && !results.Contains(hit.transform)) results.Add(hit.transform);
        }
    }

    public static bool IsAliveTarget(Transform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        return !target.TryGetComponent(out Enemy enemy) || enemy.IsAlive;
    }

    /// <summary>Living enemies, plus destructibles on the enemy layer (e.g. a boss's ward coffins).</summary>
    static bool IsTargetable(Collider2D hit)
    {
        if (hit == null || !hit.enabled) return false;
        if (hit.TryGetComponent(out Enemy enemy)) return enemy.IsAlive;
        return hit.TryGetComponent(out IEnemy _) || hit.TryGetComponent(out Damagable _);
    }
}
