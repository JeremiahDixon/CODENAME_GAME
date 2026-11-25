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
    const string LEVEL_CLEARED_KEY_PREFIX = "level_cleared_";

    public GameState CurrentState { get; private set; } = GameState.MainMenu;
    public ClassSO SelectedClass => selectedClass;
    /// <summary>The current run's player, or null if there is none (or it was destroyed with its scene).</summary>
    public IPlayer Player => player as Object != null ? player : null;
    public int Gold { get; private set; }

    IPlayer player;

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
    }

    void OnEnable()
    {
        if (Instance != this) return; // Duplicate that is about to be destroyed.
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameEvents.PlayerDied += OnPlayerDied;
        GameEvents.BossDefeated += OnBossDefeated;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameEvents.PlayerDied -= OnPlayerDied;
        GameEvents.BossDefeated -= OnBossDefeated;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        player = null;
        GameplayContext context = GameplayContext.EnsureForActiveScene();
        if (context == null)
        {
            SetState(GameState.MainMenu);
            return;
        }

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
        SetState(GameState.GameOver);
        var screen = GameplayContext.Current != null ? GameplayContext.Current.GameOverScreen : null;
        if (screen != null) screen.Show();
    }

    void OnBossDefeated()
    {
        MarkLevelCleared(SceneManager.GetActiveScene().name);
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
        GameEvents.RaisePlayerSpawned(player);
    }

    #endregion

    #region Scenes

    public static bool IsLevelCleared(string sceneName) => PlayerPrefs.GetInt(LEVEL_CLEARED_KEY_PREFIX + sceneName, 0) == 1;

    static void MarkLevelCleared(string sceneName)
    {
        PlayerPrefs.SetInt(LEVEL_CLEARED_KEY_PREFIX + sceneName, 1);
        PlayerPrefs.Save();
    }

    public void RestartRun() => LoadScene(SceneManager.GetActiveScene().name);

    public void LoadMainMenu() => LoadScene(mainMenuSceneName);

    public void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    #endregion

    #region Gold

    public void GainGold(int amount)
    {
        Gold += amount;
        SaveGold();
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
