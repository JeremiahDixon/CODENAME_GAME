using UnityEngine;

/// <summary>
/// How much tougher enemies get as a run goes on. Assign one to a level's MobSpawnerSO
/// (levels without one use the defaults below).
///
/// Regular enemies: health and damage are multiplied by the curves, read at the current play time
/// in minutes, then by the level's base multipliers. Bosses ignore play time: they arrive at a fixed
/// player level, so they only use the boss multipliers.
///
/// Right-click the asset > "Log scaling table" to print the multipliers minute by minute.
/// </summary>
[CreateAssetMenu(fileName = "EnemyScalingSO", menuName = "Scriptable Objects/EnemyScalingSO")]
public class EnemyScalingSO : ScriptableObject
{
    [Header("Level difficulty")]
    [Tooltip("Applied to every regular enemy's health in this level, on top of the curve. Use it to make later levels tougher.")]
    [Min(0.01f)] public float baseHealthMultiplier = 1f;
    [Tooltip("Applied to damage from regular enemies in this level, on top of the curve.")]
    [Min(0.01f)] public float baseDamageMultiplier = 1f;

    [Header("Ramp over the run (x = minutes played, y = multiplier). Tuned for a 10-minute run (boss at 10:00).")]
    [Tooltip("Enemy max health multiplier. Should grow faster than the player's passive damage growth so powerup picks matter.")]
    public AnimationCurve healthOverTime = Linear(
        (0f, 0.85f), (2f, 1.3f), (4f, 1.9f), (6f, 2.7f), (8f, 3.6f), (10f, 4.6f), (12f, 6f), (14f, 7.5f));
    [Tooltip("Enemy damage multiplier. Keep it roughly in step with the player's max health growth. " +
             "Starts low (opening grace: no defensive picks yet) and rejoins the main line at 3:00.")]
    public AnimationCurve damageOverTime = Linear(
        (0f, 0.6f), (1.5f, 0.85f), (3f, 1.21f), (4f, 1.3f), (6f, 1.55f), (8f, 1.85f), (10f, 2.2f), (12f, 2.55f), (14f, 2.9f));
    [Tooltip("Experience multiplier for enemy drops. Kept below the health curve on purpose: tougher enemies pay more, " +
             "but not fully, so late levels still slow down a little. PlaySystemManager's thresholds are tuned against this.")]
    public AnimationCurve experienceOverTime = Linear(
        (0f, 1f), (2f, 1.15f), (4f, 1.37f), (6f, 1.65f), (8f, 1.97f), (10f, 2.3f), (12f, 2.65f), (14f, 3f));

    /// <summary>Straight lines between the points (Keyframe's default flat tangents make steps at every point).</summary>
    public static AnimationCurve Linear(params (float time, float value)[] points)
    {
        var keys = new Keyframe[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float inSlope = i > 0 ? (points[i].value - points[i - 1].value) / (points[i].time - points[i - 1].time) : 0f;
            float outSlope = i < points.Length - 1 ? (points[i + 1].value - points[i].value) / (points[i + 1].time - points[i].time) : inSlope;
            if (i == 0) inSlope = outSlope;
            keys[i] = new Keyframe(points[i].time, points[i].value, inSlope, outSlope);
        }
        return new AnimationCurve(keys);
    }

    [Header("Bosses")]
    [Min(0.01f)] public float bossHealthMultiplier = 1f;
    [Tooltip("Applied to all damage the player takes once the boss phase starts (boss attacks and any minions).")]
    [Min(0.01f)] public float bossDamageMultiplier = 1f;

    public float HealthMultiplierAt(float minutes) => baseHealthMultiplier * Mathf.Max(0.01f, healthOverTime.Evaluate(minutes));
    public float DamageMultiplierAt(float minutes) => baseDamageMultiplier * Mathf.Max(0.01f, damageOverTime.Evaluate(minutes));
    public float ExperienceMultiplierAt(float minutes) => Mathf.Max(0.01f, experienceOverTime.Evaluate(minutes));

    [ContextMenu("Log scaling table")]
    void LogScalingTable()
    {
        var sb = new System.Text.StringBuilder($"{name}: minute -> enemy health x / damage x / experience x\n");
        for (int minute = 0; minute <= 14; minute++)
        {
            sb.AppendLine($"{minute,2}: {HealthMultiplierAt(minute):0.00} / {DamageMultiplierAt(minute):0.00} / {ExperienceMultiplierAt(minute):0.00}");
        }
        sb.AppendLine($"Boss: {bossHealthMultiplier:0.00} / {bossDamageMultiplier:0.00}");
        Debug.Log(sb.ToString(), this);
    }
}
