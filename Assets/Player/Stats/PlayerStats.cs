using System.Collections.Generic;

/// <summary>
/// All of the player's numeric stats for the current run, built from a ClassSO.
/// Powerups and buffs change stats by adding modifiers, never by overwriting values.
/// </summary>
public class PlayerStats
{
    readonly Dictionary<StatType, Stat> stats = new Dictionary<StatType, Stat>();

    public PlayerStats(ClassSO classSo)
    {
        Set(StatType.MoveSpeed, classSo.moveSpeed);
        Set(StatType.DashSpeed, classSo.dashSpeed);
        Set(StatType.DashLength, classSo.dashLength);
        Set(StatType.DashCooldown, classSo.dashCooldown);
        Set(StatType.AttackCooldown, classSo.startTimeBtwAttack);
        Set(StatType.AttackStrength, classSo.baseAttackStrength);
        Set(StatType.DamageMultiplier, 1f);
        Set(StatType.ProjectileCount, 1f);
        Set(StatType.FreezeTimeBonus, 0f);
        Set(StatType.AttackSpeed, 1f);
        Set(StatType.Armor, 0f);
        Set(StatType.LifestealChance, 0f);
        Set(StatType.PickupRadiusMultiplier, 1f);
        Set(StatType.LootChanceMultiplier, 1f);
        Set(StatType.DamageTakenMultiplier, 1f);
        Set(StatType.GoldGainMultiplier, 1f);
        Set(StatType.ExperienceMultiplier, 1f);
        Set(StatType.Rerolls, 0f);
        Set(StatType.Banishes, 0f);
        Set(StatType.PowerupChoices, 0f);
        Set(StatType.Revives, 0f);
        Set(StatType.StartingLevelUps, 0f);
        Set(StatType.EnemyHealthMultiplier, 1f);
        Set(StatType.DashDamage, 0f);
        Set(StatType.ThornsArmorBonus, 0f);
        Set(StatType.MeleeDamageMultiplier, 1f);
        Set(StatType.MeleeRangeMultiplier, 1f);
        Set(StatType.ClassAbilityDamage, 1f);
        Set(StatType.ClassAbilityCooldown, 1f);
        Set(StatType.ClassAbilityCount, 0f);
        Set(StatType.ClassAbilityDuration, 1f);
        Set(StatType.ClassAbilityArea, 1f);
        Set(StatType.ClassProcChance, 0f);
        Set(StatType.WeaponSlots, 0f);
        Set(StatType.PassiveSlots, 0f);
        Set(StatType.Area, 1f);
        Set(StatType.CritChance, 0f);
        Set(StatType.HealthRegen, 0.25f); // Small base regen: early-run sustain before defensive picks (Vital Root adds 0.3/level).
        Set(StatType.FreezeChance, 0f);
        Set(StatType.ClassAscended, 0f);
    }

    /// <summary>Scales a base cooldown by attack speed.</summary>
    public float ScaleCooldown(float baseCooldown) => baseCooldown / System.Math.Max(0.1f, Get(StatType.AttackSpeed));

    public Stat this[StatType type] => stats[type];

    public float Get(StatType type) => stats[type].Value;

    public void AddModifier(StatType type, StatModifier modifier) => stats[type].AddModifier(modifier);

    public void RemoveModifiersFromSource(StatType type, object source) => stats[type].RemoveModifiersFromSource(source);

    /// <summary>Applies the damage multiplier to a base damage value.</summary>
    public int ScaleDamage(int baseDamage) =>
        (int)System.Math.Round(baseDamage * Get(StatType.DamageMultiplier), System.MidpointRounding.AwayFromZero);

    /// <summary>Multiplier for powerup weapon areas, never below 0.25.</summary>
    public float AreaMultiplier => System.Math.Max(0.25f, Get(StatType.Area));

    public bool IsAscended => Get(StatType.ClassAscended) > 0f;

    void Set(StatType type, float baseValue) => stats[type] = new Stat(baseValue);
}
