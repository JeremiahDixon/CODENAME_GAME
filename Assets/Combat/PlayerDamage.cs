using UnityEngine;

/// <summary>Shared logic for player attacks hitting enemies and destructible terrain.</summary>
public static class PlayerDamage
{
    /// <summary>
    /// Damages <paramref name="target"/> if it's an enemy or a Damagable.
    /// Damage is scaled by the attacker's damage multiplier. Knockback pushes the enemy away
    /// from <paramref name="knockbackOrigin"/>.
    /// Returns the enemy that was hit, or null if the target wasn't an enemy.
    /// </summary>
    public static IEnemy Apply(GameObject target, int baseDamage, IPlayer attacker,
        Vector2 knockbackOrigin, float knockbackForce, float knockbackDuration)
    {
        int damage = attacker != null ? attacker.Stats.ScaleDamage(baseDamage) : baseDamage;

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
