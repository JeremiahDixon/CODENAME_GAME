using System;
using UnityEngine;

/// <summary>
/// Unlock requirements for every class and level, in one place. The live copy is
/// Assets/Resources/UnlockConfig.asset (loaded by Unlocks). Classes/levels not listed here are unlocked.
/// </summary>
[CreateAssetMenu(fileName = "UnlockConfig", menuName = "Scriptable Objects/Unlock Config")]
public class UnlockConfig : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("ClassSO.className for classes, scene name for levels.")]
        public string id;
        [Tooltip("Name shown to the player.")]
        public string displayName;
        public UnlockRequirement requirement = new UnlockRequirement();
    }

    public Entry[] classes = Array.Empty<Entry>();
    public Entry[] levels = Array.Empty<Entry>();

    /// <summary>The starting setup: Soldier and Dark Forest open, everything else locked.</summary>
    public static UnlockConfig CreateDefault()
    {
        var config = CreateInstance<UnlockConfig>();
        config.ApplyDefaults();
        return config;
    }

    public void ApplyDefaults()
    {
        classes = new[]
        {
            Make("Soldier", "Soldier", UnlockCondition.None),
            Make("Orc", "Orc", UnlockCondition.ReachPlayerLevel, amount: 10),
            Make("Reaper", "Reaper", UnlockCondition.SurviveMinutes, amount: 10),
            Make("Tinkerer", "Tinkerer", UnlockCondition.TotalKills, amount: 3000),
        };
        levels = new[]
        {
            Make("VS", "Dark Forest", UnlockCondition.None),
            Make("VS 2", "Heatwave Ruins", UnlockCondition.ClearLevel, scene: "VS"),
            Make("VS 3", "Crimson Crypt", UnlockCondition.ClearLevel, scene: "VS 2"),
        };
    }

    static Entry Make(string id, string displayName, UnlockCondition condition, int amount = 0, string scene = "") => new Entry
    {
        id = id,
        displayName = displayName,
        requirement = new UnlockRequirement { condition = condition, amount = amount, levelScene = scene },
    };
}
