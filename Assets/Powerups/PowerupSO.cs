using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A powerup and what each of its levels does. Picking the powerup applies the next level's effects.
/// Max level = number of entries in <see cref="levels"/>.
/// </summary>
[CreateAssetMenu(fileName = "PowerupSO", menuName = "Scriptable Objects/PowerupSO")]
public class PowerupSO : ScriptableObject
{
    public string powerupName;
    public Sprite sprite;
    [Tooltip("If set, only the classes in Usable Classes can be offered this powerup.")]
    public bool classSpecific;
    public ClassSO[] usableClasses;
    public List<PowerupLevel> levels = new List<PowerupLevel>();

    public int MaxLevel => levels.Count;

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
