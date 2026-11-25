using UnityEngine;

/// <summary>Reaper's weapon: hurls a spectral scythe that arcs out and comes back like a boomerang.</summary>
public class ScytheThrow : RangedWeapon
{
    protected override int PoolSize => 20;

    protected override Transform DefaultFirePoint() => transform.childCount > 0 ? transform.GetChild(0) : transform;

    protected override void OnLaunch(GameObject projectile)
    {
        if (projectile.TryGetComponent(out SpectralScythe scythe)) scythe.Throw(this, transform.right);
    }
}
