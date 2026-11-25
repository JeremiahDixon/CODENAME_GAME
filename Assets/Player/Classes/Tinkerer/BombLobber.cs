using UnityEngine;

/// <summary>
/// Tinkerer's weapon: lobs bombs in an arc that land at the cursor (or a fixed distance along the
/// right stick) and explode. Extra projectiles from powerups scatter around the target.
/// </summary>
public class BombLobber : RangedWeapon
{
    [Header("Lob")]
    [SerializeField] float maxThrowDistance = 5f;
    [SerializeField] float minThrowDistance = 1.2f;
    [SerializeField] float gamepadThrowDistance = 3.5f;
    [SerializeField] float extraBombScatter = 0.9f;

    int volleyIndex;
    float lastLaunchTime;

    protected override int PoolSize => 24;

    protected override Transform DefaultFirePoint() => transform.childCount > 0 ? transform.GetChild(0) : transform;

    protected override void OnLaunch(GameObject projectile)
    {
        if (!projectile.TryGetComponent(out TinkerBomb bomb)) return;

        Vector2 from = firePoint.position;
        float distance = gamepadThrowDistance;
        if (aimWorldPoint.HasValue)
        {
            distance = Mathf.Clamp(Vector2.Distance(from, aimWorldPoint.Value), minThrowDistance, maxThrowDistance);
        }
        Vector2 target = from + (Vector2)transform.right * distance;

        // Follow-up bombs in the same volley land around the first one instead of on top of it.
        if (Time.time - lastLaunchTime < 0.5f) volleyIndex++;
        else volleyIndex = 0;
        lastLaunchTime = Time.time;
        if (volleyIndex > 0) target += Random.insideUnitCircle.normalized * extraBombScatter;

        bomb.Lob(this, from, target);
    }
}
