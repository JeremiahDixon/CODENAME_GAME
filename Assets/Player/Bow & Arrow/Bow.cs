using UnityEngine;

public class Bow : RangedWeapon
{
    const string LEGACY_WEAPON_GRAPHIC_NAME = "SetLWeaponBowGFX";

    protected override int PoolSize => 40;

    protected override Transform DefaultFirePoint() => transform.GetChild(1);

    protected override void Awake()
    {
        base.Awake();
        if (weaponGraphic == null) weaponGraphic = FindLegacyWeaponGraphic();
    }

    protected override void OnLaunch(GameObject projectile)
    {
        // Arrows disable their collider when they stick into something.
        projectile.GetComponent<BoxCollider2D>().enabled = true;
    }

    SpriteRenderer FindLegacyWeaponGraphic()
    {
        Transform root = owner != null ? owner.transform : transform.root;
        foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.name == LEGACY_WEAPON_GRAPHIC_NAME) return renderer;
        }
        return null;
    }
}
