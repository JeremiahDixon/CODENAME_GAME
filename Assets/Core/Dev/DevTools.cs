#if UNITY_EDITOR || DEVELOPMENT_BUILD || TESTER_BUILD
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// In-game testing overlay. Created automatically in the editor, in development builds, and in
/// tester builds (the TESTER_BUILD define: Tools/CODENAME/Tester Build). Release builds without it
/// don't include it.
///
/// Hotkeys:  F1 or ` (backquote) panel · F2 god mode · F3 level up · F4 kill all enemies · F5 pause spawning ·
///           F6 cycle game speed · F7 collect all XP · F8 jump to boss (level up + skip the clock)
/// </summary>
public class DevTools : MonoBehaviour
{
    // Set by the editor's Quick Play window (Tools/CODENAME/Dev Quick Play) before entering Play mode.
    public const string QUICK_PLAY_SCENE_KEY = "DevQuickPlay.Scene";
    public const string QUICK_PLAY_CLASS_KEY = "DevQuickPlay.Class";
    public const string QUICK_PLAY_CHEATS_KEY = "DevQuickPlay.Cheats";

    const float REFERENCE_HEIGHT = 720f;
    // Roughly the level a normal run reaches by boss time; "jump to boss" levels the player up to this.
    const int TYPICAL_BOSS_LEVEL = 20;
    const int WINDOW_ID = 0x0DE7;
    static readonly float[] Speeds = { 0f, 0.25f, 0.5f, 1f, 2f, 4f };

    static DevTools instance;

