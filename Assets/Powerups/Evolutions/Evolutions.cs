using UnityEngine;

/// <summary>
/// Switches on evolved modes (the <see cref="PowerupEffectType.Evolve"/> effect). An evolution powerup
/// usually re-configures its weapon with bigger numbers first, then evolves it here.
/// </summary>
public static class Evolutions
{
    public static void Apply(PowerupEffect effect, IPlayer player)
    {
        switch (effect.evolution)
        {
            case EvolutionKind.MagnetarHammers:
                foreach (HammerSpin spin in player.transform.GetComponentsInChildren<HammerSpin>()) spin.Evolve();
                break;
            case EvolutionKind.EternalTempest:
                player.GetOrAddAbility<ChainLightning>().Evolve();
                break;
            case EvolutionKind.SanguineLantern:
                player.GetOrAddAbility<LanternAura>().Evolve();
                break;
            case EvolutionKind.CataclysmCodex:
                player.GetOrAddAbility<MeteorTome>().Evolve();
                break;
            case EvolutionKind.BrambleBastion:
                player.GetOrAddAbility<ThornsAbility>().Evolve();
                break;
            case EvolutionKind.GlacierVolley:
                player.Stats.AddModifier(StatType.FreezeChance, new StatModifier(ModifierKind.Flat, 0.25f, effect));
                player.GetOrAddAbility<GlacierVolley>().Configure(player, effect.count, effect.damage, effect.sprite);
                break;
            case EvolutionKind.ArchmageScepter:
                player.GetOrAddAbility<ArcaneWand>().Evolve();
                break;
            case EvolutionKind.FontOfRenewal:
                player.GetOrAddAbility<HolyWater>().Evolve();
                break;
            case EvolutionKind.BlizzardSigil:
                player.GetOrAddAbility<FrostRune>().Evolve();
                break;
            case EvolutionKind.FatesEdge:
                player.GetOrAddAbility<PhantomBlades>().Evolve();
                break;
            case EvolutionKind.BerserkersReturn:
            case EvolutionKind.Vanguard:
            case EvolutionKind.GrimHarvest:
            case EvolutionKind.ClusterWorks:
                // Each class weapon checks PlayerStats.IsAscended.
                player.Stats.AddModifier(StatType.ClassAscended, new StatModifier(ModifierKind.Flat, 1f, effect));
                break;
        }

        Vector2 at = player.transform.position;
        FxUtil.Burst(at, 1.6f, new Color(1f, 0.84f, 0.3f, 0.75f), 0.45f, ringOnly: true);
        FxUtil.Burst(at, 1.1f, new Color(1f, 0.95f, 0.6f, 0.5f), 0.35f);
    }
}

/// <summary>
/// Glacier Volley (Ice Bow + Double Projectile): enemies that die while frozen shatter into a ring of
/// ice shards. The evolution also adds +25% freeze chance (StatType.FreezeChance).
/// </summary>
public class GlacierVolley : MonoBehaviour
{
    const float SHARD_SPEED = 8f;
    const float SHARD_LIFE = 0.45f;
    static readonly Color ShardTint = new Color(0.75f, 0.92f, 1f, 1f);

    IPlayer owner;
    int shards = 6;
    int damage = 40;
    Sprite shardSprite;

    public void Configure(IPlayer player, int shardCount, int shardDamage, Sprite sprite)
    {
        owner = player;
        if (shardCount > 0) shards = shardCount;
        if (shardDamage > 0) damage = shardDamage;
        if (sprite != null) shardSprite = sprite;
    }

    void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;
    void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;

    void OnEnemyKilled(Enemy enemy)
    {
        if (owner == null || enemy == null || !enemy.IsFrozen) return;

        Vector2 at = enemy.transform.position;
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < shards; i++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, start + i * 360f / shards) * Vector2.right;
            AbilityProjectile.Spawn(shardSprite, at + dir * 0.2f, 0.45f, ShardTint, owner, dir, SHARD_SPEED, damage, SHARD_LIFE, 0.3f, 2)
                .FaceFlight(90f) // crystal art points straight up
                .Freezing(0.2f, 1f);
        }
        FxUtil.Burst(at, 0.7f, new Color(0.7f, 0.9f, 1f, 0.7f), 0.25f);
    }
}
