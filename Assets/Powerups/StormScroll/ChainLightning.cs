using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Storm Scroll ability: every few seconds, lightning strikes the nearest enemy and arcs to the
/// next nearest, up to a number of targets. Added to the player at runtime by the ChainLightning
/// powerup effect; draws its bolt with a LineRenderer so it needs no prefab.
/// Evolved (Eternal Tempest): strikes twice as often, forks into a second chain, and leaves a
/// crackling static field where each chain ends.
/// </summary>
public class ChainLightning : MonoBehaviour
{
    const float BOLT_VISIBLE_TIME = 0.12f;
    const float BOLT_WIDTH = 0.06f;
    const float RETRY_DELAY = 0.25f; // when nothing is in range, check again soon instead of waiting a full interval
    const string LINE_SHADER = "Sprites/Default"; // always included in builds (Graphics settings)

    static readonly Color BoltStartColor = new Color(0.55f, 0.85f, 1f);
    static readonly Color BoltEndColor = Color.white;
    static readonly Color StaticColor = new Color(0.45f, 0.75f, 1f, 0.1f);
    const float EVOLVED_INTERVAL_MULTIPLIER = 0.5f;
    const float STATIC_RADIUS = 1.1f;
    const float STATIC_SECONDS = 1.6f;
    const float STATIC_TICK = 0.3f;
    const float STATIC_DAMAGE_FRACTION = 0.25f;

    IPlayer owner;
    int maxTargets;
    int damage;
    float arcRange;
    float interval;
    float cooldown;
    float boltTimeLeft;

    LineRenderer bolt;
    LineRenderer forkBolt;
    bool evolved;
    readonly List<Collider2D> overlap = new List<Collider2D>();
    readonly List<GameObject> chain = new List<GameObject>();
    readonly HashSet<IEnemy> struck = new HashSet<IEnemy>();
    readonly List<Vector3> boltPoints = new List<Vector3>();

    /// <param name="targets">Enemies hit per strike, including the first.</param>
    /// <param name="range">Max distance from the player to the first target, and between targets.</param>
    /// <param name="secondsBetweenStrikes">Time between strikes.</param>
    public void Configure(IPlayer player, int targets, int damagePerHit, float range, float secondsBetweenStrikes)
    {
        owner = player;
        maxTargets = Mathf.Max(1, targets);
        damage = damagePerHit;
        arcRange = range;
        interval = Mathf.Max(0.1f, secondsBetweenStrikes);
        cooldown = Mathf.Min(cooldown, interval);

        if (bolt == null) bolt = CreateBoltRenderer(gameObject);
    }

    public void Evolve()
    {
        evolved = true;
        if (forkBolt == null)
        {
            var child = new GameObject("ForkBolt");
            child.transform.SetParent(transform, false);
            forkBolt = CreateBoltRenderer(child);
        }
    }

    LineRenderer CreateBoltRenderer(GameObject host)
    {
        LineRenderer bolt = host.AddComponent<LineRenderer>();
        bolt.useWorldSpace = true;
        bolt.widthMultiplier = BOLT_WIDTH;
        bolt.startColor = BoltStartColor;
        bolt.endColor = BoltEndColor;
        bolt.numCapVertices = 2;
        bolt.enabled = false;

        Shader shader = Shader.Find(LINE_SHADER);
        if (shader != null) bolt.material = new Material(shader);
        else Debug.LogWarning($"ChainLightning: shader '{LINE_SHADER}' not found; the bolt will not be visible.", this);

        // Draw just above the player sprite.
        if (owner != null && owner.transform.TryGetComponent(out SpriteRenderer playerSprite))
        {
            bolt.sortingLayerID = playerSprite.sortingLayerID;
            bolt.sortingOrder = playerSprite.sortingOrder + 1;
        }
        return bolt;
    }

    void Update()
    {
        if (boltTimeLeft > 0f)
        {
            boltTimeLeft -= Time.deltaTime;
            if (boltTimeLeft <= 0f)
            {
                bolt.enabled = false;
                if (forkBolt != null) forkBolt.enabled = false;
            }
        }

        if (owner == null || !GameManager.IsPlaying) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        float wait = WeaponTuning.Interval(owner, interval) * (evolved ? EVOLVED_INTERVAL_MULTIPLIER : 1f);
        struck.Clear();
        bool hit = Strike(bolt);
        if (hit && evolved && forkBolt != null) Strike(forkBolt); // the fork avoids enemies the first chain hit
        cooldown = hit ? wait : RETRY_DELAY;
    }

    bool Strike(LineRenderer line)
    {
        // Pick the whole chain first, then deal damage, so enemies dying mid-chain don't break it.
        chain.Clear();
        boltPoints.Clear();

        Vector2 from = owner.transform.position;
        boltPoints.Add(from);

        for (int i = 0; i < maxTargets; i++)
        {
            GameObject next = FindNearestUnstruckEnemy(from);
            if (next == null) break;

            chain.Add(next);
            from = next.transform.position;
            boltPoints.Add(from);
        }

        if (chain.Count == 0) return false;

        Vector2 origin = owner.transform.position;
        foreach (GameObject target in chain)
        {
            PlayerDamage.Apply(target, damage, owner, origin, 0f, 0f);
        }

        if (evolved)
        {
            int staticDamage = Mathf.Max(1, Mathf.RoundToInt(damage * STATIC_DAMAGE_FRACTION));
            GroundHazard.Spawn(boltPoints[boltPoints.Count - 1], WeaponTuning.Area(owner, STATIC_RADIUS), staticDamage,
                STATIC_TICK, STATIC_SECONDS, owner, StaticColor, "SparksA");
        }

        ShowBolt(line);
        return true;
    }

    GameObject FindNearestUnstruckEnemy(Vector2 from)
    {
        var filter = new ContactFilter2D { useTriggers = true };
        Physics2D.OverlapCircle(from, arcRange, filter, overlap);

        GameObject nearest = null;
        IEnemy nearestEnemy = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider2D candidate in overlap)
        {
            if (!candidate.TryGetComponent(out IEnemy enemy) || struck.Contains(enemy)) continue;

            float distance = ((Vector2)candidate.transform.position - from).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = candidate.gameObject;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy != null) struck.Add(nearestEnemy);
        return nearest;
    }

    void ShowBolt(LineRenderer bolt)
    {
        bolt.positionCount = boltPoints.Count;
        for (int i = 0; i < boltPoints.Count; i++)
        {
            Vector3 point = boltPoints[i];
            point.z = 0f;
            bolt.SetPosition(i, point);
        }
        bolt.enabled = true;
        boltTimeLeft = BOLT_VISIBLE_TIME;
    }
}
