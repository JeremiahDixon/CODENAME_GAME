using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Light first-run onboarding: short hints shown one at a time in a small panel, each tied to the moment
/// it matters (first run start, first kill, first level-up, low health, the boss...). A hint closes when
/// the player does what it asks, or after a timeout, and is remembered so it never shows again.
/// {Action} tokens become the player's current key or button (see <see cref="InputBindings.Format"/>).
/// Settings > Gameplay > Tutorial Hints turns them off; turning them back on replays them.
/// </summary>
public class OnboardingHints : MonoBehaviour
{
    const string PREFS_PREFIX = "hint_seen_";
    const float MIN_SHOW_SECONDS = 1.6f;   // even if the player already does it, let them read it
    const float FADE_SECONDS = 0.25f;
    const float GAP_SECONDS = 0.6f;        // pause between hints
    const float DASH_HINT_AT = 20f;        // seconds into the first run
    const float BOSS_TIMER_HINT_AT = 45f;
    const float LOW_HEALTH_FRACTION = 0.3f;

    static readonly Color PanelColor = new Color(0.1f, 0.08f, 0.14f, 0.92f);
    static readonly Color AccentColor = new Color(1f, 0.84f, 0.3f);

    /// <summary>Every hint id, so they can all be reset.</summary>
    static readonly string[] AllIds =
    {
        "move", "attack", "special", "dash", "xp", "levelup", "boss_timer", "boss", "low_hp", "item", "meta",
    };

    class Hint
    {
        public string id;
        public Func<string> text;
        public Func<bool> done;
        public float timeout = 8f;
        public bool showWhilePoweringUp;
        public bool top; // draw at the top of the screen (so it doesn't cover the powerup cards)
    }

    static OnboardingHints instance;

    readonly List<Hint> queue = new List<Hint>();
    Hint current;
    float shownFor, fade, gap;

    Canvas canvas;
    CanvasGroup group;
    RectTransform panel;
    TextMeshProUGUI label, title;

    // Run state
    VSPlayer player;
    InputAction move, attack, special, dash;
    float runTime, moveHeld, attackHeld;
    bool specialPressed, dashPressed, xpGained, leveledUpClosed;

    public static void ResetSeen()
    {
        foreach (string id in AllIds) PlayerPrefs.DeleteKey(PREFS_PREFIX + id);
        PlayerPrefs.Save();
    }

    static bool Seen(string id) => PlayerPrefs.GetInt(PREFS_PREFIX + id, 0) == 1;

    static void MarkSeen(string id)
    {
        PlayerPrefs.SetInt(PREFS_PREFIX + id, 1);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("OnboardingHints");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OnboardingHints>();
    }

