using UnityEngine;

/// <summary>
/// Flaming Skull: rushes the player and, once close, lights its fuse (blinking, with the blast area
/// marked on the ground) and explodes. Kill it before it blows, or get out of the circle.
/// Exploding doesn't count as a kill (no score or loot).
/// </summary>
public class FlamingSkull : SimpleEnemy
{
    [Header("Fuse")]
    [SerializeField] float fuseRange = 1.4f;
    [SerializeField] float fuseTime = 0.9f;
    [SerializeField] float blastRadius = 1.6f;
    [SerializeField] float blastKnockback = 6f;
    [Tooltip("Move speed while the fuse burns, as a fraction of normal speed.")]
    [SerializeField] float fuseCreep = 0.25f;
    [SerializeField] Color fuseColor = new Color(1f, 0.45f, 0.2f);
    [SerializeField] Color markerColor = new Color(1f, 0.3f, 0.1f, 0.2f);

    bool fusing;
    float fuseLeft;
    SpriteRenderer marker;
    Vector3 baseScale;

    protected override void Awake()
    {
        base.Awake();
        baseScale = transform.localScale;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        fusing = false;
        transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x) * Mathf.Abs(baseScale.x), baseScale.y, baseScale.z);
    }

    protected override void Tick(float dt)
    {
        if (!fusing)
        {
            if (!IsFrozen)
            {
                MoveTowards(PlayerQuery.Center, currentSpeed, dt);
                FacePlayer();
            }
            if (DistanceToPlayer < fuseRange) LightFuse();
            return;
        }

        if (IsFrozen) return; // Freezing puts the fuse on hold.

        MoveTowards(PlayerQuery.Center, currentSpeed * fuseCreep, dt);
        fuseLeft -= dt;

        float urgency = 1f - fuseLeft / fuseTime;
        float blinkRate = Mathf.Lerp(0.2f, 0.06f, urgency);
        spriteRenderer.color = Mathf.Repeat(fuseLeft, blinkRate) < blinkRate / 2f ? fuseColor : Color.white;
        float pulse = 1f + Mathf.Sin(Time.time * 30f) * 0.08f * urgency;
        transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x) * Mathf.Abs(baseScale.x) * pulse, baseScale.y * pulse, baseScale.z);
        if (marker != null) marker.transform.position = transform.position;

        if (fuseLeft <= 0f) Explode();
    }

    void LightFuse()
    {
        fusing = true;
        fuseLeft = fuseTime;
        marker = FxUtil.Telegraph(transform.position, blastRadius, markerColor);
    }

    void Explode()
    {
        ClearMarker();
        PlayerQuery.TryHit(transform.position, blastRadius, strength, blastKnockback, 0.25f);
        FxUtil.Burst(transform.position, blastRadius, new Color(1f, 0.55f, 0.15f, 0.85f), 0.35f);
        FxUtil.Burst(transform.position, blastRadius * 1.2f, new Color(1f, 0.25f, 0.1f, 0.6f), 0.4f, ringOnly: true);
        spriteRenderer.color = Color.white;
        DespawnWithoutReward();
    }

    void ClearMarker()
    {
        if (marker != null) Destroy(marker.gameObject);
        marker = null;
    }

    protected override void OnDied() => ClearMarker();

    void OnDisable() => ClearMarker();
}
