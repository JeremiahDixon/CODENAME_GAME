using UnityEngine;

/// <summary>
/// Current enemy scaling for the run in progress. MobSpawner starts it and feeds it play time;
/// Enemy reads it when spawning and the player reads it when taking damage, so every damage
/// source (melee, projectiles, gas, boss attacks) is scaled in one place.
/// Outside a run (or with no spawner) everything is 1x.
/// </summary>
public static class EnemyScaling
{
    static EnemyScalingSO profile;
    static float minutes;
    static bool bossPhase;

    /// <summary>Health multiplier for regular enemies spawned now.</summary>
    public static float HealthMultiplier => profile != null ? profile.HealthMultiplierAt(minutes) : 1f;

    /// <summary>Multiplier for damage the player takes right now.</summary>
    public static float DamageMultiplier
    {
        get
        {
            if (profile == null) return 1f;
            return bossPhase ? profile.bossDamageMultiplier : profile.DamageMultiplierAt(minutes);
        }
    }

    /// <summary>Multiplier for experience dropped by enemies killed now.</summary>
    public static float ExperienceMultiplier => profile != null ? profile.ExperienceMultiplierAt(minutes) : 1f;

    public static float BossHealthMultiplier => profile != null ? profile.bossHealthMultiplier : 1f;

    /// <summary>Starts a new run with <paramref name="scaling"/> (null = built-in defaults).</summary>
    public static void Begin(EnemyScalingSO scaling)
    {
        profile = scaling != null ? scaling : ScriptableObject.CreateInstance<EnemyScalingSO>();
        minutes = 0f;
        bossPhase = false;
    }

    public static void SetPlayTime(float seconds) => minutes = seconds / 60f;

    public static void EnterBossPhase() => bossPhase = true;

    /// <summary>Enemy health bonus the player's own stars add (e.g. Midas). 1 outside a run.</summary>
    static float PlayerEnemyHealthMultiplier
    {
        get
        {
            IPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            return player != null ? Mathf.Max(0.1f, player.Stats.Get(StatType.EnemyHealthMultiplier)) : 1f;
        }
    }

    public static int ScaleHealth(int baseHp, bool isBoss)
    {
        float multiplier = (isBoss ? BossHealthMultiplier : HealthMultiplier) * PlayerEnemyHealthMultiplier;
        return Mathf.Max(1, Mathf.RoundToInt(baseHp * multiplier));
    }

    public static int ScaleDamage(int baseDamage) =>
        baseDamage <= 0 ? baseDamage : Mathf.Max(1, Mathf.RoundToInt(baseDamage * DamageMultiplier));

    public static int ScaleExperience(int baseExperience) =>
        baseExperience <= 0 ? baseExperience : Mathf.Max(1, Mathf.RoundToInt(baseExperience * ExperienceMultiplier));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        profile = null;
        minutes = 0f;
        bossPhase = false;
    }
}
