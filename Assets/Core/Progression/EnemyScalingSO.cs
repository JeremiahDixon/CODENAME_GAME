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

    [Header("Ramp over the run (x = minutes played, y = multiplier)")]
    [Tooltip("Enemy max health multiplier. Should grow faster than the player's passive damage growth so powerup picks matter.")]
    public AnimationCurve healthOverTime = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(5f, 1.6f), new Keyframe(10f, 2.6f), new Keyframe(15f, 4f), new Keyframe(20f, 6f));
    [Tooltip("Enemy damage multiplier. Keep it roughly in step with the player's max health growth.")]
    public AnimationCurve damageOverTime = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(5f, 1.25f), new Keyframe(10f, 1.6f), new Keyframe(15f, 2f), new Keyframe(20f, 2.5f));
    [Tooltip("Experience multiplier for enemy drops. Kept below the health curve on purpose: tougher enemies pay more, " +
             "but not fully, so late levels still slow down a little. PlaySystemManager's thresholds are tuned against this.")]
    public AnimationCurve experienceOverTime = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(5f, 1.3f), new Keyframe(10f, 1.75f), new Keyframe(15f, 2.3f), new Keyframe(20f, 3f));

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
        for (int minute = 0; minute <= 20; minute++)
        {
            sb.AppendLine($"{minute,2}: {HealthMultiplierAt(minute):0.00} / {DamageMultiplierAt(minute):0.00} / {ExperienceMultiplierAt(minute):0.00}");
        }
        sb.AppendLine($"Boss: {bossHealthMultiplier:0.00} / {bossDamageMultiplier:0.00}");
        Debug.Log(sb.ToString(), this);
    }
}
