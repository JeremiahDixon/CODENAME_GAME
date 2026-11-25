using UnityEngine;

/// <summary>
/// Ghast: drifts toward the player, flickering between solid and phased. While phased it's
/// see-through, faster, harmless and immune: attacks pass straight through it (its collider is off).
/// It flickers just before turning solid again, which is the moment to strike.
/// </summary>
public class Ghast : SimpleEnemy
{
    [Header("Phasing")]
    [SerializeField] float solidTime = 2.2f;
    [SerializeField] float phasedTime = 2f;
    [SerializeField] float phasedSpeedMultiplier = 1.7f;
    [SerializeField] float phasedAlpha = 0.25f;
    [SerializeField] float warningTime = 0.5f;

    Collider2D body;
    bool phased;
    float timer;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Collider2D>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SetPhased(false);
        timer = solidTime * Random.Range(0.5f, 1f);
    }

    public override void TakeDamage(int damage)
    {
        if (phased) return;
        base.TakeDamage(damage);
    }

    protected override void Tick(float dt)
    {
        if (IsFrozen) return; // A frozen ghast is stuck in whatever state it was in.

        timer -= dt;
        if (timer <= 0f)
        {
            SetPhased(!phased);
            timer = phased ? phasedTime : solidTime;
        }

        float moveSpeed = currentSpeed * (phased ? phasedSpeedMultiplier : 1f);
        MoveTowards(PlayerQuery.Center, moveSpeed, dt);
        FacePlayer();

        if (phased)
        {
            // Flicker as a warning before solidifying.
            bool warning = timer < warningTime && Mathf.Repeat(timer, 0.12f) < 0.06f;
            SetAlpha(warning ? 0.8f : phasedAlpha);
        }
        else
        {
            SetAlpha(1f);
            TryContactDamage();
        }
    }

    void SetPhased(bool value)
    {
        phased = value;
        if (body != null) body.enabled = !value;
        SetAlpha(value ? phasedAlpha : 1f);
        if (value) FxUtil.Burst(transform.position, 0.45f, new Color(0.7f, 0.8f, 1f, 0.4f), 0.25f, ringOnly: true);
    }
}
