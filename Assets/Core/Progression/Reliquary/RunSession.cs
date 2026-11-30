using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One run's Reliquary side: at the start it spends the saved loadout (burns the candle, takes the item
/// and add-ons), applies the candle and sets <see cref="Modifiers"/>; during the run it counts what
/// Essence is scored on; at the end it awards Essence and returns the item if it was kept.
/// GameManager calls <see cref="Begin"/> when the player spawns and <see cref="Finish"/> when the run ends
/// (death, boss kill, or leaving the scene mid-run, which counts as a death for the item).
/// </summary>
public static class RunSession
{
    public enum RunEnd { Death, BossDefeated, Quit }

    public enum Grade { None, Bronze, Silver, Gold, Radiant }

    public class CategoryResult
    {
        public EssenceCategory category;
        public int essence;
        public int cap;
        public float bonus;
        public Grade grade;
    }

    /// <summary>What the end screen shows.</summary>
    public class Results
    {
        public RunEnd end;
        public readonly List<CategoryResult> categories = new List<CategoryResult>();
        public int total;
        public CandleDef candle;
        public ItemDef item;
        public bool itemKept;
    }

    static readonly object ModifierSource = new object();

    public static bool Active { get; private set; }
    /// <summary>The current run's candle rules (all neutral outside a run).</summary>
    public static RunModifiers Modifiers { get; private set; } = RunModifiers.None;
    public static CandleDef Candle { get; private set; }
    public static ItemDef Item { get; private set; }
    public static IReadOnlyList<AddonDef> Addons => addons;
    /// <summary>The last finished run, for the end screen.</summary>
    public static Results Last { get; private set; }

    static readonly List<AddonDef> addons = new List<AddonDef>();
    static IPlayer player;
    static int kills;
    static int healthPods;
    static float aliveSeconds;
    static int noHitMinutes;
    static bool hitThisMinute;
    static Boss boss;
    static bool bossKilled;

    #region Start

    public static void Begin(IPlayer runPlayer)
    {
        if (Active) Finish(RunEnd.Quit);
        if (runPlayer == null) return;

        player = runPlayer;
        Active = true;
        Last = null;
        kills = healthPods = noHitMinutes = 0;
        aliveSeconds = 0f;
        hitThisMinute = false;
        boss = null;
        bossKilled = false;
        addons.Clear();

        string classId = player.Class != null ? player.Class.className : "";
        RunLoadout.Resolve(classId, out CandleDef candle, out ItemDef item, out List<AddonDef> resolvedAddons, out List<string> dropped);

        // Everything brought is spent now; the item comes back at the end if it was kept.
        if (candle != null && !Reliquary.Take(candle.id)) candle = null;
        if (item != null && !Reliquary.Take(item.id)) item = null;
        if (item != null)
            foreach (AddonDef addon in resolvedAddons)
                if (Reliquary.Take(addon.id)) addons.Add(addon);

        Candle = candle;
        Item = item;
        Modifiers = candle != null && candle.modifiers != null ? candle.modifiers.Clone() : RunModifiers.None;
        if (candle != null) ApplyEffects(player, candle.effects);

        if (item != null) ((Component)player).gameObject.AddComponent<RunItemController>().Setup(player, item, addons);

        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
        GameEvents.HealthPodCollected += OnHealthPod;
        GameEvents.BossSpawned += OnBossSpawned;
        GameEvents.BossDefeated += OnBossDefeated;

        RunHud.Create(candle, item);
        RunCosmetics.Apply(player, classId);
        if (candle != null) RunHud.Announce($"<color=#FFD54A>{candle.displayName}</color> burns", candle.description.Replace("\n", "  ·  "));
        if (dropped.Count > 0) RunHud.Announce("Left behind", string.Join(", ", dropped) + " (not owned or not usable)");
    }

    /// <summary>Applies candle stat effects the same way lit Constellation stars are applied.</summary>
    static void ApplyEffects(IPlayer target, List<StarEffect> effects)
    {
        int flatHealth = 0;
        float percentHealth = 0f;
        foreach (StarEffect effect in effects)
        {
            switch (effect.type)
            {
                case StarEffectType.Stat:
                    target.Stats.AddModifier(effect.stat, new StatModifier(effect.modifierKind, effect.amount, ModifierSource));
                    break;
                case StarEffectType.MaxHealthFlat:
                    flatHealth += Mathf.RoundToInt(effect.amount);
                    break;
                case StarEffectType.MaxHealthPercent:
                    percentHealth += effect.amount;
                    break;
            }
        }
        if (flatHealth != 0 || percentHealth != 0f)
            target.Health.SetMaxAndFill(Mathf.RoundToInt((target.Health.Max + flatHealth) * (1f + percentHealth)));
    }

