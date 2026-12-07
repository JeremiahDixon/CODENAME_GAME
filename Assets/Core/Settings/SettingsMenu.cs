using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Audio + display settings overlay, built entirely in code (no scene setup needed).
/// Opened from the main menu's Settings button via <see cref="Open"/>, and during a run with
/// Esc / gamepad Start, where it doubles as the pause menu (Resume / Main Menu).
/// Lives on a persistent object created at startup.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;

    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.7f);
    static readonly Color PanelColor = new Color(0.09f, 0.08f, 0.1f, 0.97f);
    static readonly Color RowColor = new Color(1f, 1f, 1f, 0.04f);
    static readonly Color RowSelectedColor = new Color(1f, 0.84f, 0.3f, 0.18f);
    static readonly Color AccentColor = new Color(1f, 0.84f, 0.3f);
    static readonly Color TextColor = new Color(0.93f, 0.9f, 0.85f);
    static readonly Color DisabledTextColor = new Color(0.5f, 0.48f, 0.46f);
    static readonly Color TrackColor = new Color(0.22f, 0.2f, 0.22f);
    static readonly Color ButtonColor = new Color(0.35f, 0.22f, 0.14f, 0.95f);
    static readonly Color ButtonSelectedColor = new Color(0.72f, 0.47f, 0.24f, 1f);

    const float PANEL_WIDTH = 900f;
    const float ROW_HEIGHT = 52f;
    const float ROW_SPACING = 8f;

    class Row
    {
        public Selectable selectable;
        public Image background;
        public TextMeshProUGUI label, value;
        public Func<string> getValue;
        public Func<bool> isEnabled;
    }

    readonly List<Row> rows = new List<Row>();
    readonly List<Button> footerButtons = new List<Button>();

    TMP_FontAsset font;
    GameObject canvasGo;
    TextMeshProUGUI title;
    RectTransform footer;
    Button resumeButton, mainMenuButton, backButton, devToolsButton, controlsButton;
    List<Vector2Int> resolutions;
    GameObject previousSelection;
    bool open, pausedGame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStartup()
    {
        if (Instance != null) return;
        var go = new GameObject("SettingsMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<SettingsMenu>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    #region Open / close

    /// <summary>Opens the settings from a menu (no pause, shows a Back button).</summary>
    public static void Open()
    {
        if (Instance == null) CreateOnStartup();
        Instance.Show(pause: false);
    }

    void Show(bool pause)
    {
        if (open) return;
        if (canvasGo == null) Build();

        pausedGame = pause;
        if (pause && GameManager.Instance != null) GameManager.Instance.SetState(GameManager.GameState.Paused);
        if (KeybindsPanel.IsOpen) KeybindsPanel.Instance.Close();

        title.text = pause ? "Paused" : "Settings";
        resumeButton.gameObject.SetActive(pause);
        mainMenuButton.gameObject.SetActive(pause);
        if (devToolsButton != null) devToolsButton.gameObject.SetActive(pause);
        backButton.gameObject.SetActive(!pause);

        resolutions = GameSettings.AvailableResolutions();
        EnsureEventSystem();
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        canvasGo.SetActive(true);
        open = true;
        Refresh();
        Select(pause ? resumeButton : rows[0].selectable);
    }

    /// <summary>Closes the menu, resuming the run if it paused one.</summary>
    public void Close()
    {
        if (!open) return;
        if (KeybindsPanel.IsOpen) KeybindsPanel.Instance.Close();
        open = false;
        canvasGo.SetActive(false);
        GameSettings.Save();

        if (pausedGame && GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Paused)
            GameManager.Instance.SetState(GameManager.GameState.Playing);
        pausedGame = false;

        UIInputMode.Focus(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
    }

    void QuitToMainMenu()
    {
        pausedGame = false; // Scene change resets the state; don't resume.
        Close();
        if (GameManager.Instance != null) GameManager.Instance.LoadMainMenu();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool start = pad != null && pad.startButton.wasPressedThisFrame;
        bool back = pad != null && pad.buttonEast.wasPressedThisFrame;

        // The keybinds screen sits in front and handles its own keys (Esc there must not also close this).
        if (KeybindsPanel.IsOpen || Time.frameCount == KeybindsPanel.LastClosedFrame) return;

        if (!open)
        {
            bool canPause = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Playing;
            if (canPause && (escape || start)) Show(pause: true);
            return;
        }

        if (escape || start || back) { Close(); return; }

        // Picking something to highlight for keyboard/gamepad (and following the mouse) is UIInputMode's job;
        // it only chooses from this menu while it's open, because this canvas is in front.
        UpdateHighlights();
    }

    bool IsOurs(GameObject go) => go != null && go.transform.IsChildOf(canvasGo.transform);

    /// <summary>Where keyboard/gamepad selection starts; selected immediately only if the player is navigating.</summary>
    static void Select(Selectable selectable)
    {
        if (selectable != null) UIInputMode.Focus(selectable.gameObject);
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(go);
    }

    #endregion

    #region Refresh

    void Refresh()
    {
        foreach (Row row in rows)
        {
            bool enabled = row.isEnabled == null || row.isEnabled();
            row.selectable.interactable = enabled;
            row.label.color = enabled ? TextColor : DisabledTextColor;
            if (row.value != null)
            {
                row.value.text = row.getValue();
                row.value.color = enabled ? AccentColor : DisabledTextColor;
            }
        }
        RebuildNavigation();
        UpdateHighlights();
    }

    /// <summary>Explicit up/down chain through enabled rows and then the footer buttons, so the gamepad can't wander onto the menu behind.</summary>
    void RebuildNavigation()
    {
        var chain = new List<Selectable>();
        foreach (Row row in rows) if (row.selectable.interactable) chain.Add(row.selectable);
        var buttons = new List<Selectable>();
        foreach (Button b in footerButtons) if (b.gameObject.activeSelf) buttons.Add(b);

        Selectable firstButton = buttons.Count > 0 ? buttons[0] : null;
        for (int i = 0; i < chain.Count; i++)
        {
            Navigation nav = chain[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = i > 0 ? chain[i - 1] : firstButton;
            nav.selectOnDown = i < chain.Count - 1 ? chain[i + 1] : firstButton;
            nav.selectOnLeft = nav.selectOnRight = null;
            chain[i].navigation = nav;
        }

        Selectable lastRow = chain.Count > 0 ? chain[chain.Count - 1] : null;
        Selectable firstRow = chain.Count > 0 ? chain[0] : null;
        for (int i = 0; i < buttons.Count; i++)
        {
            Navigation nav = buttons[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = lastRow;
            nav.selectOnDown = firstRow;
            nav.selectOnLeft = i > 0 ? buttons[i - 1] : null;
            nav.selectOnRight = i < buttons.Count - 1 ? buttons[i + 1] : null;
            buttons[i].navigation = nav;
        }
    }

    void UpdateHighlights()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        foreach (Row row in rows)
            row.background.color = row.selectable.gameObject == selected ? RowSelectedColor : RowColor;
        foreach (Button button in footerButtons)
            button.GetComponent<Outline>().enabled = button.gameObject == selected;
    }

    #endregion

    #region Build

    void Build()
    {
        font = FindSceneFont();

        canvasGo = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Full-screen dimmer that also swallows clicks meant for the UI behind.
        Image dim = NewImage("Dim", canvasGo.transform, DimColor);
        Stretch(dim.rectTransform);

        Image panel = NewImage("Panel", canvasGo.transform, PanelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.sizeDelta = new Vector2(PANEL_WIDTH, 0f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 36, 40);
        layout.spacing = ROW_SPACING;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        title = NewText("Title", panelRect, "Settings", 56, TextAlignmentOptions.Center, AccentColor);
        title.fontStyle = FontStyles.Bold;
        SetHeight(title.gameObject, 80f);

        AddHeader(panelRect, "Audio");
        AddSlider(panelRect, "Master Volume", () => GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        AddSlider(panelRect, "Music Volume", () => GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        AddSlider(panelRect, "Sound Effects", () => GameSettings.SfxVolume, GameSettings.SetSfxVolume);

        AddHeader(panelRect, "Display");
        if (GameSettings.SupportsDisplaySettings)
        {
            AddCycler(panelRect, "Window Mode",
                () => WindowModeName(GameSettings.Window),
                step => GameSettings.SetWindowMode((GameSettings.WindowMode)Wrap((int)GameSettings.Window + step, 3)));
            AddCycler(panelRect, "Resolution",
                () => GameSettings.Window == GameSettings.WindowMode.Borderless
                    ? $"{Display.main.systemWidth} x {Display.main.systemHeight} (desktop)"
                    : $"{GameSettings.Resolution.x} x {GameSettings.Resolution.y}",
                step =>
                {
                    int index = resolutions.IndexOf(GameSettings.Resolution);
                    if (index < 0) index = resolutions.Count - 1;
                    GameSettings.SetResolution(resolutions[Wrap(index + step, resolutions.Count)]);
                },
                () => GameSettings.Window != GameSettings.WindowMode.Borderless);
        }
        AddCycler(panelRect, "VSync",
            () => GameSettings.VSync ? "On" : "Off",
            _ => GameSettings.SetVSync(!GameSettings.VSync));
        AddCycler(panelRect, "Frame Rate Cap",
            () => GameSettings.VSync ? "Synced to display" : FpsName(GameSettings.FpsCap),
            step =>
            {
                int[] options = GameSettings.FpsCapOptions;
                int index = Array.IndexOf(options, GameSettings.FpsCap);
                if (index < 0) index = options.Length - 1;
                GameSettings.SetFpsCap(options[Wrap(index + step, options.Length)]);
            },
            () => !GameSettings.VSync);

        AddHeader(panelRect, "Gameplay");
        AddCycler(panelRect, "Damage Numbers",
            () => GameSettings.DamageNumbers ? "On" : "Off",
            _ => GameSettings.SetDamageNumbers(!GameSettings.DamageNumbers));
        AddCycler(panelRect, "Screen Shake",
            () => GameSettings.ScreenShake ? "On" : "Off",
            _ => GameSettings.SetScreenShake(!GameSettings.ScreenShake));
        AddCycler(panelRect, "Tutorial Hints",
            () => GameSettings.TutorialHints ? "On" : "Off",
            _ => GameSettings.SetTutorialHints(!GameSettings.TutorialHints));

        // Footer buttons
        var footerGo = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        footer = (RectTransform)footerGo.transform;
        footer.SetParent(panelRect, false);
        var footerLayout = footerGo.GetComponent<HorizontalLayoutGroup>();
        footerLayout.spacing = 24f;
        footerLayout.childAlignment = TextAnchor.MiddleCenter;
        footerLayout.childControlWidth = true;
        footerLayout.childControlHeight = true;
        footerLayout.childForceExpandWidth = false;
        footerLayout.padding = new RectOffset(0, 0, 24, 0);
        SetHeight(footerGo, 70f + 24f);

        resumeButton = AddButton("Resume", Close);
        controlsButton = AddButton("Controls", KeybindsPanel.Open);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TESTER_BUILD
        // F1 doesn't reach the game in a browser (itch.io), so the pause menu offers the panel too.
        devToolsButton = AddButton("Dev Tools", () => { Close(); DevTools.ShowPanel(); });
#endif
        mainMenuButton = AddButton("Main Menu", QuitToMainMenu);
        backButton = AddButton("Back", Close);

        canvasGo.SetActive(false);
    }

    void AddHeader(RectTransform parent, string text)
    {
        TextMeshProUGUI header = NewText(text + "Header", parent, text.ToUpperInvariant(), 26, TextAlignmentOptions.BottomLeft, AccentColor);
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 6f;
        SetHeight(header.gameObject, 52f);
    }

    Row NewRow(RectTransform parent, string label)
    {
        Image bg = NewImage(label, parent, RowColor);
        SetHeight(bg.gameObject, ROW_HEIGHT);
        TextMeshProUGUI labelText = NewText("Label", bg.rectTransform, label, 30, TextAlignmentOptions.MidlineLeft, TextColor);
        Anchor(labelText.rectTransform, 0f, 0.42f, 20f, 0f);
        var row = new Row { background = bg, label = labelText };
        rows.Add(row);
        return row;
    }

    void AddSlider(RectTransform parent, string label, Func<float> get, Action<float> set)
    {
        Row row = NewRow(parent, label);
        RectTransform bgRect = row.background.rectTransform;

        var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        RectTransform sliderRect = (RectTransform)sliderGo.transform;
        sliderRect.SetParent(bgRect, false);
        Anchor(sliderRect, 0.44f, 0.86f, 0f, 0f);
        sliderRect.offsetMin = new Vector2(0f, 22f);
        sliderRect.offsetMax = new Vector2(-10f, -22f);

        Image track = NewImage("Track", sliderRect, TrackColor);
        Stretch(track.rectTransform);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(sliderRect, false);
        Stretch(fillArea);
        Image fill = NewImage("Fill", fillArea, AccentColor);
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(sliderRect, false);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(10f, -10f);
        handleArea.offsetMax = new Vector2(-10f, 10f);
        Image handle = NewImage("Handle", handleArea, Color.white);
        handle.rectTransform.sizeDelta = new Vector2(20f, 0f);

        Slider slider = sliderGo.GetComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(get());
        slider.onValueChanged.AddListener(v =>
        {
            // Snap to 5% steps so keyboard/gamepad moves feel even.
            float snapped = Mathf.Round(v * 20f) / 20f;
            set(snapped);
            slider.SetValueWithoutNotify(snapped);
            Refresh();
        });

        TextMeshProUGUI value = NewText("Value", bgRect, "", 28, TextAlignmentOptions.MidlineRight, AccentColor);
        Anchor(value.rectTransform, 0.86f, 1f, 0f, -20f);

        row.selectable = slider;
        row.value = value;
        row.getValue = () => $"{Mathf.RoundToInt(get() * 100f)}%";
    }

    void AddCycler(RectTransform parent, string label, Func<string> getValue, Action<int> step, Func<bool> isEnabled = null)
    {
        Row row = NewRow(parent, label);
        RectTransform bgRect = row.background.rectTransform;

        // The cycler covers the value half of the row so clicks on either side step back / forward.
        var cyclerGo = new GameObject("Cycler", typeof(RectTransform), typeof(Image), typeof(SettingsCycler));
        RectTransform cyclerRect = (RectTransform)cyclerGo.transform;
        cyclerRect.SetParent(bgRect, false);
        Anchor(cyclerRect, 0.44f, 1f, 0f, -10f);
        cyclerGo.GetComponent<Image>().color = Color.clear;

        SettingsCycler cycler = cyclerGo.GetComponent<SettingsCycler>();
        cycler.transition = Selectable.Transition.None;
        cycler.Step = s => { step(s); Refresh(); };

        TextMeshProUGUI left = NewText("Left", cyclerRect, "<", 32, TextAlignmentOptions.MidlineLeft, AccentColor);
        Anchor(left.rectTransform, 0f, 0.1f, 0f, 0f);
        TextMeshProUGUI right = NewText("Right", cyclerRect, ">", 32, TextAlignmentOptions.MidlineRight, AccentColor);
        Anchor(right.rectTransform, 0.9f, 1f, 0f, 0f);
        TextMeshProUGUI value = NewText("Value", cyclerRect, "", 28, TextAlignmentOptions.Center, AccentColor);
        Anchor(value.rectTransform, 0.1f, 0.9f, 0f, 0f);

        row.selectable = cycler;
        row.value = value;
        row.getValue = getValue;
        row.isEnabled = isEnabled;
    }

    Button AddButton(string label, Action onClick)
    {
        Image image = NewImage(label + "Button", footer, Color.white);
        var element = image.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 190f;
        element.preferredHeight = 70f;
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = AccentColor;
        outline.effectDistance = new Vector2(3f, -3f);
        outline.enabled = false;
        Button button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = ButtonSelectedColor;
        colors.selectedColor = ButtonSelectedColor;
        colors.pressedColor = ButtonColor * 0.8f;
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick());
        TextMeshProUGUI text = NewText("Text", image.rectTransform, label, 32, TextAlignmentOptions.Center, TextColor);
        text.fontStyle = FontStyles.Bold;
        Stretch(text.rectTransform);
        // Match the rest of the game's buttons (shared pixel style) when it's been built. The outline stays:
        // UpdateHighlights uses it as the gamepad selection marker.
        if (PixelUI.Style(button, PixelUI.Skin.Blue, element.preferredHeight, 32f))
        {
            outline.effectDistance = new Vector2(4f, -4f);
        }
        footerButtons.Add(button);
        return button;
    }

    #endregion

    #region Helpers

    static string WindowModeName(GameSettings.WindowMode mode) => mode switch
    {
        GameSettings.WindowMode.Fullscreen => "Fullscreen",
        GameSettings.WindowMode.Windowed => "Windowed",
        _ => "Borderless Window",
    };

    static string FpsName(int cap) => cap <= 0 ? "Unlimited" : $"{cap} FPS";

    static int Wrap(int i, int count) => ((i % count) + count) % count;

    /// <summary>Uses the same font as the game's own UI where possible.</summary>
    static TMP_FontAsset FindSceneFont()
    {
        if (PixelUIStyle.Instance != null && PixelUIStyle.Instance.font != null) return PixelUIStyle.Instance.font;
        TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>();
        if (existing != null && existing.font != null) return existing.font;
        return TMP_Settings.defaultFontAsset;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    TextMeshProUGUI NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return tmp;
    }

    static void SetHeight(GameObject go, float height)
    {
        var element = go.GetComponent<LayoutElement>();
        if (element == null) element = go.AddComponent<LayoutElement>();
        element.preferredHeight = height;
        element.minHeight = height;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>Stretches vertically and spans [xMin, xMax] of the parent's width, with left/right insets.</summary>
    static void Anchor(RectTransform rect, float xMin, float xMax, float left, float right)
    {
        rect.anchorMin = new Vector2(xMin, 0f);
        rect.anchorMax = new Vector2(xMax, 1f);
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(right, 0f);
    }

    #endregion
}
