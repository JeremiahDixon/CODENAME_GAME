using UnityEngine;

/// <summary>
/// Lifetime player stats that unlock requirements are checked against, saved in PlayerPrefs.
/// Values are cached in memory; call Save() at the end of a run (GameManager does this).
/// </summary>
public static class PlayerProgress
{
    const string TOTAL_KILLS_KEY = "stat_total_kills";
    const string BEST_LEVEL_KEY = "stat_best_player_level";
    const string BEST_SURVIVAL_KEY = "stat_best_survival_seconds";
    const string LEVEL_CLEARED_KEY_PREFIX = "level_cleared_";

    static bool loaded;
    static int totalKills;
    static int bestPlayerLevel;
    static float bestSurvivalSeconds;

    /// <summary>Enemies killed across all runs.</summary>
    public static int TotalKills { get { Load(); return totalKills; } }
    /// <summary>Highest player level reached in a single run.</summary>
    public static int BestPlayerLevel { get { Load(); return bestPlayerLevel; } }
    /// <summary>Longest run, in seconds of play time.</summary>
    public static float BestSurvivalSeconds { get { Load(); return bestSurvivalSeconds; } }

    public static void AddKill()
    {
        Load();
        totalKills++;
        PlayerPrefs.SetInt(TOTAL_KILLS_KEY, totalKills);
    }

    public static void RecordPlayerLevel(int level)
    {
        Load();
        if (level <= bestPlayerLevel) return;
        bestPlayerLevel = level;
        PlayerPrefs.SetInt(BEST_LEVEL_KEY, bestPlayerLevel);
    }

    public static void RecordSurvivalTime(float seconds)
    {
        Load();
        if (seconds <= bestSurvivalSeconds) return;
        bestSurvivalSeconds = seconds;
        PlayerPrefs.SetFloat(BEST_SURVIVAL_KEY, bestSurvivalSeconds);
    }

    public static bool IsLevelCleared(string sceneName) => PlayerPrefs.GetInt(LEVEL_CLEARED_KEY_PREFIX + sceneName, 0) == 1;

    public static void MarkLevelCleared(string sceneName)
    {
        PlayerPrefs.SetInt(LEVEL_CLEARED_KEY_PREFIX + sceneName, 1);
        Save();
    }

    public static void Save() => PlayerPrefs.Save();

    /// <summary>Wipes the stats and the given levels' cleared flags. Dev tools only.</summary>
    public static void ResetAll(System.Collections.Generic.IEnumerable<string> levelScenes)
    {
        PlayerPrefs.DeleteKey(TOTAL_KILLS_KEY);
        PlayerPrefs.DeleteKey(BEST_LEVEL_KEY);
        PlayerPrefs.DeleteKey(BEST_SURVIVAL_KEY);
        if (levelScenes != null)
            foreach (string scene in levelScenes) PlayerPrefs.DeleteKey(LEVEL_CLEARED_KEY_PREFIX + scene);
        PlayerPrefs.Save();
        loaded = false;
    }

    static void Load()
    {
        if (loaded) return;
        totalKills = PlayerPrefs.GetInt(TOTAL_KILLS_KEY, 0);
        bestPlayerLevel = PlayerPrefs.GetInt(BEST_LEVEL_KEY, 0);
        bestSurvivalSeconds = PlayerPrefs.GetFloat(BEST_SURVIVAL_KEY, 0f);
        loaded = true;
    }

    // Re-read from PlayerPrefs on each play session (in case domain reload is disabled).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => loaded = false;
}
