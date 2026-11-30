using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Which classes and levels the player can use. Requirements come from Resources/UnlockConfig;
/// once one is met it stays unlocked (saved as "unlocked_class_X" / "unlocked_level_X").
/// </summary>
public static class Unlocks
{
    const string CLASS_FLAG_PREFIX = "unlocked_class_";
    const string LEVEL_FLAG_PREFIX = "unlocked_level_";

    static UnlockConfig config;

    public static UnlockConfig Config
    {
        get
        {
            if (config == null)
            {
                config = Resources.Load<UnlockConfig>("UnlockConfig");
                if (config == null)
                {
                    Debug.LogWarning("No Resources/UnlockConfig asset; using the default unlock requirements.");
                    config = UnlockConfig.CreateDefault();
                }
            }
            return config;
        }
    }

    public static UnlockConfig.Entry ClassEntry(string className) => Find(Config.classes, className);
    public static UnlockConfig.Entry LevelEntry(string sceneName) => Find(Config.levels, sceneName);

    public static bool IsClassUnlocked(string className) => IsUnlocked(ClassEntry(className), CLASS_FLAG_PREFIX);
    public static bool IsLevelUnlocked(string sceneName) => IsUnlocked(LevelEntry(sceneName), LEVEL_FLAG_PREFIX);

    /// <summary>Requirement text plus progress, e.g. "Reach level 10 in a single run\nBest: 7 / 10".</summary>
    public static string ClassRequirementText(string className) => RequirementText(ClassEntry(className));
    public static string LevelRequirementText(string sceneName) => RequirementText(LevelEntry(sceneName));

    public static string LevelDisplayName(string sceneName)
    {
        var entry = LevelEntry(sceneName);
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : sceneName;
    }

    /// <summary>
    /// Saves an unlock for every requirement that is now met, and returns a line for each one that's new
    /// (e.g. "New class: Orc"). Requirements that were already met before have already been saved and aren't returned.
    /// </summary>
    public static List<string> CollectNewUnlocks()
    {
        var unlocked = new List<string>();
        Collect(Config.classes, CLASS_FLAG_PREFIX, "New class: ", unlocked);
        Collect(Config.levels, LEVEL_FLAG_PREFIX, "New level: ", unlocked);
        if (unlocked.Count > 0) PlayerPrefs.Save();
        return unlocked;
    }

    /// <summary>Dev tools: unlock everything.</summary>
    public static void UnlockAll()
    {
        foreach (var entry in Config.classes) PlayerPrefs.SetInt(CLASS_FLAG_PREFIX + entry.id, 1);
        foreach (var entry in Config.levels) PlayerPrefs.SetInt(LEVEL_FLAG_PREFIX + entry.id, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Dev tools: back to a fresh save (also wipes stats, level clears, constellation stars and gold).</summary>
    public static void ResetAll()
    {
        var scenes = new List<string>();
        foreach (var entry in Config.classes) PlayerPrefs.DeleteKey(CLASS_FLAG_PREFIX + entry.id);
        foreach (var entry in Config.levels)
        {
            PlayerPrefs.DeleteKey(LEVEL_FLAG_PREFIX + entry.id);
            scenes.Add(entry.id);
        }
        PlayerProgress.ResetAll(scenes);
        Constellation.ResetAll();
        Reliquary.ResetAll();
        GameManager.ResetSavedGold();
    }

    static bool IsUnlocked(UnlockConfig.Entry entry, string prefix)
    {
        if (entry == null || entry.requirement == null) return true; // Not configured = open.
        return PlayerPrefs.GetInt(prefix + entry.id, 0) == 1 || entry.requirement.IsMet();
    }

    static void Collect(UnlockConfig.Entry[] entries, string prefix, string label, List<string> unlocked)
    {
        if (entries == null) return;
        foreach (var entry in entries)
        {
            if (entry == null || entry.requirement == null) continue;
            if (PlayerPrefs.GetInt(prefix + entry.id, 0) == 1 || !entry.requirement.IsMet()) continue;
            PlayerPrefs.SetInt(prefix + entry.id, 1);
            // Things open from the start aren't news.
            if (entry.requirement.condition != UnlockCondition.None) unlocked.Add(label + entry.displayName);
        }
    }

    static string RequirementText(UnlockConfig.Entry entry)
    {
        if (entry == null || entry.requirement == null) return "";
        string progress = entry.requirement.Progress();
        return string.IsNullOrEmpty(progress) ? entry.requirement.Describe() : entry.requirement.Describe() + "\n" + progress;
    }

    static UnlockConfig.Entry Find(UnlockConfig.Entry[] entries, string id)
    {
        if (entries == null || string.IsNullOrEmpty(id)) return null;
        foreach (var entry in entries)
            if (entry != null && string.Equals(entry.id, id, StringComparison.OrdinalIgnoreCase)) return entry;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => config = null;
}
