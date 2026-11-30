using System;
using UnityEngine;

/// <summary>
/// Global gameplay event hub. Systems raise events here instead of calling each other directly,
/// so e.g. an Enemy doesn't need to know about the score system, loot, or the spawner.
/// Subscribers must unsubscribe in OnDisable/OnDestroy.
/// </summary>
public static class GameEvents
{
    /// <summary>Raised after the player for the current run has been spawned and initialised.</summary>
    public static event Action<IPlayer> PlayerSpawned;

    /// <summary>Raised when the player's health reaches zero.</summary>
    public static event Action<IPlayer> PlayerDied;

    /// <summary>Raised when an enemy dies (before it is returned to its pool).</summary>
    public static event Action<Enemy> EnemyKilled;

    /// <summary>Raised when the score changes. Arg: new score.</summary>
    public static event Action<int> ScoreChanged;

    /// <summary>Raised when the player levels up. Arg: new level.</summary>
    public static event Action<int> LevelUp;

    /// <summary>Raised when experience changes. Args: experience into the current level, experience needed for it (0 at max level), level.</summary>
    public static event Action<int, int, int> ExperienceChanged;

    /// <summary>Raised once per run when the boss phase begins.</summary>
    public static event Action BossPhaseStarted;

    /// <summary>Raised when a boss becomes active.</summary>
    public static event Action<Boss> BossSpawned;

    /// <summary>Raised when a boss that ends the run is defeated.</summary>
    public static event Action BossDefeated;

    /// <summary>Raised when persistent gold changes. Arg: new total.</summary>
    public static event Action<int> GoldChanged;

    /// <summary>Raised when the game state changes. Args: previous, current.</summary>
    public static event Action<GameManager.GameState, GameManager.GameState> StateChanged;

    /// <summary>Raised when the player loses health to a hit. Arg: damage taken.</summary>
    public static event Action<int> PlayerDamaged;

    /// <summary>Raised when the player picks up a health pod.</summary>
    public static event Action HealthPodCollected;

    public static void RaisePlayerSpawned(IPlayer player) => PlayerSpawned?.Invoke(player);
    public static void RaisePlayerDied(IPlayer player) => PlayerDied?.Invoke(player);
    public static void RaiseEnemyKilled(Enemy enemy) => EnemyKilled?.Invoke(enemy);
    public static void RaiseScoreChanged(int score) => ScoreChanged?.Invoke(score);
    public static void RaiseLevelUp(int level) => LevelUp?.Invoke(level);
    public static void RaiseExperienceChanged(int intoLevel, int needed, int level) =>
        ExperienceChanged?.Invoke(intoLevel, needed, level);
    public static void RaiseBossPhaseStarted()=> BossPhaseStarted?.Invoke();
    public static void RaiseBossSpawned(Boss boss) => BossSpawned?.Invoke(boss);
    public static void RaiseBossDefeated() => BossDefeated?.Invoke();
    public static void RaiseGoldChanged(int gold) => GoldChanged?.Invoke(gold);
    public static void RaiseStateChanged(GameManager.GameState previous, GameManager.GameState current) =>
        StateChanged?.Invoke(previous, current);
    public static void RaisePlayerDamaged(int amount) => PlayerDamaged?.Invoke(amount);
    public static void RaiseHealthPodCollected() => HealthPodCollected?.Invoke();

    // Static events survive play sessions when "Enter Play Mode Options" disables domain reload.
    // Clear them on startup so stale subscribers from a previous session can't leak in.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        PlayerSpawned = null;
        PlayerDied = null;
        EnemyKilled = null;
        ScoreChanged = null;
        LevelUp = null;
        ExperienceChanged = null;
        BossPhaseStarted = null;
        BossSpawned = null;
        BossDefeated = null;
        GoldChanged = null;
        StateChanged = null;
        PlayerDamaged = null;
        HealthPodCollected = null;
    }
}
