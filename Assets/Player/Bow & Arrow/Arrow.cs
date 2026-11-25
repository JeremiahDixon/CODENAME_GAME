using UnityEngine;

/// <summary>Arrow that sticks into whatever it hits, damaging enemies and destructible terrain.</summary>
public class Arrow : Projectile
{
    const string TERRAIN_TAG = "Terrain";

    protected float knockbackForce = 2f;
    protected float knockbackDuration = 0.15f;
    protected Rigidbody2D rb;
    Collider2D hitCollider;

    protected override void Awake()
    {
        base.Awake();
        rb = GetComponent<Rigidbody2D>();
        hitCollider = GetComponent<BoxCollider2D>();
    }

    void OnCollisionEnter2D(Collision2D other)
    {
        GameObject target = other.gameObject;
        bool isEnemy = target.TryGetComponent(out IEnemy _);
        bool isDamagable = !isEnemy && target.TryGetComponent(out Damagable _);
        if (!isEnemy && !isDamagable && !target.CompareTag(TERRAIN_TAG)) return;

        StickInto(other.transform);
        if (!isEnemy && !isDamagable) return;

        IEnemy enemy = PlayerDamage.Apply(target, damage, Owner, OwnerPosition, knockbackForce, knockbackDuration);
        if (enemy != null && target.activeInHierarchy) OnHitEnemy(enemy);
    }

    void StickInto(Transform target)
    {
        rb.linearVelocity = Vector2.zero;
        hitCollider.enabled = false;
        transform.SetParent(target);
    }

    /// <summary>Called after damaging an enemy that survived the hit.</summary>
    protected virtual void OnHitEnemy(IEnemy enemy) { }
}
