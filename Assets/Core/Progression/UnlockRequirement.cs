using System;
using UnityEngine;

public enum UnlockCondition
{
    [Tooltip("Available from the start.")]
    None,
    [Tooltip("Beat the boss of Level Scene.")]
    ClearLevel,
    [Tooltip("Reach player level Amount in a single run.")]
    ReachPlayerLevel,
    [Tooltip("Kill Amount enemies in total, across all runs.")]
    TotalKills,
    [Tooltip("Survive Amount minutes in a single run.")]
    SurviveMinutes,
}

/// <summary>What the player has to do to unlock a class or level. Checked against PlayerProgress.</summary>
[Serializable]
public class UnlockRequirement
{
    public UnlockCondition condition;
    [Tooltip("Target for ReachPlayerLevel / TotalKills / SurviveMinutes.")]
    [Min(0)] public int amount;
    [Tooltip("Scene name for ClearLevel.")]
    public string levelScene;
    [Tooltip("Optional: replaces the generated requirement text shown to the player.")]
    public string descriptionOverride;

    public bool IsMet()
    {
        switch (condition)
        {
            case UnlockCondition.None: return true;
            case UnlockCondition.ClearLevel: return PlayerProgress.IsLevelCleared(levelScene);
            case UnlockCondition.ReachPlayerLevel: return PlayerProgress.BestPlayerLevel >= amount;
            case UnlockCondition.TotalKills: return PlayerProgress.TotalKills >= amount;
            case UnlockCondition.SurviveMinutes: return PlayerProgress.BestSurvivalSeconds >= amount * 60f;
            default: return false;
        }
    }

    /// <summary>What to do, e.g. "Reach level 10 in a single run".</summary>
    public string Describe()
    {
        if (!string.IsNullOrEmpty(descriptionOverride)) return descriptionOverride;
        switch (condition)
        {
            case UnlockCondition.None: return "Available from the start";
            case UnlockCondition.ClearLevel: return $"Defeat the boss of {Unlocks.LevelDisplayName(levelScene)}";
            case UnlockCondition.ReachPlayerLevel: return $"Reach level {amount} in a single run";
            case UnlockCondition.TotalKills: return $"Defeat {amount:N0} enemies (all runs)";
            case UnlockCondition.SurviveMinutes: return $"Survive {amount} minutes in a single run";
            default: return "";
        }
    }

    /// <summary>How far along the player is, e.g. "Best: 7 / 10". Empty when there's nothing to count.</summary>
    public string Progress()
    {
        switch (condition)
        {
            case UnlockCondition.ReachPlayerLevel:
                return $"Best: {Mathf.Min(PlayerProgress.BestPlayerLevel, amount)} / {amount}";
            case UnlockCondition.TotalKills:
                return $"{Mathf.Min(PlayerProgress.TotalKills, amount):N0} / {amount:N0}";
            case UnlockCondition.SurviveMinutes:
                float best = Mathf.Min(PlayerProgress.BestSurvivalSeconds, amount * 60f);
                return $"Best: {(int)best / 60}:{(int)best % 60:00} / {amount}:00";
            default:
                return "";
        }
    }
}
