using System;
using System.Collections.Generic;

public enum StatType
{
    MoveSpeed,
    DashSpeed,
    DashLength,
    DashCooldown,
    AttackCooldown,
    AttackStrength,
    /// <summary>Multiplier applied to all outgoing damage. Base 1.</summary>
    DamageMultiplier,
    /// <summary>Projectiles fired per attack. Base 1.</summary>
    ProjectileCount,
    /// <summary>Extra seconds added to freeze effects.</summary>
    FreezeTimeBonus,
    // Values are serialized as ints in powerup assets: only ever append new stats.
    /// <summary>Attack rate multiplier; cooldowns are divided by this. Base 1.</summary>
    AttackSpeed,
    /// <summary>Fraction (0..1) of each hit's damage blocked, capped by the player (min 1 damage). Base 0.</summary>
    Armor,
    /// <summary>Chance (0..1) to heal when any enemy dies. Base 0.</summary>
    LifestealChance,
    /// <summary>Multiplier for how far away pickups start flying to the player. Base 1.</summary>
    PickupRadiusMultiplier,
    /// <summary>Multiplier for enemy loot drop chances. Base 1.</summary>
    LootChanceMultiplier,
    /// <summary>Multiplier for damage the player takes (after enemy scaling, before armor). Base 1.</summary>
    DamageTakenMultiplier,
    /// <summary>Multiplier for gold picked up during a run. Base 1.</summary>
    GoldGainMultiplier,
    /// <summary>Multiplier for experience from kills. Base 1.</summary>
    ExperienceMultiplier,
    /// <summary>Level-up menu rerolls per run. Base 0.</summary>
    Rerolls,
    /// <summary>Level-up menu banishes per run (removes a powerup from the run's pool). Base 0.</summary>
    Banishes,
    /// <summary>Extra powerups offered on each level-up (on top of 3). Base 0.</summary>
    PowerupChoices,
    /// <summary>Times per run the player comes back at 30% HP instead of dying. Base 0.</summary>
    Revives,
    /// <summary>Free level-ups granted when a run starts. Base 0.</summary>
    StartingLevelUps,
    /// <summary>Multiplier for enemy health (a downside some stars carry). Base 1.</summary>
    EnemyHealthMultiplier,
    /// <summary>Fraction of Attack Strength dealt to enemies the player dashes through. Base 0 (off).</summary>
    DashDamage,
    /// <summary>Thorn Mail damage bonus per point of Armor fraction (3 = +3% per 1% Armor). Base 0.</summary>
    ThornsArmorBonus,
    /// <summary>Multiplier for melee combo damage only. Base 1.</summary>
    MeleeDamageMultiplier,
    /// <summary>Multiplier for melee combo reach. Base 1.</summary>
    MeleeRangeMultiplier,
    // Class ability stats: each class reads these for its own mechanic (Reaper souls, Tinkerer turrets, Orc axe-catch rush).
    /// <summary>Multiplier for the class ability's damage. Base 1.</summary>
    ClassAbilityDamage,
    /// <summary>Multiplier for the class ability's cooldown (lower is better). Base 1.</summary>
    ClassAbilityCooldown,
    /// <summary>Extra things the class ability makes (souls per storm, turrets out at once). Base 0.</summary>
    ClassAbilityCount,
    /// <summary>Multiplier for how long the class ability lasts. Base 1.</summary>
    ClassAbilityDuration,
    /// <summary>Multiplier for the class ability's area (soul bursts, bomb blasts). Base 1.</summary>
    ClassAbilityArea,
    /// <summary>Added chance (0..1) for the class's on-kill effect (Reaper souls). Base 0.</summary>
    ClassProcChance,
    /// <summary>Extra weapon slots on top of the base 4. Base 0.</summary>
    WeaponSlots,
    /// <summary>Extra passive slots on top of the base 4. Base 0.</summary>
    PassiveSlots,
    /// <summary>Multiplier for powerup weapon areas (auras, blasts, puddles, orbits). Base 1.</summary>
    Area,
    /// <summary>Chance (0..1) for any player hit to critically strike for double damage. Base 0.</summary>
    CritChance,
    /// <summary>HP regenerated per second. Base 0.25.</summary>
    HealthRegen,
    /// <summary>Added chance (0..1) for Ice Bow arrows to freeze. Base 0.</summary>
    FreezeChance,
    /// <summary>Above 0 once the class weapon has ascended (Class Ascension evolutions). Base 0.</summary>
    ClassAscended,
}

public enum ModifierKind
{
    /// <summary>Added to the base value.</summary>
    Flat,
    /// <summary>Summed with other PercentAdd modifiers, then applied once: value * (1 + sum).</summary>
    PercentAdd,
    /// <summary>Applied multiplicatively, compounding: value * (1 + amount).</summary>
    PercentMult,
}

public readonly struct StatModifier
{
    public readonly ModifierKind Kind;
    public readonly float Amount;
    /// <summary>What applied this modifier, so it can be removed later (e.g. a temporary buff).</summary>
    public readonly object Source;

    public StatModifier(ModifierKind kind, float amount, object source = null)
    {
        Kind = kind;
        Amount = amount;
        Source = source;
    }
}

/// <summary>
/// A numeric stat with a base value and a stack of modifiers. The final value is
/// (base + flat) * (1 + sum of PercentAdd) * product of (1 + PercentMult).
/// </summary>
public class Stat
{
    readonly List<StatModifier> modifiers = new List<StatModifier>();
    float baseValue;
    float cachedValue;
    bool dirty = true;

    public event Action<Stat> Changed;

    public Stat(float baseValue)
    {
        this.baseValue = baseValue;
    }

    public float BaseValue
    {
        get => baseValue;
        set { baseValue = value; MarkDirty(); }
    }

    public float Value
    {
        get
        {
            if (dirty)
            {
                cachedValue = Calculate();
                dirty = false;
            }
            return cachedValue;
        }
    }

    public int IntValue => (int)Math.Round(Value, MidpointRounding.AwayFromZero);

    public void AddModifier(StatModifier modifier)
    {
        modifiers.Add(modifier);
        MarkDirty();
    }

    public bool RemoveModifiersFromSource(object source)
    {
        int removed = modifiers.RemoveAll(m => m.Source == source);
        if (removed > 0) MarkDirty();
        return removed > 0;
    }

    float Calculate()
    {
        float flat = 0f;
        float percentAdd = 0f;
        float percentMult = 1f;
        foreach (var mod in modifiers)
        {
            switch (mod.Kind)
            {
                case ModifierKind.Flat: flat += mod.Amount; break;
                case ModifierKind.PercentAdd: percentAdd += mod.Amount; break;
                case ModifierKind.PercentMult: percentMult *= 1f + mod.Amount; break;
            }
        }
        return (baseValue + flat) * (1f + percentAdd) * percentMult;
    }

    void MarkDirty()
    {
        dirty = true;
        Changed?.Invoke(this);
    }
}