    #endregion

    #region Tracking

    /// <summary>Called every frame by the HUD while the game is running (time alive, no-hit minutes).</summary>
    public static void Tick(float deltaTime)
    {
        if (!Active) return;
        int minuteBefore = Mathf.FloorToInt(aliveSeconds / 60f);
        aliveSeconds += deltaTime;
        if (Mathf.FloorToInt(aliveSeconds / 60f) > minuteBefore)
        {
            if (!hitThisMinute) noHitMinutes++;
            hitThisMinute = false;
        }
    }

    public static float AliveSeconds => aliveSeconds;

    static void OnEnemyKilled(Enemy enemy)
    {
        if (!(enemy is Boss)) kills++;
    }

    static void OnPlayerDamaged(int amount) => hitThisMinute = true;

    static void OnHealthPod() => healthPods++;

    static void OnBossSpawned(Boss spawned) => boss = spawned;

    static void OnBossDefeated() => bossKilled = true;

    #endregion

    #region End

    public static void Finish(RunEnd end)
    {
        if (!Active) return;
        Active = false;

        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.PlayerDamaged -= OnPlayerDamaged;
        GameEvents.HealthPodCollected -= OnHealthPod;
        GameEvents.BossSpawned -= OnBossSpawned;
        GameEvents.BossDefeated -= OnBossDefeated;

        ReliquaryConfigSO config = Reliquary.Config;
        var results = new Results { end = end, candle = Candle, item = Item };

        int runGold = GameManager.Instance != null ? GameManager.Instance.RunGold : 0;
        float bossFraction = 0f;
        if (end == RunEnd.BossDefeated || bossKilled) bossFraction = 1f;
        else if (boss != null && boss.MaxHp > 0) bossFraction = Mathf.Clamp01(1f - boss.CurrentHp / (float)boss.MaxHp);

        AddCategory(results, config, EssenceCategory.Slaughter, kills / Mathf.Max(0.01f, config.killsPerEssence));
        AddCategory(results, config, EssenceCategory.Endurance, aliveSeconds / 60f * config.essencePerMinute + noHitMinutes * config.noHitMinuteBonus);
        AddCategory(results, config, EssenceCategory.Plunder, runGold / Mathf.Max(0.01f, config.goldPerEssence) + healthPods * config.essencePerHealthPod);
        AddCategory(results, config, EssenceCategory.Valor, bossFraction * 100f * config.valorPerBossPercent + (bossFraction >= 1f ? config.valorForBossKill : 0f));

        foreach (CategoryResult category in results.categories) results.total += category.essence;
        Reliquary.AddEssence(results.total);

        if (Item != null)
        {
            results.itemKept = end == RunEnd.BossDefeated || Modifiers.keepItemOnDeath;
            if (results.itemKept) Reliquary.Give(Item.id);
        }

        Last = results;
        Modifiers = RunModifiers.None;
        Candle = null;
        Item = null;
        addons.Clear();
        player = null;
        boss = null;
    }

    static void AddCategory(Results results, ReliquaryConfigSO config, EssenceCategory category, float raw)
    {
        float bonus = Mathf.Max(-0.9f, Modifiers.EssenceBonus(category));
        float cap = config.categoryCap * (1f + bonus);
        float value = Mathf.Min(Mathf.Max(0f, raw) * (1f + bonus), cap);
        int essence = Mathf.RoundToInt(value);
        int capInt = Mathf.RoundToInt(cap);
        float share = capInt > 0 ? essence / (float)capInt : 0f;
        Grade grade = share >= 0.999f ? Grade.Radiant : share >= 0.75f ? Grade.Gold : share >= 0.5f ? Grade.Silver : share >= 0.25f ? Grade.Bronze : Grade.None;
        results.categories.Add(new CategoryResult { category = category, essence = essence, cap = capInt, bonus = bonus, grade = grade });
    }

    #endregion

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active = false;
        Modifiers = RunModifiers.None;
        Candle = null;
        Item = null;
        Last = null;
        addons.Clear();
        player = null;
        boss = null;
    }
}
