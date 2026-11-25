using UnityEngine;

/// <summary>A ranged weapon attached to the player (Bow, AxeThrow).</summary>
public interface IWeapon
{
    void EquipProjectile(GameObject projectilePrefab, Sprite weaponSprite);
}
