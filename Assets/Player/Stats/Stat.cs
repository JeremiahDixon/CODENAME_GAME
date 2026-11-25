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
