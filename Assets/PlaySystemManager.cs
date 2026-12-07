using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Tracks score, experience and level for the current run.
/// Kills add score straight away and drop an experience orb; collecting orbs adds experience, which
/// raises LevelUp at each threshold, up to the level cap. The boss phase is started by MobSpawner
/// on a timer, not by level.
/// Orb values grow with play time (EnemyScaling.ExperienceMultiplier), so the thresholds below are
/// tuned against that: late levels cost more than they would with flat drops.
///
/// Experience needed for level L -> L+1 = base + linear*(L-1) + quadratic*(L-1)^2,
/// with the first earlyLevels level ups discounted (x0.5 for 1->2, easing to full cost by level 6),
/// Tuned for a 10-minute run (boss at 10:00): with the current XP supply (spawns + EnemyScaling xp curve)
/// this lands roughly level 2 at ~0:40, 5 at ~1:50, 10 at ~4:00 and ~20 when the boss arrives.
/// Right-click the component > "Log experience table" to print the curve.
/// </summary>
public class PlaySystemManager : MonoBehaviour
{
    [Header("Experience curve")]
    [Tooltip("Experience needed to go from level 1 to level 2.")]
    [SerializeField] int baseExperience = 120;
    [Tooltip("Extra experience added per level.")]
    [SerializeField] float linearGrowth = 205f;
    [Tooltip("Extra experience added per level squared; makes late levels ramp up.")]
    [SerializeField] float quadraticGrowth = 0f;
    [Tooltip("The first this-many level ups are discounted, easing from Early Start Factor up to full cost.")]
    [SerializeField] int earlyLevels = 5;
    [Tooltip("Cost multiplier for the very first level up (level 1 -> 2). Early kills are mostly 5-XP slimes, " +
             "so full-price early levels feel slow.")]
    [Range(0.1f, 1f)]
    [SerializeField] float earlyStartFactor = 0.5f;
    [Tooltip("Highest level the player can reach. No further level ups after it.")]
    [FormerlySerializedAs("bossLevel")]
    [SerializeField] int maxLevel = 40;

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
    /// <summary>Experience needed to finish the current level (0 once at the level cap).</summary>
    public int ExperienceForLevel => IsMaxLevel ? 0 : ExperienceRequired(Level);
    public bool IsMaxLevel => Level >= maxLevel;
    public int MaxLevel => maxLevel;

    /// <summary>Dev tools: grants exactly enough experience to finish the current level.</summary>
    public void DevLevelUp()
    {
        if (!IsMaxLevel) GainExperience(ExperienceForLevel - ExperienceIntoLevel);
    }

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
        StartCoroutine(GrantStartingLevelUps());
    }

    /// <summary>Free level-ups from the constellation. Waits a frame so the powerup menu has built its pool.</summary>
    System.Collections.IEnumerator GrantStartingLevelUps()
    {
        yield return null;
        IPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) yield break;
        int count = Mathf.RoundToInt(player.Stats.Get(StatType.StartingLevelUps));
        for (int i = 0; i < count && !IsMaxLevel; i++) GainExperience(ExperienceForLevel - ExperienceIntoLevel);
    }

    /// <summary>Experience needed to go from <paramref name="level"/> to the next level.</summary>
    public int ExperienceRequired(int level)
    {
        int n = Mathf.Max(0, level - 1);
        float cost = baseExperience + linearGrowth * n + quadraticGrowth * n * n;
        if (n < earlyLevels) cost *= Mathf.Lerp(earlyStartFactor, 1f, (float)n / Mathf.Max(1, earlyLevels));
        return Mathf.Max(1, Mathf.RoundToInt(cost));
    }

    void OnEnemyKilled(Enemy enemy)
    {
        IncreaseScore(Mathf.RoundToInt(enemy.ScoreValue * enemy.RewardMultiplier));

        int experience = Mathf.RoundToInt(EnemyScaling.ScaleExperience(enemy.Data.Experience) * enemy.RewardMultiplier);
        if (experience <= 0 || enemy is Boss) return; // A boss kill ends the run.
        IPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player != null)
        {
            float bonus = player.Stats.Get(StatType.ExperienceMultiplier);
            if (!Mathf.Approximately(bonus, 1f)) experience = Mathf.Max(1, Mathf.RoundToInt(experience * bonus));
        }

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
        for (int level = 1; level < maxLevel; level++)
        {
            total += ExperienceRequired(level);
            sb.AppendLine($"{level} -> {level + 1}: {ExperienceRequired(level)} ({total})");
        }
        Debug.Log(sb.ToString(), this);
    }
}
