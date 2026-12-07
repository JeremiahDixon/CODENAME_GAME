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
    [Tooltip("Berserker's Return (Orc ascension): enemies an axe bounces on to after a hit.")]
    [SerializeField] int ascendedBounces = 3;
    [SerializeField] float bounceRange = 4.5f;
    [SerializeField] float minBounceSpeed = 9f;

    Rigidbody2D rb;
    PolygonCollider2D pickupCollider;
    Vector3 throwOrigin;
    bool landed;
    int bouncesLeft;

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
        bouncesLeft = Owner != null && Owner.Stats.IsAscended ? ascendedBounces : 0;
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
            if (bouncesLeft > 0) Ricochet(target.transform);
        }
        else if (target.CompareTag(TERRAIN_TAG))
        {
            Land();
        }
    }

    /// <summary>Berserker's Return: fly on to the next enemy instead of stopping.</summary>
    void Ricochet(Transform from)
    {
        Transform next = CombatQuery.NearestEnemyExcept(transform.position, bounceRange, from);
        if (next == null) return;
        bouncesLeft--;
        float speed = Mathf.Max(minBounceSpeed, rb.linearVelocity.magnitude);
        rb.linearVelocity = ((Vector2)next.position - (Vector2)transform.position).normalized * speed;
        throwOrigin = transform.position; // a fresh flight distance for each bounce
        FxUtil.Burst(transform.position, 0.4f, new Color(1f, 0.55f, 0.2f, 0.6f), 0.15f, ringOnly: true);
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
