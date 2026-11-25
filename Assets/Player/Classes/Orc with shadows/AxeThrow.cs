using UnityEngine;

public class AxeThrow : RangedWeapon
{
    protected override int PoolSize => 30;

    protected override Transform DefaultFirePoint() => transform.GetChild(0);

    protected override void OnLaunch(GameObject projectile)
    {
        if (owner != null && projectile.TryGetComponent(out Axe axe))
        {
            axe.SetThrowOrigin(owner.transform.position);
        }
    }
}
