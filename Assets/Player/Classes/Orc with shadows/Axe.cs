using UnityEngine;

/// <summary>
/// Thrown axe: spins and damages enemies until it hits terrain or travels its max distance,
/// then stops and becomes solid so the Orc can pick it back up.
/// </summary>
public class Axe : Projectile
{
    const string TERRAIN_TAG = "Terrain";
    const int SPIN_SPEED = 1080;

    [SerializeField] float knockbackForce = 2f;
    [SerializeField] float knockbackDuration = 0.15f;
    [SerializeField] float maxDistance = 3.5f;

    Rigidbody2D rb;
    PolygonCollider2D pickupCollider;
    Vector3 throwOrigin;
    bool landed;

    protected override void Awake()
    {
        base.Awake();
        rb = GetComponent<Rigidbody2D>();
        pickupCollider = GetComponent<PolygonCollider2D>();
    }

    void OnDisable()
    {
        landed = false;
        pickupCollider.enabled = false;
        rb.constraints = RigidbodyConstraints2D.None;
        rb.bodyType = RigidbodyType2D.Dynamic;
    }

    public void SetThrowOrigin(Vector3 origin)
    {
        throwOrigin = origin;
    }

    void Update()
    {
        if (landed) return;

        transform.Rotate(Vector3.back * SPIN_SPEED * Time.deltaTime);
        if (Vector3.Distance(throwOrigin, transform.position) >= maxDistance) Land();
    }

    void OnCollisionEnter2D(Collision2D other)
    {
        if (landed) return;

        GameObject target = other.gameObject;
        if (target.TryGetComponent(out IEnemy _) || target.TryGetComponent(out Damagable _))
        {
            PlayerDamage.Apply(target, damage, Owner, OwnerPosition, knockbackForce, knockbackDuration);
        }
        else if (target.CompareTag(TERRAIN_TAG))
        {
            Land();
        }
    }

    void Land()
    {
        landed = true;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;
        pickupCollider.enabled = true;
    }
}
