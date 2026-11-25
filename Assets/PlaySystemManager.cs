using UnityEngine;

/// <summary>
/// Tracks score, experience and level for the current run.
/// Kills add score straight away and drop an experience orb; collecting orbs adds experience, which
/// raises LevelUp at each threshold. Reaching the final level starts the boss phase.
/// Orb values grow with play time (EnemyScaling.ExperienceMultiplier), so the thresholds below are
/// tuned against that: late levels cost more than they would with flat drops.
///
/// Experience needed for level L -> L+1 = base + linear*(L-1) + quadratic*(L-1)^2,
/// so the first levels come after a couple of kills and later ones take noticeably longer.
/// Right-click the component > "Log experience table" to print the curve.
/// </summary>
public class PlaySystemManager : MonoBehaviour
{
    [Header("Experience curve")]
    [Tooltip("Experience needed to go from level 1 to level 2.")]
    [SerializeField] int baseExperience = 20;
    [Tooltip("Extra experience added per level.")]
    [SerializeField] float linearGrowth = 6f;
    [Tooltip("Extra experience added per level squared; makes late levels ramp up.")]
    [SerializeField] float quadraticGrowth = 1.1f;
    [Tooltip("Reaching this level starts the boss phase. No further level ups after it.")]
    [SerializeField] int bossLevel = 26;

    [Header("Experience orbs")]
    [Tooltip("Dropped where an enemy dies. If unassigned, kills grant experience directly.")]
    [SerializeField] ExperienceOrb experienceOrbPrefab;
    [Tooltip("Above this many orbs on the ground, new drops merge into existing orbs instead.")]
    [SerializeField] int maxOrbsOnGround = 200;

    public int Score { get; private set; }
    public int Level { get; private set; } = 1;
    /// <summary>Total experience collected this run.</summary>
    public int TotalExperience { get; private set; }
    /// <summary>Experience collected towards the next level.</summary>
    public int ExperienceIntoLevel { get; private set; }
    /// <summary>Experience needed to finish the current level (0 once at the boss level).</summary>
    public int ExperienceForLevel => IsMaxLevel ? 0 : ExperienceRequired(Level);
    public bool IsMaxLevel => Level >= bossLevel;

    bool bossPhaseStarted;

    void OnEnable()
    {
        GameEvents.EnemyKilled += OnEnemyKilled;
    }

    void OnDisable()
    {
        GameEvents.EnemyKilled -= OnEnemyKilled;
    }

    void Start()
    {
        RefreshScoreText();
        RaiseExperienceChanged();
    }

    /// <summary>Experience needed to go from <paramref name="level"/> to the next level.</summary>
    public int ExperienceRequired(int level)
    {
        int n = Mathf.Max(0, level - 1);
        return Mathf.Max(1, Mathf.RoundToInt(baseExperience + linearGrowth * n + quadraticGrowth * n * n));
    }

    void OnEnemyKilled(Enemy enemy)
    {
        IncreaseScore(enemy.ScoreValue);

        int experience = EnemyScaling.ScaleExperience(enemy.Data.Experience);
        if (experience <= 0 || enemy is Boss) return; // A boss kill ends the run.

        if (experienceOrbPrefab == null) GainExperience(experience);
        else ExperienceOrb.Drop(experienceOrbPrefab, enemy.transform.position, experience, maxOrbsOnGround);
    }

    public void IncreaseScore(int amount)
    {
        Score += amount;
        RefreshScoreText();
        GameEvents.RaiseScoreChanged(Score);
    }

    public void GainExperience(int amount)
    {
        if (amount <= 0) return;

        TotalExperience += amount;
        ExperienceIntoLevel += amount;

        while (!IsMaxLevel && ExperienceIntoLevel >= ExperienceRequired(Level))
        {
            ExperienceIntoLevel -= ExperienceRequired(Level);
            Level++;
            GameEvents.RaiseLevelUp(Level);
        }

        if (IsMaxLevel) ExperienceIntoLevel = 0;
        RaiseExperienceChanged();

        if (!bossPhaseStarted && IsMaxLevel)
        {
            bossPhaseStarted = true;
            GameEvents.RaiseBossPhaseStarted();
        }
    }

    void RaiseExperienceChanged() =>
        GameEvents.RaiseExperienceChanged(ExperienceIntoLevel, ExperienceForLevel, Level);

    void RefreshScoreText()
    {
        var context = GameplayContext.Current;
        if (context != null && context.ScoreText != null) context.ScoreText.text = Score.ToString();
    }

    [ContextMenu("Log experience table")]
    void LogExperienceTable()
    {
        var sb = new System.Text.StringBuilder("Level -> next: needed (running total)\n");
        int total = 0;
        for (int level = 1; level < bossLevel; level++)
        {
            total += ExperienceRequired(level);
            sb.AppendLine($"{level} -> {level + 1}: {ExperienceRequired(level)} ({total})");
        }
        Debug.Log(sb.ToString(), this);
    }
}
