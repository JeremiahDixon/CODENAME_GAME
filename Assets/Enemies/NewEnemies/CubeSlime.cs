using UnityEngine;

/// <summary>
/// Cube Slime: hops toward the player in short bursts. When killed it splits into smaller slimes
/// (set Split Prefab; leave it empty on the smallest size so they stop splitting).
/// </summary>
public class CubeSlime : SimpleEnemy
{
    [Header("Hopping")]
    [SerializeField] float hopInterval = 0.9f;
    [SerializeField] float hopDuration = 0.3f;
    [Tooltip("Speed during a hop, as a multiple of move speed.")]
    [SerializeField] float hopSpeedMultiplier = 3f;
    [SerializeField] float squash = 0.18f;

    [Header("Splitting")]
    [SerializeField] GameObject splitPrefab;
    [SerializeField] int splitCount = 2;
    [SerializeField] float splitKnockback = 4f;

    float hopTimer;
    Vector3 baseScale;

    protected override void Awake()
    {
        base.Awake();
        baseScale = transform.localScale;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        hopTimer = Random.Range(0f, hopInterval);
    }

    protected override void Tick(float dt)
    {
        TryContactDamage();
        if (IsFrozen) return;

        FacePlayer();
        hopTimer -= dt;
        if (hopTimer <= -hopDuration) hopTimer = hopInterval;

        bool hopping = hopTimer <= 0f;
        float stretch = 1f;
        if (hopping)
        {
            MoveTowards(PlayerQuery.Center, currentSpeed * hopSpeedMultiplier, dt);
            stretch = 1f + squash * Mathf.Sin(-hopTimer / hopDuration * Mathf.PI);
        }
        else if (hopTimer < 0.2f)
        {
            stretch = 1f - squash * 0.6f; // crouch before the hop
        }
        transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x) * Mathf.Abs(baseScale.x) / Mathf.Sqrt(stretch),
            baseScale.y * stretch, baseScale.z);
    }

    protected override void OnDied()
    {
        if (splitPrefab == null) return;

        for (int i = 0; i < splitCount; i++)
        {
            float angle = (i + Random.value * 0.5f) * Mathf.PI * 2f / splitCount;
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Enemy child = PrefabPool.Get(splitPrefab, transform.position + (Vector3)(offset * 0.25f), Quaternion.identity)
                .GetComponent<Enemy>();
            child.Init(null, player); // Not owned by the spawner: deactivates when killed and is reused from PrefabPool.
            child.ApplyKnockback(offset, splitKnockback, 0.2f);
        }
        FxUtil.Burst(transform.position, 0.5f, new Color(0.5f, 1f, 0.6f, 0.6f), 0.25f);
    }
}
