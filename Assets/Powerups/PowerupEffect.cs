using System;
using System.Collections.Generic;
using UnityEngine;

public enum PowerupEffectType
{
    /// <summary>Adds a modifier to a player stat. Uses: stat, modifierKind, amount.</summary>
    StatModifier,
    /// <summary>Raises max HP by a fraction of current max and heals that much. Uses: amount (0.2 = 20%).</summary>
    IncreaseMaxHealthPercent,
    /// <summary>Swaps the ranged weapon's projectile. Uses: prefab (projectile), sprite (weapon graphic, optional).</summary>
    EquipProjectile,
    /// <summary>Adds or upgrades an orbiting ability. Uses: prefab (HammerSpin), count, damage, radius.</summary>
    Orbital,
    /// <summary>Adds or upgrades Storm Scroll lightning. Uses: count (targets), damage, radius (arc range), amount (seconds between strikes).</summary>
    ChainLightning,
    /// <summary>Adds or upgrades Thorn Mail: getting hit blasts nearby enemies. Uses: damage, radius, amount (knockback force).</summary>
    Thorns,
    /// <summary>Adds or upgrades the Sacred Lantern aura. Uses: damage (per pulse), radius, amount (seconds between pulses).</summary>
    Aura,
    /// <summary>Adds or upgrades Meteor Tome strikes. Uses: count (meteors per volley), damage, radius (blast), amount (seconds between volleys).</summary>
    MeteorStrike,
    /// <summary>Adds or upgrades the Arcane Wand. Uses: count (bolts per volley), damage, radius (search range), amount (seconds between volleys), sprite (bolt).</summary>
    ArcaneWand,
    /// <summary>Adds or upgrades Holy Water. Uses: count (flasks), damage (per tick), radius (puddle), amount (seconds between throws), sprite (flask).</summary>
    HolyWater,
    /// <summary>Adds or upgrades the Frost Rune nova. Uses: count (shards), damage, radius (shard reach), amount (seconds between novas), sprite (shard).</summary>
    FrostRune,
    /// <summary>Adds or upgrades Phantom Blades. Uses: count (blades), damage (per slash), radius (hunt range), amount (seconds between slashes), sprite (blade).</summary>
    PhantomBlade,
    /// <summary>Turns on an evolved mode. Uses: evolution.</summary>
    Evolve,
    /// <summary>Gives run gold (fallback reward). Uses: count.</summary>
    GainGold,
    /// <summary>Heals a fraction of max HP (fallback reward). Uses: amount (0.3 = 30%).</summary>
    HealPercent,
    // Values are serialized as ints in powerup assets: only ever append.
}

/// <summary>Evolved modes switched on by <see cref="PowerupEffectType.Evolve"/>. Serialized as ints: only ever append.</summary>
public enum EvolutionKind
{
    None,
    MagnetarHammers,
    EternalTempest,
    SanguineLantern,
    CataclysmCodex,
    BrambleBastion,
    GlacierVolley,
    ArchmageScepter,
    FontOfRenewal,
    BlizzardSigil,
    FatesEdge,
    // Class Ascensions: the class weapon reads StatType.ClassAscended.
    BerserkersReturn,
    Vanguard,
    GrimHarvest,
    ClusterWorks,
}

/// <summary>One thing a powerup level does. Only the fields relevant to <see cref="type"/> are used.</summary>
[Serializable]
public class PowerupEffect
{
    public PowerupEffectType type;

    [Header("StatModifier")]
    public StatType stat;
    public ModifierKind modifierKind;
    [Tooltip("StatModifier: modifier amount. IncreaseMaxHealthPercent: fraction of max HP.")]
    public float amount;

    [Header("EquipProjectile / Orbital")]
    public GameObject prefab;
    public Sprite sprite;
    public int count;
    public int damage;
    public float radius;

    [Header("Evolve")]
    public EvolutionKind evolution;

    public void Apply(IPlayer player, PowerupSO source)
    {
        switch (type)
        {
            case PowerupEffectType.StatModifier:
                player.Stats.AddModifier(stat, new StatModifier(modifierKind, amount, source));
                break;

            case PowerupEffectType.IncreaseMaxHealthPercent:
                int increase = Mathf.RoundToInt(player.Health.Max * amount);
                player.Health.IncreaseMax(increase, healByAmount: true);
                break;

            case PowerupEffectType.EquipProjectile:
                player.EquipProjectile(prefab, sprite);
                break;

            case PowerupEffectType.Orbital:
                player.SetOrbital(prefab, count, damage, radius);
                break;

            case PowerupEffectType.ChainLightning:
                player.GetOrAddAbility<ChainLightning>().Configure(player, count, damage, radius, amount);
                break;

            case PowerupEffectType.Thorns:
                player.GetOrAddAbility<ThornsAbility>().Configure(player, damage, radius, amount);
                break;

            case PowerupEffectType.Aura:
                player.GetOrAddAbility<LanternAura>().Configure(player, damage, radius, amount);
                break;

            case PowerupEffectType.MeteorStrike:
                player.GetOrAddAbility<MeteorTome>().Configure(player, count, damage, radius, amount);
                break;

            case PowerupEffectType.ArcaneWand:
                player.GetOrAddAbility<ArcaneWand>().Configure(player, count, damage, radius, amount, sprite);
                break;

            case PowerupEffectType.HolyWater:
                player.GetOrAddAbility<HolyWater>().Configure(player, count, damage, radius, amount, sprite);
                break;

            case PowerupEffectType.FrostRune:
                player.GetOrAddAbility<FrostRune>().Configure(player, count, damage, radius, amount, sprite);
                break;

            case PowerupEffectType.PhantomBlade:
                player.GetOrAddAbility<PhantomBlades>().Configure(player, count, damage, radius, amount, sprite);
                break;

            case PowerupEffectType.Evolve:
                Evolutions.Apply(this, player);
                break;

            case PowerupEffectType.GainGold:
                if (GameManager.Instance != null) GameManager.Instance.GainRunGold(count);
                break;

            case PowerupEffectType.HealPercent:
                player.Heal(Mathf.Max(1, Mathf.RoundToInt(player.Health.Max * amount)));
                break;
        }
    }
}

[Serializable]
public class PowerupLevel
{
    [Tooltip("Shown in the powerup menu when this level is the next one on offer.")]
    [TextArea] public string description;
    public List<PowerupEffect> effects = new List<PowerupEffect>();
}
