using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum StarKind { Core, Minor, Notable, Bridge, Keystone, Mastery }

public enum StarEffectType
{
    /// <summary>Adds a modifier to a player stat. Uses: stat, modifierKind, amount.</summary>
    Stat,
    /// <summary>Adds to starting max HP. Uses: amount.</summary>
    MaxHealthFlat,
    /// <summary>Scales starting max HP (after flat bonuses). Uses: amount (0.1 = +10%, -0.25 = -25%).</summary>
    MaxHealthPercent,
    // Serialized as ints: only ever append.
}

/// <summary>One permanent bonus granted by a lit star, applied when the player spawns.</summary>
[Serializable]
public class StarEffect
{
    public StarEffectType type;
    public StatType stat;
    public ModifierKind modifierKind = ModifierKind.PercentAdd;
    public float amount;
    [Tooltip("Optional name shown instead of the stat's, e.g. 'Soul Damage' for ClassAbilityDamage.")]
    public string label;

    public static StarEffect Stat(StatType stat, ModifierKind kind, float amount, string label = null) =>
        new StarEffect { type = StarEffectType.Stat, stat = stat, modifierKind = kind, amount = amount, label = label };

    public static StarEffect MaxHealth(int amount) =>
        new StarEffect { type = StarEffectType.MaxHealthFlat, amount = amount };

    public static StarEffect MaxHealthPercent(float amount) =>
        new StarEffect { type = StarEffectType.MaxHealthPercent, amount = amount };

    /// <summary>True if this effect makes the player weaker (shown in red).</summary>
    public bool IsDownside
    {
        get
        {
            if (type != StarEffectType.Stat) return amount < 0f;
            bool lowerIsBetter = stat == StatType.DashCooldown || stat == StatType.AttackCooldown
                || stat == StatType.DamageTakenMultiplier || stat == StatType.EnemyHealthMultiplier
                || stat == StatType.ClassAbilityCooldown;
            return lowerIsBetter ? amount > 0f : amount < 0f;
        }
    }

    /// <summary>Player-facing text, e.g. "+4% Damage" or "+5 Max HP".</summary>
    public string Describe()
    {
        switch (type)
        {
            case StarEffectType.MaxHealthFlat:
                return $"{Signed(Mathf.RoundToInt(amount))} Max HP";
            case StarEffectType.MaxHealthPercent:
                return $"{Signed(Mathf.RoundToInt(amount * 100f))}% Max HP";
            default:
                string special = string.IsNullOrEmpty(label) ? DescribeSpecial() : null;
                if (special != null) return special;
                bool asPercent = modifierKind != ModifierKind.Flat
                    || stat == StatType.Armor || stat == StatType.LifestealChance || stat == StatType.ClassProcChance;
                string value = asPercent
                    ? $"{Signed(Mathf.RoundToInt(amount * 100f))}%"
                    : Signed(amount);
                return $"{value} {(string.IsNullOrEmpty(label) ? StatLabel(stat) : label)}";
        }
    }

    /// <summary>Wording for count/behaviour stats that don't read well as "+N Stat Name". Null = use the generic text.</summary>
    string DescribeSpecial()
    {
        if (modifierKind != ModifierKind.Flat) return null;
        int count = Mathf.RoundToInt(amount);
        switch (stat)
        {
            case StatType.Rerolls: return $"+{count} level-up Reroll{(count == 1 ? "" : "s")} per run";
            case StatType.Banishes: return $"+{count} level-up Banish{(count == 1 ? "" : "es")} per run";
            case StatType.PowerupChoices: return $"+{count} powerup choice{(count == 1 ? "" : "s")} on every level-up";
            case StatType.Revives: return count == 1 ? "Once per run, survive a killing blow at 30% HP" : $"Survive {count} killing blows per run";
            case StatType.StartingLevelUps: return $"Start each run with {count} free level-up{(count == 1 ? "" : "s")}";
            case StatType.DashDamage: return $"Dashing through enemies deals {Mathf.RoundToInt(amount * 100f)}% of Attack Strength";
            case StatType.WeaponSlots: return $"+{count} weapon slot{(count == 1 ? "" : "s")}";
            case StatType.PassiveSlots: return $"+{count} passive slot{(count == 1 ? "" : "s")}";
            case StatType.ThornsArmorBonus: return $"Thorn Mail deals +{amount:0.#}% damage per 1% Armor";
            default: return null;
        }
    }

    static string Signed(float value) => value >= 0f ? $"+{value:0.##}" : $"{value:0.##}";

    public static string StatLabel(StatType stat)
    {
        switch (stat)
        {
            case StatType.DamageMultiplier: return "Damage";
            case StatType.PickupRadiusMultiplier: return "Pickup Radius";
            case StatType.LootChanceMultiplier: return "Loot Chance";
            case StatType.LifestealChance: return "Lifesteal Chance";
            case StatType.DamageTakenMultiplier: return "Damage Taken";
            case StatType.FreezeTimeBonus: return "Freeze Time";
            case StatType.ProjectileCount: return "Projectile per attack";
            case StatType.MeleeDamageMultiplier: return "Melee Damage";
            case StatType.MeleeRangeMultiplier: return "Melee Range";
            case StatType.GoldGainMultiplier: return "Gold Gain";
            case StatType.ExperienceMultiplier: return "XP Gain";
            case StatType.EnemyHealthMultiplier: return "Enemy Health";
            default: return Nicify(stat.ToString());
        }
    }

