using System.Collections.Generic;
using UnityEngine;

/// <summary>Which slot a powerup takes. Values are serialized as ints: only ever append.</summary>
public enum PowerupCategory
{
    /// <summary>Stat item; takes one of the passive slots.</summary>
    Passive,
    /// <summary>Attacks on its own; takes one of the weapon slots.</summary>
    Weapon,
    /// <summary>Replaces a maxed weapon (or ascends the class weapon). Never offered at random.</summary>
    Evolution,
    /// <summary>Repeatable reward offered only when nothing else can be (gold, healing). Takes no slot.</summary>
    Fallback,
}

/// <summary>
/// A powerup and what each of its levels does. Picking the powerup applies the next level's effects.
/// Max level = number of entries in <see cref="levels"/>.
/// </summary>
[CreateAssetMenu(fileName = "PowerupSO", menuName = "Scriptable Objects/PowerupSO")]
public class PowerupSO : ScriptableObject
{
    public string powerupName;
    public Sprite sprite;
    public PowerupCategory category;
    [Tooltip("If set, only the classes in Usable Classes can be offered this powerup.")]
    public bool classSpecific;
    public ClassSO[] usableClasses;
    public List<PowerupLevel> levels = new List<PowerupLevel>();

    [Header("Evolution (category Evolution only)")]
    [Tooltip("Weapon that must be maxed; it is replaced by this evolution. Empty = a Class Ascension (takes no slot).")]
    public PowerupSO evolvesFrom;
    [Tooltip("Passive that must be owned.")]
    public PowerupSO requires;
    [Tooltip("If set, the required passive must be at max level (Class Ascensions).")]
    public bool requiresMaxedPassive;

    public int MaxLevel => levels.Count;

    public bool IsWeapon => category == PowerupCategory.Weapon;
    public bool IsPassive => category == PowerupCategory.Passive;
    public bool IsEvolution => category == PowerupCategory.Evolution;
    public bool IsFallback => category == PowerupCategory.Fallback;
    /// <summary>An evolution with no weapon to replace: it ascends the class's own weapon.</summary>
    public bool IsAscension => IsEvolution && evolvesFrom == null;

    public bool IsAvailableFor(ClassSO playerClass)
    {
        if (!classSpecific) return true;
        foreach (ClassSO usable in usableClasses)
        {
            if (usable == playerClass) return true;
        }
        return false;
    }

    /// <summary>Applies level <paramref name="levelIndex"/> (0-based) to the player.</summary>
    public void ApplyLevel(int levelIndex, IPlayer player)
    {
        foreach (PowerupEffect effect in levels[levelIndex].effects)
        {
            effect.Apply(player, this);
        }
    }
}
