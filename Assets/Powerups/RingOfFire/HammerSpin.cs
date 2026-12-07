using UnityEngine;

/// <summary>
/// Orbital ability: a ring of hammers circling the player. Configured by the Orbital powerup effect.
/// The ring's radius follows the Area stat. Evolved (Magnetar Hammers): bigger, faster hammers that
/// keep dragging nearby enemies into the ring.
/// </summary>
public class HammerSpin : MonoBehaviour
{
    const float MAGNET_RANGE_FACTOR = 2.4f;  // of the ring radius
    const float MAGNET_INTERVAL = 0.4f;
    const float MAGNET_FORCE = 4f;
    const float EVOLVED_SPIN_MULTIPLIER = 1.6f;
    const float EVOLVED_HAMMER_SCALE = 1.45f;
    static readonly Color MagnetColor = new Color(0.55f, 0.6f, 1f, 0.35f);

    [SerializeField] GameObject hammerPrefab;
    [SerializeField] float spinSpeed = 180f;

    GameObject[] hammers = new GameObject[0];
    IPlayer owner;
    int hammerCount;
    int hammerDamage;
    float baseRadius;
    float builtRadius;
    bool evolved;
    float magnetTimer;
    readonly System.Collections.Generic.List<Transform> nearby = new System.Collections.Generic.List<Transform>();

    /// <summary>(Re)builds the ring with the given number of hammers, damage and radius.</summary>
    public void Configure(IPlayer player, int count, int damage, float radius)
    {
        owner = player;
        hammerCount = count;
        hammerDamage = damage;
        baseRadius = radius;
        Rebuild();
    }

    public void Evolve()
    {
        evolved = true;
        Rebuild();
    }

    void Rebuild()
    {
        foreach (GameObject hammer in hammers)
        {
            if (hammer != null) Destroy(hammer);
        }

        builtRadius = WeaponTuning.Area(owner, baseRadius);
        hammers = new GameObject[hammerCount];
        for (int i = 0; i < hammerCount; i++)
        {
            float angle = i * Mathf.PI * 2 / hammerCount;
            Vector3 position = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * builtRadius;

            // Parent after spawning so the hammer keeps its prefab world size
            // (the player root is scaled, and Instantiate's parent overload would inherit that).
            GameObject hammer = Instantiate(hammerPrefab, position, Quaternion.identity);
            if (evolved)
            {
                hammer.transform.localScale *= EVOLVED_HAMMER_SCALE;
                if (hammer.TryGetComponent(out SpriteRenderer sr)) sr.color = new Color(0.8f, 0.85f, 1f);
            }
            hammer.transform.SetParent(transform, worldPositionStays: true);
            hammer.GetComponent<Hammer>().Configure(owner, hammerDamage);
            hammers[i] = hammer;
        }
    }

    void Update()
    {
        // Crystal Ball picked since the last build: re-place the ring.
        if (owner != null && !Mathf.Approximately(builtRadius, WeaponTuning.Area(owner, baseRadius))) Rebuild();

        float speed = spinSpeed * (evolved ? EVOLVED_SPIN_MULTIPLIER : 1f);
        foreach (GameObject hammer in hammers)
        {
            if (hammer != null) hammer.transform.RotateAround(transform.position, Vector3.forward, speed * Time.deltaTime);
        }

        if (evolved && owner != null && GameManager.IsPlaying) PullEnemies();
    }

    /// <summary>Magnetar: tug enemies outside the ring toward it so the hammers keep connecting.</summary>
    void PullEnemies()
    {
        magnetTimer -= Time.deltaTime;
        if (magnetTimer > 0f) return;
        magnetTimer = MAGNET_INTERVAL;

        Vector2 center = transform.position;
        CombatQuery.EnemiesInRange(center, builtRadius * MAGNET_RANGE_FACTOR, nearby);
        foreach (Transform enemyTransform in nearby)
        {
            if (!enemyTransform.TryGetComponent(out IEnemy enemy) || !enemy.CanBeKnockedBack) continue;
            Vector2 toCenter = center - (Vector2)enemyTransform.position;
            if (toCenter.magnitude <= builtRadius) continue; // already inside the ring
            enemy.ApplyKnockback(toCenter, MAGNET_FORCE, 0.2f);
        }
        if (nearby.Count > 0) FxUtil.Burst(center, builtRadius * MAGNET_RANGE_FACTOR * 0.5f, MagnetColor, 0.3f, ringOnly: true);
    }
}
