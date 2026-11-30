using System;
using System.Collections.Generic;
using UnityEngine;

// Serialized as ints in Resources/ReliquaryConfig: only ever append to these enums.

public enum Rarity { Common, Uncommon, Rare, VeryRare, UltraRare }

/// <summary>The four ways a run earns Essence.</summary>
public enum EssenceCategory { Slaughter, Endurance, Plunder, Valor }

public enum CandleFamily { Fortune, Ritual, Bell, Blessing }

public enum ReliquaryNodeType { Core, Candle, Item, Addon, EssenceCache, Relic }

/// <summary>What an item does when used. Each kind is implemented in RunItemController.</summary>
public enum ItemKind { Hourglass, GraveBell, Lantern, BoneFlask, LuckyCoin, WarHorn, BloodTotem, SoulJar, Overcharger }

/// <summary>What an add-on changes about its item. Interpreted by RunItemController.</summary>
public enum AddonEffect
{
    /// <summary>+amount charges.</summary>
    ExtraCharge,
    /// <summary>Hourglass: +amount seconds of freeze.</summary>
    StillSand,
    /// <summary>Hourglass: frozen enemies take +amount (0.5 = +50%) damage.</summary>
    ShatteredMoment,
    /// <summary>Grave Bell: +amount (0.4 = +40%) radius.</summary>
    IronClapper,
    /// <summary>Grave Bell: the wave deals amount (0.2 = 20%) of max HP to non-bosses.</summary>
    FuneralToll,
    /// <summary>Grave Bell: enemies the wave kills give amount gold each.</summary>
    Tithe,
    /// <summary>Lantern: gathered XP +amount (0.25 = +25%).</summary>
    RichOil,
    /// <summary>Lantern: heal amount HP per orb gathered.</summary>
    MothGlass,
    /// <summary>Bone Flask: amount seconds invulnerable after drinking.</summary>
    HardenedDraught,
    /// <summary>Bone Flask: heals 60% instead of 40%, but -amount (0.1 = 10%) max HP for the run.</summary>
    BitterDregs,
    /// <summary>Lucky Coin: +amount rerolls and banishes.</summary>
    TwoFaced,
    /// <summary>Lucky Coin: +amount powerup choices on every level-up.</summary>
    Gilded,
}

/// <summary>What a Relic unlocks for its class.</summary>
public enum RelicReward { ClassCandle, ClassItem, Palette, ClassUltraCandle, Title }

/// <summary>
/// Rule changes a candle makes to one run, beyond plain player stats (those are StarEffects).
/// Read through <see cref="RunSession.Modifiers"/> by the spawner, loot drops and Essence scoring.
/// </summary>
[Serializable]
public class RunModifiers
{
    [Tooltip("Seconds of play time before the boss arrives. 0 = the level's own time.")]
    [Min(0f)] public float bossTime;
    [Tooltip("Swap this level's boss for another level's boss (ReliquaryConfig.bossPool).")]
    public bool bossSwap;
    [Tooltip("Spawn rate multiplier: 1.4 = 40% more spawns.")]
    [Min(0.1f)] public float spawnRate = 1f;
    [Tooltip("Enemies never drop health pods.")]
    public bool noHealthPods;
    [Tooltip("The brought item is kept even if the run ends without beating the boss.")]
    public bool keepItemOnDeath;
    [Header("Essence bonuses (0.25 = +25%)")]
    public float allEssence;
    public float slaughterEssence;
    public float enduranceEssence;
    public float plunderEssence;
    public float valorEssence;

    public static readonly RunModifiers None = new RunModifiers();

    public float EssenceBonus(EssenceCategory category)
    {
        switch (category)
        {
            case EssenceCategory.Slaughter: return allEssence + slaughterEssence;
            case EssenceCategory.Endurance: return allEssence + enduranceEssence;
            case EssenceCategory.Plunder: return allEssence + plunderEssence;
            default: return allEssence + valorEssence;
        }
    }

    public RunModifiers Clone() => (RunModifiers)MemberwiseClone();
}

