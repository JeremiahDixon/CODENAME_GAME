using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arcane Wand: every few seconds, fires homing star-bolts at the nearest enemies. Double Projectile
/// adds bolts. Evolved (Archmage's Scepter): bolts burst in an arcane blast where they land.
/// Added to the player by the ArcaneWand powerup effect.
/// </summary>
public class ArcaneWand : MonoBehaviour
{
    const float BOLT_SPEED = 9f;
    const float BOLT_TURN = 7f;
    const float BOLT_LIFE = 1.6f;
    const float BOLT_SIZE = 0.5f;
    const float STAGGER = 0.07f;
    const float RETRY_DELAY = 0.3f;
    const float BLAST_RADIUS = 1f;
    const float BLAST_DAMAGE_FRACTION = 0.6f;
    static readonly Color BoltTint = new Color(0.85f, 0.75f, 1f);
    static readonly Color ScepterTint = new Color(1f, 0.85f, 0.45f);
    static readonly Color BlastColor = new Color(0.75f, 0.5f, 1f, 0.7f);

    IPlayer owner;
    int bolts;
    int damage;
    float range;
    float interval;
    float timer = 0.5f;
    Sprite boltSprite;
    bool evolved;
    readonly List<Transform> targets = new List<Transform>();

    public void Configure(IPlayer player, int count, int boltDamage, float searchRange, float secondsBetweenVolleys, Sprite sprite)
    {
        owner = player;
        bolts = Mathf.Max(1, count);
        damage = boltDamage;
        range = searchRange > 0f ? searchRange : 7f;
        interval = Mathf.Max(0.2f, secondsBetweenVolleys);
        if (sprite != null) boltSprite = sprite;
        timer = Mathf.Min(timer, interval);
    }

    public void Evolve() => evolved = true;

    void Update()
    {
        if (owner == null || !GameManager.IsPlaying) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector2 from = owner.transform.position;
        CombatQuery.EnemiesInRange(from, range, targets);
        if (targets.Count == 0) { timer = RETRY_DELAY; return; }

        targets.Sort((a, b) => ((Vector2)a.position - from).sqrMagnitude.CompareTo(((Vector2)b.position - from).sqrMagnitude));
        int total = bolts + WeaponTuning.ExtraProjectiles(owner);
        for (int i = 0; i < total; i++) StartCoroutine(Fire(targets[i % targets.Count], i * STAGGER));
        timer = WeaponTuning.Interval(owner, interval);
    }

    IEnumerator Fire(Transform target, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (owner == null) yield break;

        Vector2 from = owner.transform.position;
        Vector2 aim = target != null ? (Vector2)target.position - from : Random.insideUnitCircle;
        // Leave at an angle so the bolts visibly curve in.
        Vector2 launch = Quaternion.Euler(0f, 0f, Random.Range(-50f, 50f)) * aim;
        AbilityProjectile bolt = AbilityProjectile.Spawn(boltSprite, from, BOLT_SIZE, evolved ? ScepterTint : BoltTint, owner,
                launch, BOLT_SPEED, damage, BOLT_LIFE, 0.3f)
            .Homing(target, BOLT_TURN)
            .Spin(540f);

        if (evolved)
        {
            int blastDamage = Mathf.Max(1, Mathf.RoundToInt(damage * BLAST_DAMAGE_FRACTION));
            IPlayer player = owner;
            bolt.Hit = at =>
            {
                float radius = WeaponTuning.Area(player, BLAST_RADIUS);
                CombatQuery.DamageArea(at, radius, blastDamage, player);
                FxUtil.Burst(at, radius, BlastColor, 0.25f);
            };
        }
    }
}
