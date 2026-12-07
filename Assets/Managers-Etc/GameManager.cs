using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

/// <summary>
/// Persistent manager for game flow: current state (the only place Time.timeScale is set),
/// class selection, spawning the player into gameplay scenes, scene transitions, and gold.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState { MainMenu, Playing, Paused, GameWin, GameOver, PoweringUp }

    public static GameManager Instance { get; private set; }

    /// <summary>True while gameplay should run. Also true if there is no GameManager (e.g. isolated test scenes).</summary>
    public static bool IsPlaying => Instance == null || Instance.CurrentState == GameState.Playing;

    [FormerlySerializedAs("classSos")]
    [SerializeField] ClassSO[] availableClasses;
    [Tooltip("Class used for the next run. Set by the class select menu; the value here is the default when testing a gameplay scene directly.")]
    [FormerlySerializedAs("currentClassSo")]
    [SerializeField] ClassSO selectedClass;
    [SerializeField] string mainMenuSceneName = "MainMenu";

    const string GOLD_KEY = "PlayerGold";
    // Every gold pickup is worth this much before Gold Gain bonuses (fractions carry over).
    // ReliquaryConfig.goldPerEssence is scaled to match, so Plunder essence is unaffected.
    const float BASE_GOLD_GAIN = 1.5f;
    const float UNLOCK_CHECK_INTERVAL = 0.5f;

    public GameState CurrentState { get; private set; } = GameState.MainMenu;
    public ClassSO SelectedClass => selectedClass;
    public System.Collections.Generic.IReadOnlyList<ClassSO> AvailableClasses => availableClasses;
    /// <summary>The current run's player, or null if there is none (or it was destroyed with its scene).</summary>
    public IPlayer Player => player as Object != null ? player : null;
    public int Gold { get; private set; }

    IPlayer player;
    float unlockCheckTimer;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); // Keep the instance that came from the first scene.
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Gold = PlayerPrefs.GetInt(GOLD_KEY, 0);
        // Silently record anything already earned (e.g. saves from before unlocks existed).
        Unlocks.CollectNewUnlocks();
    }

    void OnEnable()
    {
        if (Instance != this) return; // Duplicate that is about to be destroyed.
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameEvents.PlayerDied += OnPlayerDied;
        GameEvents.BossDefeated += OnBossDefeated;
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.LevelUp += OnLevelUp;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameEvents.PlayerDied -= OnPlayerDied;
        GameEvents.BossDefeated -= OnBossDefeated;
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.LevelUp -= OnLevelUp;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        // Leaving a run mid-way (quit to menu, restart) ends it: Essence is still paid, the item counts as lost.
        if (RunSession.Active) RunSession.Finish(RunSession.RunEnd.Quit);
        player = null;
        PlayerProgress.Save();
        GameplayContext context = GameplayContext.EnsureForActiveScene();
        if (context == null)
        {
            SetState(GameState.MainMenu);
            return;
        }

        RunGold = 0;
        runGoldRemainder = 0f;
        SpawnPlayer(context);
        RefreshGoldText();
        SetState(GameState.Playing);
    }

    #region State

    public void SetState(GameState newState)
    {
        GameState previous = CurrentState;
        CurrentState = newState;
        Time.timeScale = newState == GameState.Playing || newState == GameState.MainMenu ? 1f : 0f;
        if (previous != newState) GameEvents.RaiseStateChanged(previous, newState);
    }

    public void BeginPowerupSelection() => SetState(GameState.PoweringUp);

    public void EndPowerupSelection() => SetState(GameState.Playing);

    void OnPlayerDied(IPlayer player)
    {
        RunSession.Finish(RunSession.RunEnd.Death);
        RecordRunProgress();
        SetState(GameState.GameOver);
        var screen = GameplayContext.Current != null ? GameplayContext.Current.GameOverScreen : null;
        if (screen != null) screen.Show();
    }

    void OnBossDefeated()
    {
        PlayerProgress.MarkLevelCleared(SceneManager.GetActiveScene().name);
        RunSession.Finish(RunSession.RunEnd.BossDefeated);
        RecordRunProgress();
        SetState(GameState.GameWin);
        var screen = GameplayContext.Current != null ? GameplayContext.Current.GameWinScreen : null;
        if (screen != null) screen.Show();
    }

    #endregion

    #region Classes & player

    /// <summary>Selects a class by its ClassSO.className (used by UI buttons).</summary>
    public void SelectClass(string className)
    {
        foreach (ClassSO classSo in availableClasses)
        {
            if (classSo != null && string.Equals(classSo.className, className, System.StringComparison.OrdinalIgnoreCase))
            {
                selectedClass = classSo;
                return;
            }
        }
        Debug.LogError($"No class named '{className}' in GameManager.availableClasses.", this);
    }

    public void SelectClass(ClassSO classSo) => selectedClass = classSo;

    void SpawnPlayer(GameplayContext context)
    {
        if (selectedClass == null && availableClasses.Length > 0)
        {
            Debug.LogWarning($"No class selected; defaulting to {availableClasses[0].className}.", this);
            selectedClass = availableClasses[0];
        }
        if (selectedClass == null || selectedClass.playerPrefab == null)
        {
            Debug.LogError("Cannot spawn player: no selected class, or its ClassSO has no playerPrefab.", this);
            return;
        }
        if (context.PlayerSpawnPoint == null)
        {
            Debug.LogError("Cannot spawn player: GameplayContext has no player spawn point.", context);
            return;
        }

        Transform spawn = context.PlayerSpawnPoint;
        GameObject playerObject = Instantiate(selectedClass.playerPrefab, spawn.position, spawn.rotation);
        player = playerObject.GetComponent<IPlayer>();
        Constellation.ApplyTo(player); // Before PlayerSpawned, so the HUD sees the final max HP.
        RunSession.Begin(player);       // Burns the candle and brings the item picked in the Preparation panel.
        GameEvents.RaisePlayerSpawned(player);
    }

    #endregion

    #region Progress & unlocks

    void Update()
    {
        if (CurrentState != GameState.Playing) return;
        unlockCheckTimer -= Time.unscaledDeltaTime;
        if (unlockCheckTimer > 0f) return;
        unlockCheckTimer = UNLOCK_CHECK_INTERVAL;

        var spawner = GameplayContext.Current != null ? GameplayContext.Current.Spawner : null;
        if (spawner != null) PlayerProgress.RecordSurvivalTime(spawner.PlayTime);
        AnnounceNewUnlocks();
    }

    void OnEnemyKilled(Enemy enemy) => PlayerProgress.AddKill();

    void OnLevelUp(int level) => PlayerProgress.RecordPlayerLevel(level);

    /// <summary>End of a run: save stats and announce anything they unlocked.</summary>
    void RecordRunProgress()
    {
        var spawner = GameplayContext.Current != null ? GameplayContext.Current.Spawner : null;
        if (spawner != null) PlayerProgress.RecordSurvivalTime(spawner.PlayTime);
        PlayerProgress.Save();
        AnnounceNewUnlocks();
    }

    static void AnnounceNewUnlocks()
    {
        foreach (string message in Unlocks.CollectNewUnlocks()) UnlockToast.Show(message);
    }

    void OnApplicationQuit()
    {
        if (RunSession.Active) RunSession.Finish(RunSession.RunEnd.Quit);
        PlayerProgress.Save();
    }

    #endregion

    #region Scenes

    public static bool IsLevelCleared(string sceneName) => PlayerProgress.IsLevelCleared(sceneName);

    public void RestartRun() => LoadScene(SceneManager.GetActiveScene().name);

    public void LoadMainMenu() => LoadScene(mainMenuSceneName);

    public void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    #endregion

    #region Gold

    /// <summary>Gold picked up during the current run (after Gold Gain bonuses).</summary>
    public int RunGold { get; private set; }

    float runGoldRemainder;

    /// <summary>
    /// Gold picked up in a run: scaled by the player's Gold Gain, with fractions carried over
    /// between pickups so small bonuses still add up on 1-gold coins.
    /// </summary>
    public void GainRunGold(int baseAmount)
    {
        if (baseAmount <= 0) return;
        float multiplier = Player != null ? Mathf.Max(0f, Player.Stats.Get(StatType.GoldGainMultiplier)) : 1f;
        float total = baseAmount * BASE_GOLD_GAIN * multiplier + runGoldRemainder;
        int whole = Mathf.FloorToInt(total);
        runGoldRemainder = total - whole;
        if (whole <= 0) return;
        RunGold += whole;
        GainGold(whole);
    }

    public void GainGold(int amount)
    {
        Gold += amount;
        SaveGold();
    }

    /// <summary>Sets saved gold back to 0 (part of resetting all progress).</summary>
    public static void ResetSavedGold()
    {
        if (Instance != null)
        {
            Instance.Gold = 0;
            Instance.SaveGold();
        }
        else
        {
            PlayerPrefs.SetInt(GOLD_KEY, 0);
            PlayerPrefs.Save();
        }
    }

    public bool SpendGold(int amount)
    {
        if (Gold < amount) return false;
        Gold -= amount;
        SaveGold();
        return true;
    }

    void SaveGold()
    {
        PlayerPrefs.SetInt(GOLD_KEY, Gold);
        PlayerPrefs.Save();
        RefreshGoldText();
        GameEvents.RaiseGoldChanged(Gold);
    }

    void RefreshGoldText()
    {
        var context = GameplayContext.Current;
        if (context != null && context.GoldText != null) context.GoldText.text = Gold.ToString();
    }

    #endregion
}