    static string Nicify(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i])) sb.Append(' ');
            sb.Append(name[i]);
        }
        return sb.ToString();
    }
}

/// <summary>One star in the constellation. Links are two-way: listing a link on either star is enough.</summary>
[Serializable]
public class StarNode
{
    [Tooltip("Stable save key. Never rename once players have lit it.")]
    public string id;
    public string displayName;
    public StarKind kind;
    [Tooltip("Branch id (see ConstellationSO.branches). Used for colour.")]
    public string branch;
    public Sprite icon;
    [Tooltip("Position on the star map, in UI units from the centre.")]
    public Vector2 position;
    [Min(0)] public int cost;
    [Tooltip("Extra flavour shown above the effects. Optional.")]
    [TextArea] public string flavor;
    public List<string> links = new List<string>();
    [Tooltip("Only one star per group can be lit (e.g. a branch's keystones).")]
    public string exclusiveGroup;
    public List<StarEffect> effects = new List<StarEffect>();
    [Tooltip("Optional: the run starts with level 1 of this powerup.")]
    public PowerupSO startingPowerup;
    [Tooltip("Optional ClassSO.className. The star only works for that class and can't be lit until the class is unlocked.")]
    public string requiredClass;

    public bool IsClassStar => !string.IsNullOrEmpty(requiredClass);

    /// <summary>True if this star's effects apply to a run as <paramref name="playerClass"/>.</summary>
    public bool AppliesTo(ClassSO playerClass) =>
        !IsClassStar || (playerClass != null && string.Equals(playerClass.className, requiredClass, StringComparison.OrdinalIgnoreCase));

    /// <summary>Effect lines for the tooltip, downsides in red.</summary>
    public string DescribeEffects()
    {
        var sb = new StringBuilder();
        if (startingPowerup != null)
            sb.AppendLine($"Start each run with <color=#FFD54A>{startingPowerup.powerupName}</color> Lv 1");
        foreach (StarEffect effect in effects)
        {
            string line = effect.Describe();
            sb.AppendLine(effect.IsDownside ? $"<color=#FF6B6B>{line}</color>" : line);
        }
        return sb.ToString().TrimEnd();
    }
}

/// <summary>
/// The out-of-run skill tree. Lives at Resources/Constellation. Which stars are lit is saved by
/// <see cref="Constellation"/>; this asset only holds the layout and what each star does.
/// </summary>
[CreateAssetMenu(fileName = "Constellation", menuName = "Scriptable Objects/Constellation")]
public class ConstellationSO : ScriptableObject
{
    [Serializable]
    public class Branch
    {
        public string id;
        public string displayName;
        public Color color = Color.white;
        [Tooltip("Where the branch title is drawn on the map.")]
        public Vector2 labelPosition;
        [Tooltip("Draw the big title and glow on the map (off for small branches like the class spokes).")]
        public bool showTitle = true;
    }

    [Tooltip("Gold charged to refund every lit star.")]
    [Min(0)] public int respecCost = 150;
    public Sprite goldIcon;
    public List<Branch> branches = new List<Branch>();
    public List<StarNode> nodes = new List<StarNode>();

    Dictionary<string, StarNode> byId;
    Dictionary<StarNode, List<StarNode>> neighbours;

    public StarNode Find(string id)
    {
        BuildCache();
        return id != null && byId.TryGetValue(id, out StarNode node) ? node : null;
    }

    public IReadOnlyList<StarNode> Neighbours(StarNode node)
    {
        BuildCache();
        return neighbours.TryGetValue(node, out List<StarNode> list) ? list : (IReadOnlyList<StarNode>)Array.Empty<StarNode>();
    }

    public Branch FindBranch(string id)
    {
        foreach (Branch branch in branches)
            if (branch.id == id) return branch;
        return null;
    }

    public Color BranchColor(StarNode node)
    {
        Branch branch = FindBranch(node.branch);
        return branch != null ? branch.color : new Color(0.9f, 0.9f, 1f);
    }

    void BuildCache()
    {
        if (byId != null) return;
        byId = new Dictionary<string, StarNode>();
        neighbours = new Dictionary<StarNode, List<StarNode>>();
        foreach (StarNode node in nodes)
        {
            if (string.IsNullOrEmpty(node.id) || byId.ContainsKey(node.id))
            {
                Debug.LogError($"Constellation star '{node.displayName}' has a missing or duplicate id '{node.id}'.", this);
                continue;
            }
            byId[node.id] = node;
            neighbours[node] = new List<StarNode>();
        }
        foreach (StarNode node in nodes)
        {
            if (!neighbours.ContainsKey(node)) continue;
            foreach (string linkId in node.links)
            {
                if (!byId.TryGetValue(linkId, out StarNode other))
                {
                    Debug.LogError($"Constellation star '{node.id}' links to unknown star '{linkId}'.", this);
                    continue;
                }
                if (!neighbours[node].Contains(other)) neighbours[node].Add(other);
                if (!neighbours[other].Contains(node)) neighbours[other].Add(node);
            }
        }
    }

    void OnValidate() => byId = null;
    void OnEnable() => byId = null;
}