    void Awake()
    {
        GameEvents.PlayerSpawned += OnPlayerSpawned;
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.LevelUp += OnLevelUp;
        GameEvents.ExperienceChanged += OnExperienceChanged;
        GameEvents.BossSpawned += OnBossSpawned;
        GameEvents.PlayerDamaged += OnPlayerDamaged;
        GameEvents.StateChanged += OnStateChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    void OnDestroy()
    {
        GameEvents.PlayerSpawned -= OnPlayerSpawned;
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.LevelUp -= OnLevelUp;
        GameEvents.ExperienceChanged -= OnExperienceChanged;
        GameEvents.BossSpawned -= OnBossSpawned;
        GameEvents.PlayerDamaged -= OnPlayerDamaged;
        GameEvents.StateChanged -= OnStateChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (instance == this) instance = null;
    }

    #region Triggers

    /// <summary>Leaving a scene drops whatever was pending in it. (Not on load: the player spawns during the new scene's load.)</summary>
    void OnSceneUnloaded(Scene scene)
    {
        // The new scene may already have spawned its player (and queued its hints): keep those.
        if (player != null && player.gameObject.scene != scene) return;
        queue.Clear();
        Hide(immediate: true);
        player = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool mainMenu = scene.name == "MainMenu";
        if (mainMenu && PlayerProgress.TotalKills > 0)
        {
            Enqueue(new Hint
            {
                id = "meta",
                text = () => "Between runs, spend <color=#FFD54D>gold</color> in the <b>Constellation</b> and <color=#FFD54D>Essence</color> in the <b>Reliquary</b> to grow stronger.",
                done = () => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && shownFor > 3f,
                timeout = 10f,
            });
        }
    }

    void OnPlayerSpawned(IPlayer spawned)
    {
        player = spawned as VSPlayer;
        runTime = moveHeld = attackHeld = 0f;
        specialPressed = dashPressed = xpGained = false;
        if (player == null) return;

        var input = player.GetComponent<PlayerInput>();
        InputActionMap map = input != null ? input.actions.FindActionMap("Player") : null;
        move = map?.FindAction("Move");
        attack = map?.FindAction("Attack");
        special = map?.FindAction("SwordAttack");
        dash = map?.FindAction("Dash");

        Enqueue(new Hint { id = "move", text = () => "{Move} to move.", done = () => moveHeld > 0.6f, timeout = 9f });
        Enqueue(new Hint
        {
            id = "attack",
            text = () => UIInputMode.UsingGamepad ? "Aim with {Look}, hold {Attack} to attack." : "Aim with the mouse, hold {Attack} to attack.",
            done = () => attackHeld > 0.8f,
            timeout = 9f,
        });

        ClassSO cls = player.Class;
        string specialText = cls != null && !string.IsNullOrEmpty(cls.specialHint) ? cls.specialHint : "{SwordAttack} uses your class special.";
        Enqueue(new Hint { id = "special", text = () => specialText, done = () => specialPressed, timeout = 11f });

        var item = player.GetComponentInChildren<RunItemController>() ?? FindAnyObjectByType<RunItemController>();
        if (item != null && item.Item != null && item.Item.charges > 0)
        {
            Enqueue(new Hint
            {
                id = "item",
                text = () => $"{{Interact}} uses your relic, <b>{item.Item.displayName}</b>. It has limited charges each run.",
                timeout = 7f,
            });
        }
    }

    void OnEnemyKilled(Enemy enemy)
    {
        if (player == null || Seen("xp")) return;
        Enqueue(new Hint
        {
            id = "xp",
            text = () => "Enemies drop <color=#7FE3FF>crystals</color>. Collect them to level up.",
            done = () => xpGained,
            timeout = 8f,
        });
    }

    void OnExperienceChanged(int intoLevel, int needed, int level)
    {
        if (intoLevel > 0) xpGained = true;
    }

    void OnLevelUp(int level)
    {
        if (player == null) return;
        leveledUpClosed = false;
        Enqueue(new Hint
        {
            id = "levelup",
            text = () => "Level up! Pick a powerup. Each one can be upgraded up to 5 times.",
            done = () => leveledUpClosed,
            timeout = 30f,
            showWhilePoweringUp = true,
            top = true,
        }, urgent: true);
    }

    void OnStateChanged(GameManager.GameState previous, GameManager.GameState now)
    {
        if (previous == GameManager.GameState.PoweringUp && now != GameManager.GameState.PoweringUp) leveledUpClosed = true;
    }

    void OnBossSpawned(Boss boss)
    {
        if (player == null) return;
        Enqueue(new Hint
        {
            id = "boss",
            text = () => "The boss is here! It flashes before big attacks. Use {Dash} to get out of the way.",
            timeout = 6f,
        }, urgent: true);
    }

    void OnPlayerDamaged(int amount)
    {
        if (player == null || Seen("low_hp") || player.Health.IsDead) return;
        if (player.Health.Current > player.Health.Max * LOW_HEALTH_FRACTION) return;
        Enqueue(new Hint
        {
            id = "low_hp",
            text = () => "Low health! Enemies sometimes drop <color=#FF6B6B>hearts</color> that heal you.",
            timeout = 6f,
        }, urgent: true);
    }

    void Enqueue(Hint hint, bool urgent = false)
    {
        if (!GameSettings.TutorialHints || Seen(hint.id)) return;
        if ((current != null && current.id == hint.id) || queue.Exists(h => h.id == hint.id)) return;

        if (urgent)
        {
            // Jump the queue; an interrupted hint comes back right after.
            if (current != null && !current.showWhilePoweringUp)
            {
                queue.Insert(0, current);
                Hide(immediate: true);
            }
            queue.Insert(0, hint);
        }
        else
        {
            queue.Add(hint);
        }
    }

    #endregion

    #region Update

    void Update()
    {
        TrackRunInput();

        if (!GameSettings.TutorialHints)
        {
            queue.Clear();
            if (current != null) Hide(immediate: true);
            return;
        }

        bool poweringUp = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.PoweringUp;
        bool paused = SettingsMenu.IsOpen || KeybindsPanel.IsOpen
                      || (player != null && !GameManager.IsPlaying && !poweringUp);

        if (current == null)
        {
            if (gap > 0f) { gap -= Time.unscaledDeltaTime; return; }
            if (paused) return;
            int next = queue.FindIndex(h => !poweringUp || h.showWhilePoweringUp);
            if (next < 0) return;
            Hint hint = queue[next];
            queue.RemoveAt(next);
            if (!Seen(hint.id)) Show(hint);
            return;
        }

        bool hiddenNow = paused || (poweringUp && !current.showWhilePoweringUp);
        group.alpha = hiddenNow ? 0f : Mathf.MoveTowards(group.alpha, fade >= 0f ? 1f : 0f, Time.unscaledDeltaTime / FADE_SECONDS);
        if (hiddenNow) return;

        if (fade < 0f)
        {
            if (group.alpha <= 0f) Hide(immediate: true);
            return;
        }

        shownFor += Time.unscaledDeltaTime;
        label.text = InputBindings.Format(current.text());

        bool finished = shownFor >= MIN_SHOW_SECONDS && current.done != null && current.done();
        if (finished || shownFor >= current.timeout)
        {
            MarkSeen(current.id);
            fade = -1f; // fade out, then Hide
        }
    }

    /// <summary>Watches the gameplay inputs the early hints ask for, and the run clock for the timed ones.</summary>
    void TrackRunInput()
    {
        if (player == null || !GameManager.IsPlaying) return;

        float dt = Time.deltaTime;
        runTime += dt;
        if (move != null && move.ReadValue<Vector2>().sqrMagnitude > 0.25f) moveHeld += dt;
        if (attack != null && attack.IsPressed()) attackHeld += dt;
        if (special != null && special.WasPressedThisFrame()) specialPressed = true;
        if (dash != null && dash.WasPressedThisFrame()) dashPressed = true;

        if (runTime >= DASH_HINT_AT && Seen("special") && !Seen("dash"))
        {
            Enqueue(new Hint
            {
                id = "dash",
                text = () => "{Dash} to dash through danger. Your cooldowns are shown at the bottom right.",
                done = () => dashPressed,
                timeout = 10f,
            });
        }
        if (runTime >= BOSS_TIMER_HINT_AT && !Seen("boss_timer") && Seen("dash"))
        {
            Enqueue(new Hint
            {
                id = "boss_timer",
                text = () => "Survive until the timer at the top runs out. Then the boss arrives. Beat it to clear the level!",
                timeout = 8f,
            });
        }
    }

    void Show(Hint hint)
    {
        if (canvas == null) Build(); // built on first use, once the game's UI font is loaded
        current = hint;
        shownFor = 0f;
        fade = 1f;
        group.alpha = 0f;
        label.text = InputBindings.Format(hint.text());
        PixelUIKit.Place(panel, new Vector2(0.5f, hint.top ? 1f : 0f), new Vector2(0f, hint.top ? -36f : 150f), panel.sizeDelta,
            new Vector2(0.5f, hint.top ? 1f : 0f));
        canvas.gameObject.SetActive(true);
    }

    void Hide(bool immediate)
    {
        if (current != null) gap = GAP_SECONDS;
        current = null;
        fade = 0f;
        if (group != null) group.alpha = 0f;
        if (canvas != null && immediate) canvas.gameObject.SetActive(false);
    }

    #endregion

    void Build()
    {
        canvas = PixelUIKit.OverlayCanvas("OnboardingHintsCanvas", 850);
        canvas.transform.SetParent(transform, false);
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        Image bg = PixelUIKit.Panel("Hint", canvas.transform, PanelColor, 4f, raycast: false);
        panel = bg.rectTransform;
        PixelUIKit.Place(panel, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(980f, 96f), new Vector2(0.5f, 0f));

        title = PixelUIKit.Text("Tag", panel, "TIP", 20f, TextAlignmentOptions.TopLeft, AccentColor);
        title.fontStyle = FontStyles.Bold;
        PixelUIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(80f, 24f), new Vector2(0f, 1f));

        label = PixelUIKit.Text("Text", panel, "", 28f, TextAlignmentOptions.Center);
        PixelUIKit.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(70f, 8f);
        label.rectTransform.offsetMax = new Vector2(-30f, -8f);

        canvas.gameObject.SetActive(false);
    }
}
