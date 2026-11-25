using TMPro;
using UnityEngine;

/// <summary>
/// Per-scene composition root for gameplay scenes. Holds references to the scene's systems
/// so nothing else has to look them up by name or tag.
///
/// Recommended setup: add this component to an object in each gameplay scene and assign the
/// fields (or use the "Auto-wire references" context menu, then save the scene).
/// If a gameplay scene has no GameplayContext, GameManager creates one at load time and it
/// resolves the references itself, logging what it had to find so you can wire it properly.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GameplayContext : MonoBehaviour
{
    public static GameplayContext Current { get; private set; }

    [Header("Spawning")]
    [SerializeField] Transform playerSpawnPoint;
    [SerializeField] MobSpawner spawner;
    [SerializeField] PlaySystemManager playSystem;

    [Header("Camera")]
    [SerializeField] TheCamera playerCamera;

    [Header("UI")]
    [SerializeField] HealthManager healthBar;
    [SerializeField] GameObject hudRoot;
    [SerializeField] TextMeshProUGUI goldText;
    [SerializeField] TextMeshProUGUI scoreText;
    [SerializeField] PowerupMenu powerupMenu;
    [SerializeField] GameOverScreen gameOverScreen;
    [SerializeField] GameWinScreen gameWinScreen;

    public Transform PlayerSpawnPoint => playerSpawnPoint;
    public MobSpawner Spawner => spawner;
    public PlaySystemManager PlaySystem => playSystem;
    public TheCamera PlayerCamera => playerCamera;
    public HealthManager HealthBar => healthBar;
    public GameObject HudRoot => hudRoot;
    public TextMeshProUGUI GoldText => goldText;
    public TextMeshProUGUI ScoreText => scoreText;
    public PowerupMenu PowerupMenu => powerupMenu;
    public GameOverScreen GameOverScreen => gameOverScreen;
    public GameWinScreen GameWinScreen => gameWinScreen;

    // Legacy names/tags, used only to fill in references that weren't assigned in the inspector.
    const string LEGACY_START_POSITION_NAME = "StartPosition";
    const string LEGACY_HUD_NAME = "HealthCanvas";
    const string LEGACY_GOLD_TAG = "Gold";
    const string LEGACY_SCORE_TAG = "Score";

    void Awake()
    {
        if (Current != null && Current != this)
        {
            Debug.LogWarning($"Multiple GameplayContexts in scene; using '{Current.name}'.", this);
            Destroy(this);
            return;
        }
        Current = this;
        ResolveMissingReferences(logWarnings: true);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>
    /// Creates a context for the active scene if one doesn't exist yet. Returns null for scenes
    /// that aren't gameplay scenes (e.g. the main menu).
    /// </summary>
    public static GameplayContext EnsureForActiveScene()
    {
        if (Current != null) return Current;

        // Only auto-create in scenes that actually contain gameplay systems.
        if (FindAnyObjectByType<MobSpawner>() == null) return null;

        var go = new GameObject("GameplayContext (auto)");
        return go.AddComponent<GameplayContext>(); // Awake resolves references.
    }

    [ContextMenu("Auto-wire references")]
    void AutoWireInEditor()
    {
        ResolveMissingReferences(logWarnings: false);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void ResolveMissingReferences(bool logWarnings)
    {
        var missing = new System.Text.StringBuilder();

        if (spawner == null) { spawner = FindAnyObjectByType<MobSpawner>(FindObjectsInactive.Include); missing.Append(" spawner"); }
        if (playSystem == null) { playSystem = FindAnyObjectByType<PlaySystemManager>(FindObjectsInactive.Include); missing.Append(" playSystem"); }
        if (playerCamera == null) { playerCamera = FindAnyObjectByType<TheCamera>(FindObjectsInactive.Include); missing.Append(" playerCamera"); }
        if (healthBar == null) { healthBar = FindAnyObjectByType<HealthManager>(FindObjectsInactive.Include); missing.Append(" healthBar"); }
        if (powerupMenu == null) { powerupMenu = FindAnyObjectByType<PowerupMenu>(FindObjectsInactive.Include); missing.Append(" powerupMenu"); }
        if (gameOverScreen == null) { gameOverScreen = FindAnyObjectByType<GameOverScreen>(FindObjectsInactive.Include); missing.Append(" gameOverScreen"); }
        if (gameWinScreen == null) { gameWinScreen = FindAnyObjectByType<GameWinScreen>(FindObjectsInactive.Include); missing.Append(" gameWinScreen"); }

        if (playerSpawnPoint == null)
        {
            var go = GameObject.Find(LEGACY_START_POSITION_NAME);
            if (go != null) playerSpawnPoint = go.transform;
            missing.Append(" playerSpawnPoint");
        }
        if (hudRoot == null) { hudRoot = GameObject.Find(LEGACY_HUD_NAME); missing.Append(" hudRoot"); }
        if (goldText == null) { goldText = FindTextWithTag(LEGACY_GOLD_TAG); missing.Append(" goldText"); }
        if (scoreText == null) { scoreText = FindTextWithTag(LEGACY_SCORE_TAG); missing.Append(" scoreText"); }

        if (logWarnings && missing.Length > 0)
        {
            Debug.LogWarning(
                $"GameplayContext auto-resolved unassigned references:{missing}. " +
                "Add a GameplayContext to this scene and assign them (or right-click > Auto-wire references) " +
                "to avoid name/tag lookups.", this);
        }
    }

    static TextMeshProUGUI FindTextWithTag(string tag)
    {
        try
        {
            var go = GameObject.FindGameObjectWithTag(tag);
            return go != null ? go.GetComponent<TextMeshProUGUI>() : null;
        }
        catch (UnityException)
        {
            return null; // Tag not defined in this project.
        }
    }
}