    bool visible;
    float speed = 1f;
    Rect windowRect = new Rect(10, 10, 360, 640);
    Vector2 scroll;
    int tab;
    readonly string[] tabs = { "Run", "Powerups", "Levels" };
    float fps;
    string toast;
    float toastUntil;
    readonly List<string> scenes = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("DevTools");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DevTools>();
    }

    /// <summary>Shows the panel (used by the pause menu's Dev Tools button).</summary>
    public static void ShowPanel()
    {
        if (instance == null) Bootstrap();
        instance.visible = true;
    }

    void Start()
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            scenes.Add(System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));
        }
        RunQuickPlay();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>Picks the class and loads the level requested by the editor's Quick Play window.</summary>
    void RunQuickPlay()
    {
#if UNITY_EDITOR
        string scene = UnityEditor.SessionState.GetString(QUICK_PLAY_SCENE_KEY, "");
        if (string.IsNullOrEmpty(scene)) return;
        string className = UnityEditor.SessionState.GetString(QUICK_PLAY_CLASS_KEY, "");
        int cheats = UnityEditor.SessionState.GetInt(QUICK_PLAY_CHEATS_KEY, 0);
        UnityEditor.SessionState.EraseString(QUICK_PLAY_SCENE_KEY);

        if (GameManager.Instance == null)
        {
            Debug.LogWarning("[DevTools] Quick Play: no GameManager in the start scene.");
            return;
        }
        DevCheats.GodMode = (cheats & 1) != 0;
        DevCheats.OneHitKills = (cheats & 2) != 0;
        DevCheats.AutoPickPowerups = (cheats & 4) != 0;
        if (!string.IsNullOrEmpty(className)) GameManager.Instance.SelectClass(className);
        Debug.Log($"[DevTools] Quick Play: {scene} as {className}.");
        GameManager.Instance.LoadScene(scene);
#endif
    }

    void Update()
    {
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.05f);

        // GameManager resets the time scale on state changes; keep ours applied while playing.
        var gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameManager.GameState.Playing) Time.timeScale = speed;

        var kb = Keyboard.current;
        if (kb == null) return;
        // Backquote too: browsers (itch.io) swallow F1 for their help page.
        if (kb.f1Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame) visible = !visible;
        if (kb.f2Key.wasPressedThisFrame) Toggle(ref DevCheats.GodMode, "God mode");
        if (kb.f3Key.wasPressedThisFrame) LevelUp(1);
        if (kb.f4Key.wasPressedThisFrame) KillAllEnemies();
        if (kb.f5Key.wasPressedThisFrame) Toggle(ref DevCheats.SpawningPaused, "Spawning paused");
        if (kb.f6Key.wasPressedThisFrame) CycleSpeed();
        if (kb.f7Key.wasPressedThisFrame) CollectAllExperience();
        if (kb.f8Key.wasPressedThisFrame) JumpToBoss(withPowerups: true);
    }

    #region Actions

    static PlaySystemManager PlaySystem => GameplayContext.Current != null ? GameplayContext.Current.PlaySystem : null;
    static MobSpawner Spawner => GameplayContext.Current != null ? GameplayContext.Current.Spawner : null;
    static PowerupMenu Powerups => GameplayContext.Current != null ? GameplayContext.Current.PowerupMenu : null;
    static IPlayer Player => GameManager.Instance != null ? GameManager.Instance.Player : null;

    void Toggle(ref bool flag, string label)
    {
        flag = !flag;
        Toast($"{label}: {(flag ? "ON" : "off")}");
    }

    void Toast(string message)
    {
        toast = message;
        toastUntil = Time.unscaledTime + 2f;
    }

    void CycleSpeed()
    {
        int index = System.Array.IndexOf(Speeds, speed);
        SetSpeed(Speeds[(index + 1) % Speeds.Length]);
    }

    void SetSpeed(float value)
    {
        speed = value;
        Toast($"Game speed {speed}x");
    }

    void LevelUp(int count)
    {
        var ps = PlaySystem;
        if (ps == null) return;
        for (int i = 0; i < count && !ps.IsMaxLevel; i++) ps.DevLevelUp();
        Toast($"Level {ps.Level}");
    }

    /// <summary>
    /// Levels the player up to a typical boss-time level (picking powerups at random, or skipping
    /// them), then jumps the clock to the boss time so the boss phase starts with matching scaling.
    /// </summary>
    void JumpToBoss(bool withPowerups)
    {
        var spawner = Spawner;
        if (spawner == null || spawner.IsBossPhase) return;

        var ps = PlaySystem;
        if (ps != null)
        {
            // Picking 25 powerups by hand is no fun: either auto-pick them or skip them.
            bool autoPick = DevCheats.AutoPickPowerups, skip = DevCheats.SkipPowerups;
            DevCheats.AutoPickPowerups = withPowerups;
            DevCheats.SkipPowerups = !withPowerups;
            while (!ps.IsMaxLevel && ps.Level < TYPICAL_BOSS_LEVEL) ps.DevLevelUp();
            DevCheats.AutoPickPowerups = autoPick;
            DevCheats.SkipPowerups = skip;
        }

        StartBossNow();
    }

    /// <summary>Jumps the clock to the boss time without touching the player's level.</summary>
    void StartBossNow()
    {
        var spawner = Spawner;
        if (spawner == null || spawner.IsBossPhase) return;
        spawner.DevAddPlayTime(spawner.TimeUntilBoss);
        Toast("Boss phase!");
    }

    static void KillAllEnemies()
    {
        int killed = 0;
        foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (enemy is Boss || !enemy.IsAlive) continue;
            enemy.TakeDamage(enemy.CurrentHp + 100000);
            killed++;
        }
        instance?.Toast($"Killed {killed} enemies");
    }

    static void DamageBoss(float fraction)
    {
        foreach (Boss boss in FindObjectsByType<Boss>(FindObjectsSortMode.None))
        {
            if (!boss.IsAlive) continue;
            boss.DevDamage(Mathf.Max(1, Mathf.CeilToInt(boss.MaxHp * fraction)));
        }
    }

    static void CollectAllExperience()
    {
        var ps = PlaySystem;
        if (ps == null) return;
        int total = 0;
        foreach (ExperienceOrb orb in FindObjectsByType<ExperienceOrb>(FindObjectsSortMode.None))
        {
            total += orb.Value;
            orb.SetValue(0);
            orb.gameObject.SetActive(false);
        }
        ps.GainExperience(total);
        instance?.Toast($"+{total} XP");
    }

    static void HealFull()
    {
        var player = Player;
        if (player != null) player.Heal(player.Health.Max);
    }

    #endregion

    #region GUI

    void OnGUI()
    {
        float scale = Mathf.Max(0.75f, Screen.height / REFERENCE_HEIGHT);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
        {
            float width = Screen.width / scale;
            GUI.Box(new Rect(width / 2 - 120, 8, 240, 26), toast);
        }

        if (!visible)
        {
            if (DevCheats.GodMode || DevCheats.OneHitKills || DevCheats.SpawningPaused || speed != 1f)
            {
                GUI.Label(new Rect(8, Screen.height / scale - 24, 600, 22), ActiveCheatsLabel());
            }
            return;
        }

        windowRect = GUI.Window(WINDOW_ID, windowRect, DrawWindow, "Dev Tools  (F1 / `)");
    }

    string ActiveCheatsLabel()
    {
        var parts = new List<string>();
        if (DevCheats.GodMode) parts.Add("GOD");
        if (DevCheats.OneHitKills) parts.Add("1-HIT");
        if (DevCheats.SpawningPaused) parts.Add("NO SPAWNS");
        if (speed != 1f) parts.Add($"{speed}x");
        return "DEV: " + string.Join(" · ", parts);
    }

    void DrawWindow(int id)
    {
        // Close button in the title bar: in a browser build (itch.io) F1 opens the browser's help page.
        if (GUI.Button(new Rect(windowRect.width - 26, 2, 22, 16), "X")) visible = false;

        DrawStatus();
        tab = GUILayout.Toolbar(tab, tabs);
        scroll = GUILayout.BeginScrollView(scroll);
        switch (tab)
        {
            case 0: DrawRunTab(); break;
            case 1: DrawPowerupsTab(); break;
            case 2: DrawLevelsTab(); break;
        }
        GUILayout.EndScrollView();
        GUI.DragWindow(new Rect(0, 0, 10000, 20));
    }

    void DrawStatus()
    {
        var player = Player;
        var ps = PlaySystem;
        var spawner = Spawner;

        GUILayout.Label($"{SceneManager.GetActiveScene().name}  ·  {(player != null ? player.Class.className : "no player")}  ·  {fps:0} fps");
        if (player != null)
        {
            GUILayout.Label($"HP {player.Health.Current}/{player.Health.Max}   Armor {player.Stats.Get(StatType.Armor):P0}   Dmg x{player.Stats.Get(StatType.DamageMultiplier):0.00}");
        }
        if (ps != null)
        {
            string xp = ps.IsMaxLevel ? "MAX" : $"{ps.ExperienceIntoLevel}/{ps.ExperienceForLevel}";
            GUILayout.Label($"Level {ps.Level}/{ps.MaxLevel}   XP {xp}   Total {ps.TotalExperience}");
        }
        if (spawner != null)
        {
            var t = System.TimeSpan.FromSeconds(spawner.PlayTime);
            var b = System.TimeSpan.FromSeconds(spawner.TimeUntilBoss);
            string boss = spawner.IsBossPhase ? "[BOSS]" : $"Boss in {(int)b.TotalMinutes:00}:{b.Seconds:00}";
            GUILayout.Label($"Time {(int)t.TotalMinutes:00}:{t.Seconds:00}   {boss}   Enemies {spawner.ActiveEnemyCount}");
            if (!spawner.IsBossPhase) GUILayout.Label($"Wave {spawner.DevWaveInfo}   Next event: {spawner.DevNextEvent}");
            GUILayout.Label($"Enemy scaling  HP x{EnemyScaling.HealthMultiplier:0.00}  Dmg x{EnemyScaling.DamageMultiplier:0.00}  XP x{EnemyScaling.ExperienceMultiplier:0.00}");
            if (Boss.CurrentFightSeconds >= 0f) GUILayout.Label($"Boss fight {Boss.CurrentFightSeconds:0.0}s");
            if (Boss.LastFightReport != null) GUILayout.Label($"Last boss kill: {Boss.LastFightReport}");
        }
    }

    void DrawRunTab()
    {
        GUILayout.Label("<b>Player</b>", Rich);
        DevCheats.GodMode = GUILayout.Toggle(DevCheats.GodMode, " God mode (F2)");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Heal full")) HealFull();
        if (GUILayout.Button("+50 max HP")) Player?.Health.IncreaseMax(50, healByAmount: true);
        if (GUILayout.Button("Kill self")) Player?.Health.TakeDamage(Player.Health.Current);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1000 gold")) GameManager.Instance?.GainGold(1000);
        if (GUILayout.Button("+10000 gold")) GameManager.Instance?.GainGold(10000);
        if (GUILayout.Button($"Unlight stars ({Constellation.LitCount})")) Constellation.ResetAll();
        GUILayout.EndHorizontal();

        DrawReliquary();

        GUILayout.Label("<b>Progression</b>", Rich);
        DevCheats.AutoPickPowerups = GUILayout.Toggle(DevCheats.AutoPickPowerups, " Auto-pick random powerup on level up");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Level +1 (F3)")) LevelUp(1);
        if (GUILayout.Button("Level +5")) LevelUp(5);
        if (GUILayout.Button("Collect XP (F7)")) CollectAllExperience();
        GUILayout.EndHorizontal();
        GUILayout.Label($"Jump to boss (levels you up to {TYPICAL_BOSS_LEVEL} first):");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+ random powerups (F8)")) JumpToBoss(withPowerups: true);
        if (GUILayout.Button("no powerups")) JumpToBoss(withPowerups: false);
        if (GUILayout.Button("keep level")) StartBossNow();
        GUILayout.EndHorizontal();

        GUILayout.Label("<b>Time & scaling</b>", Rich);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-1 min")) Spawner?.DevAddPlayTime(-60f);
        if (GUILayout.Button("+1 min")) Spawner?.DevAddPlayTime(60f);
        if (GUILayout.Button("+5 min")) Spawner?.DevAddPlayTime(300f);
        if (GUILayout.Button("Boss in 30s")) Spawner?.DevAddPlayTime(Mathf.Max(0f, Spawner.TimeUntilBoss - 30f));
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Speed (F6)", GUILayout.Width(70));
        foreach (float s in Speeds)
        {
            GUI.color = Mathf.Approximately(s, speed) ? Color.yellow : Color.white;
            if (GUILayout.Button(s == 0f ? "||" : $"{s}x")) SetSpeed(s);
        }
        GUI.color = Color.white;
        GUILayout.EndHorizontal();

        GUILayout.Label("<b>Enemies</b>", Rich);
        DevCheats.SpawningPaused = GUILayout.Toggle(DevCheats.SpawningPaused, " Pause spawning (F5)");
        DevCheats.OneHitKills = GUILayout.Toggle(DevCheats.OneHitKills, " One-hit kills (not bosses)");
        if (GUILayout.Button("Kill all enemies (F4)")) KillAllEnemies();
        var spawner = Spawner;
        if (spawner != null)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn 1 (wave)")) spawner.DevSpawnFromWave();
            if (GUILayout.Button("Spawn 10")) for (int i = 0; i < 10; i++) spawner.DevSpawnFromWave();
            if (GUILayout.Button("Next wave")) spawner.DevNextWave();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Event", GUILayout.Width(45));
            foreach (SpawnEventType type in (SpawnEventType[])System.Enum.GetValues(typeof(SpawnEventType)))
                if (GUILayout.Button(type.ToString())) spawner.DevTriggerEvent(type);
            GUILayout.EndHorizontal();
        }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Boss -10%")) DamageBoss(0.1f);
        if (GUILayout.Button("Boss -35%")) DamageBoss(0.35f);
        if (GUILayout.Button("Kill boss")) DamageBoss(1.5f);
        GUILayout.EndHorizontal();
    }

    void DrawReliquary()
    {
        string cls = GameManager.Instance != null && GameManager.Instance.SelectedClass != null ? GameManager.Instance.SelectedClass.className : "Soldier";
        string candle = RunSession.Candle != null ? RunSession.Candle.displayName : "none";
        string item = RunSession.Item != null ? RunSession.Item.displayName : "none";
        GUILayout.Label($"<b>Reliquary</b>  Essence {Reliquary.Essence:N0} · {cls} web Lv {Reliquary.Level(cls)} P{Reliquary.Prestige(cls)} · burning {candle} · item {item}", Rich);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+5000 Essence")) Reliquary.AddEssence(5000);
        if (GUILayout.Button("Grant all x3")) { Reliquary.DevGrantAll(3); Toast("3 of every candle, item and add-on"); }
        if (GUILayout.Button($"Complete {cls} web")) { Reliquary.DevCompleteWeb(cls); Toast($"{cls} web Lv {Reliquary.Level(cls)}"); }
        if (GUILayout.Button("Reset Reliquary")) { Reliquary.ResetAll(); Toast("Reliquary wiped"); }
        GUILayout.EndHorizontal();
    }

    void DrawPowerupsTab()
    {
        var menu = Powerups;
        if (menu == null)
        {
            GUILayout.Label("No powerup menu in this scene.");
            return;
        }
        GUILayout.Label($"Slots: weapons {menu.UsedWeaponSlots}/{menu.WeaponSlots} (+{menu.FreeWeaponCount} free)   passives {menu.UsedPassiveSlots}/{menu.PassiveSlots} (+{menu.FreePassiveCount} free)");
        GUILayout.Label("<b>Evolutions</b> (completes the recipe, ignoring slot limits)", Rich);
        foreach (PowerupSO evolution in new List<PowerupSO>(menu.DevEvolutions))
        {
            GUILayout.BeginHorizontal();
            string recipe = evolution.evolvesFrom != null ? evolution.evolvesFrom.powerupName : "class";
            string passive = evolution.requires != null ? evolution.requires.powerupName : "-";
            GUILayout.Label($"{evolution.powerupName}  ({recipe} + {passive})");
            GUI.enabled = !menu.IsEvolutionTaken(evolution);
            if (GUILayout.Button("Evolve", GUILayout.Width(60)) && !menu.DevEvolve(evolution)) Toast("Recipe not in this level's pool");
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        GUILayout.Label("<b>Powerups</b>: grant the next level (no level-up needed).", Rich);
        foreach (PowerupSO powerup in new List<PowerupSO>(menu.DevPowerups))
        {
            int level = menu.GetLevel(powerup);
            GUILayout.BeginHorizontal();
            string tag = powerup.IsWeapon ? "[W]" : "[P]";
            GUILayout.Label($"{tag} {powerup.powerupName}  {level}/{powerup.MaxLevel}");
            GUI.enabled = level < powerup.MaxLevel;
            if (GUILayout.Button("+1", GUILayout.Width(40))) menu.DevGrant(powerup);
            if (GUILayout.Button("Max", GUILayout.Width(45))) { while (menu.DevGrant(powerup)) { } }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }

    void DrawLevelsTab()
    {
        var gm = GameManager.Instance;
        if (gm == null)
        {
            GUILayout.Label("No GameManager.");
            return;
        }

        GUILayout.Label("<b>Class for next load</b>", Rich);
        GUILayout.BeginHorizontal();
        foreach (ClassSO classSo in gm.AvailableClasses)
        {
            if (classSo == null) continue;
            GUI.color = classSo == gm.SelectedClass ? Color.yellow : Color.white;
            if (GUILayout.Button(classSo.className)) gm.SelectClass(classSo);
        }
        GUI.color = Color.white;
        GUILayout.EndHorizontal();

        GUILayout.Label("<b>Load level</b>", Rich);
        foreach (string scene in scenes)
        {
            if (GUILayout.Button(scene)) gm.LoadScene(scene);
        }
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Restart run")) gm.RestartRun();
        if (GUILayout.Button("Main menu")) gm.LoadMainMenu();
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Clear 'level cleared' progress"))
        {
            foreach (string scene in scenes) PlayerPrefs.DeleteKey("level_cleared_" + scene);
            PlayerPrefs.Save();
            Toast("Level progress cleared");
        }

        GUILayout.Label($"<b>Unlocks</b>  kills {PlayerProgress.TotalKills:N0} · best lvl {PlayerProgress.BestPlayerLevel} · best time {(int)PlayerProgress.BestSurvivalSeconds / 60}:{(int)PlayerProgress.BestSurvivalSeconds % 60:00}", Rich);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Unlock everything"))
        {
            Unlocks.UnlockAll();
            Toast("Everything unlocked");
        }
        GUILayout.EndHorizontal();

        GUILayout.Label("<b>Save</b>  wipe = new player (keeps settings + keybinds)", Rich);
        bool armed = Time.unscaledTime < wipeArmedUntil;
        GUI.color = armed ? new Color(1f, 0.45f, 0.4f) : Color.white;
        if (GUILayout.Button(armed ? "Click again to WIPE SAVE" : "Wipe save"))
        {
            if (armed) WipeSave();
            else wipeArmedUntil = Time.unscaledTime + WIPE_CONFIRM_SECONDS;
        }
        GUI.color = Color.white;
    }

    const float WIPE_CONFIRM_SECONDS = 3f;
    float wipeArmedUntil;

    /// <summary>
    /// Back to a first-launch save: unlocks, stats, level clears, Constellation stars, Reliquary (Essence,
    /// items, webs, loadout), gold and onboarding hints. Settings and keybinds are kept.
    /// Ends any active run first (so its Essence/gold payout can't land after the wipe), then reloads the
    /// main menu so every screen shows the fresh state.
    /// </summary>
    void WipeSave()
    {
        wipeArmedUntil = 0f;
        if (RunSession.Active) RunSession.Finish(RunSession.RunEnd.Quit);
        Unlocks.ResetAll();
        OnboardingHints.ResetSeen();
        PlayerPrefs.Save();
        GameManager.Instance?.LoadMainMenu();
        Toast("Save wiped: Soldier + level 1, 0 gold, no stars, no Essence");
    }

    static GUIStyle rich;
    static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true };

    #endregion
}
#endif
