using UnityEngine;

/// <summary>Shared logic for player attacks hitting enemies and destructible terrain.</summary>
public static class PlayerDamage
{
    public const int CRIT_MULTIPLIER = 2;

    /// <summary>
    /// Damages <paramref name="target"/> if it's an enemy or a Damagable.
    /// Damage is scaled by the attacker's damage multiplier. Knockback pushes the enemy away
    /// from <paramref name="knockbackOrigin"/>.
    /// Rolls a critical hit from the attacker's CritChance stat plus <paramref name="critBonus"/>.
    /// Returns the enemy that was hit, or null if the target wasn't an enemy.
    /// </summary>
    public static IEnemy Apply(GameObject target, int baseDamage, IPlayer attacker,
        Vector2 knockbackOrigin, float knockbackForce, float knockbackDuration, float critBonus = 0f)
    {
        int damage = attacker != null ? attacker.Stats.ScaleDamage(baseDamage) : baseDamage;
        // Four-Leaf Clover (CritChance) and Fate's Edge (critBonus): crits deal double damage.
        float critChance = (attacker != null ? attacker.Stats.Get(StatType.CritChance) : 0f) + critBonus;
        if (critChance > 0f && Random.value < critChance) damage *= CRIT_MULTIPLIER;

        if (target.TryGetComponent(out IEnemy enemy))
        {
            if (enemy.CanBeKnockedBack && knockbackForce > 0f)
            {
                Vector2 direction = (Vector2)target.transform.position - knockbackOrigin;
                enemy.ApplyKnockback(direction, knockbackForce, knockbackDuration);
            }
            enemy.TakeDamage(damage);
            return enemy;
        }

        if (target.TryGetComponent(out Damagable damagable))
        {
            damagable.TakeDamage(damage);
        }
        return null;
    }
}
