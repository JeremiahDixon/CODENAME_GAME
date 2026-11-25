using UnityEngine;

public interface IPlayer
{
    Transform transform { get; }
    ClassSO Class { get; }
    PlayerStats Stats { get; }
    Health Health { get; }

    void TakeDamage(int amount);
    void Heal(int amount);
    void ApplyKnockback(Vector2 direction, float speed, float duration);

    /// <summary>Swaps the projectile fired by the player's ranged weapon (if they have one).</summary>
    void EquipProjectile(GameObject projectilePrefab, Sprite weaponSprite);

    /// <summary>Adds an orbiting ability (e.g. Hammer Spin), or upgrades it if already present.</summary>
    void SetOrbital(GameObject orbitalPrefab, int count, int damage, float radius);

    /// <summary>Returns the player's ability component of type T, creating it on a child object if needed.</summary>
    T GetOrAddAbility<T>() where T : Component;
}
