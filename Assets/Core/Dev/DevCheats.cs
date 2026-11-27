using UnityEngine;

/// <summary>
/// Testing switches read by gameplay code. Toggled from the DevTools overlay (F1) in the editor
/// and development builds; in release builds nothing sets them, so they stay off.
/// </summary>
public static class DevCheats
{
    /// <summary>The player ignores all incoming damage.</summary>
    public static bool GodMode;

    /// <summary>Any hit kills a regular (non-boss) enemy.</summary>
    public static bool OneHitKills;

    /// <summary>The spawner stops spawning enemies on its timers (play time still advances).</summary>
    public static bool SpawningPaused;

    /// <summary>Level-ups apply a random offered powerup instead of opening the menu.</summary>
    public static bool AutoPickPowerups;

    /// <summary>Level-ups don't offer a powerup at all (used when jumping many levels at once).</summary>
    public static bool SkipPowerups;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        GodMode = false;
        OneHitKills = false;
        SpawningPaused = false;
        AutoPickPowerups = false;
        SkipPowerups = false;
    }
}
