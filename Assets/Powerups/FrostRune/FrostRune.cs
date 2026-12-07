using UnityEngine;

/// <summary>
/// Frost Rune: every few seconds, a nova of ice shards bursts out in all directions, piercing and
/// sometimes freezing. Each nova is turned a little so gaps don't line up. Shard reach follows the Area
/// stat. Evolved (Blizzard Sigil): a second, offset nova follows each one; shards pierce more and
/// freeze more often. Added to the player by the FrostRune powerup effect.
/// </summary>
public class FrostRune : MonoBehaviour
{
    const float SHARD_SPEED = 7.5f;
    const float SHARD_SIZE = 0.5f;
    const int SHARD_TARGETS = 2;
    const int EVOLVED_TARGETS = 5;
    const float FREEZE_CHANCE = 0.1f;
    const float EVOLVED_FREEZE_CHANCE = 0.3f;
    const float FREEZE_SECONDS = 1f;
    const float SECOND_NOVA_DELAY = 0.25f;
    const float RING_STEP_DEGREES = 13f;
    static readonly Color ShardTint = new Color(0.8f, 0.95f, 1f);
    static readonly Color NovaColor = new Color(0.6f, 0.85f, 1f, 0.45f);

    IPlayer owner;
    int shards;
    int damage;
    float reach;
    float interval;
    float timer = 1f;
    float secondNova = -1f;
    float spin;
    Sprite shardSprite;
    bool evolved;

    public void Configure(IPlayer player, int count, int shardDamage, float shardReach, float secondsBetweenNovas, Sprite sprite)
    {
        owner = player;
        shards = Mathf.Max(3, count);
        damage = shardDamage;
        reach = shardReach > 0f ? shardReach : 4f;
        interval = Mathf.Max(0.3f, secondsBetweenNovas);
        if (sprite != null) shardSprite = sprite;
        timer = Mathf.Min(timer, interval);
    }

    public void Evolve() => evolved = true;

    void Update()
    {
        if (owner == null || !GameManager.IsPlaying) return;
        float dt = Time.deltaTime;

        if (secondNova > 0f)
        {
            secondNova -= dt;
            if (secondNova <= 0f) Nova(180f / shards);
        }

        timer -= dt;
        if (timer > 0f) return;
        timer = WeaponTuning.Interval(owner, interval);

        // Only bother when something is close enough to hit.
        if (CombatQuery.NearestEnemy(owner.transform.position, WeaponTuning.Area(owner, reach) + 1f) == null)
        {
            timer = 0.3f;
            return;
        }

        Nova(0f);
        if (evolved) secondNova = SECOND_NOVA_DELAY;
    }

    void Nova(float offsetDegrees)
    {
        spin += RING_STEP_DEGREES;
        Vector2 center = owner.transform.position;
        float distance = WeaponTuning.Area(owner, reach);
        float life = distance / SHARD_SPEED;
        for (int i = 0; i < shards; i++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, spin + offsetDegrees + i * 360f / shards) * Vector2.right;
            AbilityProjectile.Spawn(shardSprite, center + dir * 0.35f, SHARD_SIZE, ShardTint, owner, dir, SHARD_SPEED, damage,
                    life, 0.3f, evolved ? EVOLVED_TARGETS : SHARD_TARGETS)
                .FaceFlight(90f)
                .Freezing(evolved ? EVOLVED_FREEZE_CHANCE : FREEZE_CHANCE, FREEZE_SECONDS);
        }
        FxUtil.Burst(center, 0.9f, NovaColor, 0.25f, ringOnly: true);
    }
}
