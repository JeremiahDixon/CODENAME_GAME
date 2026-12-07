using UnityEngine;

/// <summary>
/// A lobbed bomb: flies in an arc to its target (marked on the ground), then explodes, damaging
/// everything in its blast radius. Moves itself (its Rigidbody2D is not simulated), so it sails over walls.
/// </summary>
public class TinkerBomb : Projectile
{
    [SerializeField] float flightTime = 0.5f;
    [SerializeField] float arcHeight = 1.2f;
    [SerializeField] float blastRadius = 1.3f;
    [SerializeField] float knockbackForce = 3.5f;
    [SerializeField] float spinSpeed = 540f;
    [SerializeField] Color markerColor = new Color(1f, 0.8f, 0.2f, 0.18f);
    [SerializeField] Color blastColor = new Color(1f, 0.7f, 0.25f, 0.85f);
    [Header("Cluster Works (ascension)")]
    [SerializeField] int bomblets = 3;
    [SerializeField] float bombletDamageFraction = 0.4f;
    [SerializeField] float bombletRadiusFraction = 0.55f;
    [SerializeField] float bombletScatter = 1.1f;
    [SerializeField] float bombletDelay = 0.25f;

    BombLobber weapon;
    Vector2 start;
    Vector2 target;
    float elapsed;
    SpriteRenderer marker;

    public void Lob(BombLobber lobber, Vector2 from, Vector2 to)
    {
        weapon = lobber;
        start = from;
        target = to;
        elapsed = 0f;
        ClearMarker();
        marker = FxUtil.Telegraph(target, BlastRadius, markerColor);
    }

    void Update()
    {
        if (!GameManager.IsPlaying || weapon == null) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / flightTime);
        transform.position = Vector2.Lerp(start, target, t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * arcHeight;
        transform.Rotate(Vector3.back * spinSpeed * Time.deltaTime);

        if (t >= 1f) Explode();
    }

    /// <summary>Blast radius after the Tinkerer's ClassAbilityArea bonus.</summary>
    float BlastRadius => blastRadius * (Owner != null ? Mathf.Max(0.1f, Owner.Stats.Get(StatType.ClassAbilityArea)) : 1f);

    void Explode()
    {
        ClearMarker();
        CombatQuery.DamageArea(target, BlastRadius, damage, Owner, knockbackForce, 0.2f);
        FxUtil.Burst(target, BlastRadius, blastColor, 0.3f);
        FxUtil.Burst(target, BlastRadius * 1.15f, new Color(1f, 0.45f, 0.15f, 0.6f), 0.35f, ringOnly: true);
        if (Owner != null && Owner.Stats.IsAscended) SpawnBomblets();
        weapon.Recall(gameObject);
    }

    void SpawnBomblets()
    {
        int bombletDamage = Mathf.Max(1, Mathf.RoundToInt(damage * bombletDamageFraction));
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < bomblets; i++)
        {
            Vector2 offset = Quaternion.Euler(0f, 0f, start + i * 360f / bomblets) * Vector2.right * bombletScatter;
            DelayedBlast.Spawn(target + offset, bombletDelay + i * 0.06f, BlastRadius * bombletRadiusFraction, bombletDamage, Owner, blastColor);
        }
    }

    void ClearMarker()
    {
        if (marker != null) Destroy(marker.gameObject);
        marker = null;
    }

    void OnDisable() => ClearMarker();
}