/// <summary>Shared fields of everything the Reliquary can hand out.</summary>
[Serializable]
public abstract class ReliquaryEntry
{
    [Tooltip("Stable save key (inventory, loadout). Never rename once shipped.")]
    public string id;
    public string displayName;
    public Rarity rarity;
    [Tooltip("What it does, shown in tooltips and pickers.")]
    [TextArea] public string description;
    [TextArea] public string flavor;
    [Tooltip("Optional ClassSO.className: only usable (and only rolls) for that class.")]
    public string requiredClass;
    [Tooltip("Only rolls in webs once a Relic has unlocked it.")]
    public bool unlockedByRelic;
    [Tooltip("Only rolls in a class's web at Prestige III.")]
    public bool prestigeOnly;
    [Tooltip("Main colour of its icon.")]
    public Color color = Color.white;

    public bool IsClassOnly => !string.IsNullOrEmpty(requiredClass);

    public bool UsableBy(string className) =>
        !IsClassOnly || string.Equals(requiredClass, className, StringComparison.OrdinalIgnoreCase);
}

[Serializable]
public class CandleDef : ReliquaryEntry
{
    public CandleFamily family;
    [Tooltip("Player stat changes for the run, applied like Constellation stars.")]
    public List<StarEffect> effects = new List<StarEffect>();
    public RunModifiers modifiers = new RunModifiers();
}

[Serializable]
public class ItemDef : ReliquaryEntry
{
    public ItemKind kind;
    [Tooltip("Uses per run. 0 = passive (no button).")]
    [Min(0)] public int charges = 2;
}

[Serializable]
public class AddonDef : ReliquaryEntry
{
    [Tooltip("ItemDef.id this add-on fits.")]
    public string itemId;
    public AddonEffect effect;
    public float amount = 1f;
}

[Serializable]
public class RelicDef
{
    [Tooltip("ClassSO.className.")]
    public string classId;
    [Tooltip("Web level whose outer ring holds this Relic.")]
    [Min(1)] public int level = 5;
    public RelicReward reward;
    [Tooltip("Candle/item id it unlocks, or the title text for Title relics.")]
    public string unlockId;
    public string displayName;
    [TextArea] public string description;

    /// <summary>Save key: one per class and level.</summary>
    public string Key => $"{classId}_{level}";
}

/// <summary>Display helpers shared by the Reliquary screens.</summary>
public static class ReliquaryText
{
    public static string RarityName(Rarity rarity) => rarity == Rarity.VeryRare ? "Very Rare" : rarity == Rarity.UltraRare ? "Ultra Rare" : rarity.ToString();

    public static Color RarityColor(Rarity rarity)
    {
        switch (rarity)
        {
            case Rarity.Uncommon: return new Color(0.42f, 0.86f, 0.42f);
            case Rarity.Rare: return new Color(0.38f, 0.62f, 1f);
            case Rarity.VeryRare: return new Color(0.74f, 0.45f, 1f);
            case Rarity.UltraRare: return new Color(1f, 0.4f, 0.32f);
            default: return new Color(0.82f, 0.8f, 0.76f);
        }
    }

    public static string RarityHex(Rarity rarity) => "#" + ColorUtility.ToHtmlStringRGB(RarityColor(rarity));

    /// <summary>A lighter rarity colour that stays readable on the blue pixel buttons.</summary>
    public static string RarityHexOnButton(Rarity rarity) => "#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(RarityColor(rarity), Color.white, 0.6f));

    public static string CategoryName(EssenceCategory category) => category.ToString();

    public static Color CategoryColor(EssenceCategory category)
    {
        switch (category)
        {
            case EssenceCategory.Slaughter: return new Color(1f, 0.42f, 0.38f);
            case EssenceCategory.Endurance: return new Color(0.45f, 0.85f, 1f);
            case EssenceCategory.Plunder: return new Color(1f, 0.84f, 0.3f);
            default: return new Color(0.82f, 0.55f, 1f);
        }
    }

    public static string TypeName(ReliquaryNodeType type)
    {
        switch (type)
        {
            case ReliquaryNodeType.Addon: return "Add-on";
            case ReliquaryNodeType.EssenceCache: return "Essence Cache";
            default: return type.ToString();
        }
    }

    public static string Roman(int n)
    {
        switch (n)
        {
            case 1: return "I";
            case 2: return "II";
            case 3: return "III";
            case 4: return "IV";
            case 5: return "V";
            default: return n.ToString();
        }
    }

    /// <summary>Essence colour used for the wallet and counters.</summary>
    public static readonly Color EssenceColor = new Color(0.62f, 0.9f, 1f);
    public const string ESSENCE_HEX = "#9EE6FF";
}
