using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Controls screen: two tabs (Keyboard &amp; Mouse, Controller), one row per rebindable action with a
/// primary and secondary slot. Selecting a slot listens for the next key/button (Esc / Start cancels,
/// Backspace / Back clears the slot). Built in code on its own canvas in front of the settings menu.
/// Q/E or LB/RB switch tabs.
/// </summary>
public class KeybindsPanel : MonoBehaviour
{
    public static KeybindsPanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;
    /// <summary>Frame the panel last closed on, so the same Esc press doesn't also close the menu behind.</summary>
    public static int LastClosedFrame { get; private set; } = -1;

    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.88f);
    static readonly Color PanelColor = new Color(0.09f, 0.08f, 0.1f, 0.98f);
    static readonly Color RowColor = new Color(1f, 1f, 1f, 0.04f);
    static readonly Color SlotColor = new Color(1f, 1f, 1f, 0.06f);
    static readonly Color SlotSelectedColor = new Color(1f, 0.84f, 0.3f, 0.25f);
    static readonly Color ListeningColor = new Color(1f, 0.45f, 0.25f, 0.35f);
    static readonly Color AccentColor = new Color(1f, 0.84f, 0.3f);
    static readonly Color TextColor = new Color(0.93f, 0.9f, 0.85f);
    static readonly Color QuietColor = new Color(0.6f, 0.57f, 0.55f);
    static readonly Color ButtonColor = new Color(0.35f, 0.22f, 0.14f, 0.95f);
    static readonly Color ButtonSelectedColor = new Color(0.72f, 0.47f, 0.24f, 1f);

    const float PANEL_WIDTH = 1000f;
    const float ROW_HEIGHT = 52f;
    const float LISTEN_TIMEOUT = 6f;

    class Slot
    {
        public Button button;
        public Image background;
        public TextMeshProUGUI text;
        public int entry, slot;
    }

    TMP_FontAsset font;
    GameObject canvasGo;
    RectTransform list;
    TextMeshProUGUI hint;
    Button keyboardTab, gamepadTab, resetButton, backButton;
    readonly List<Slot> slots = new List<Slot>();
    readonly List<GameObject> rowObjects = new List<GameObject>();

    InputBindings.Scheme scheme = InputBindings.Scheme.KeyboardMouse;
    bool open;
    GameObject previousSelection;

    InputActionRebindingExtensions.RebindingOperation operation;
    Slot listening;
    float listenStarted;
    int ignoreInputUntilFrame;
    bool waitingForRelease;

    public static void Open()
    {
        if (Instance == null)
        {
            var go = new GameObject("KeybindsPanel");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<KeybindsPanel>();
        }
        Instance.Show();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        operation?.Cancel();
    }

    void Show()
    {
        if (open) return;
        if (canvasGo == null) Build();
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        scheme = UIInputMode.UsingGamepad ? InputBindings.Scheme.Gamepad : InputBindings.Scheme.KeyboardMouse;
        canvasGo.SetActive(true);
        open = true;
        ignoreInputUntilFrame = Time.frameCount + 1; // the press that opened us
        Rebuild();
    }

    public void Close()
    {
        if (!open) return;
        StopListening(cancel: true);
        open = false;
        LastClosedFrame = Time.frameCount;
        canvasGo.SetActive(false);
        UIInputMode.Focus(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
    }

    void Update()
    {
        if (!open) return;

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        if (listening != null)
        {
            UpdateListening(kb, pad);
            return;
        }
        if (Time.frameCount <= ignoreInputUntilFrame) return;

        bool back = (kb != null && kb.escapeKey.wasPressedThisFrame)
                    || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (back) { Close(); return; }

        bool prevTab = (kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool nextTab = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if (prevTab || nextTab)
        {
            SetScheme(scheme == InputBindings.Scheme.KeyboardMouse ? InputBindings.Scheme.Gamepad : InputBindings.Scheme.KeyboardMouse);
        }

        UpdateHighlights();
    }

    void UpdateListening(Keyboard kb, Gamepad pad)
    {
        // Don't start listening until the button that chose the slot is released, or it binds itself.
        if (waitingForRelease)
        {
            bool held = (pad != null && (pad.buttonSouth.isPressed || pad.startButton.isPressed))
                        || (kb != null && (kb.enterKey.isPressed || kb.spaceKey.isPressed || kb.numpadEnterKey.isPressed))
                        || (Mouse.current != null && Mouse.current.leftButton.isPressed);
            if (held) return;
            waitingForRelease = false;
            BeginOperation();
            return;
        }

        bool clear = (kb != null && (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame))
                     || (pad != null && pad.selectButton.wasPressedThisFrame);
        bool cancel = (pad != null && pad.startButton.wasPressedThisFrame)
                      || Time.unscaledTime - listenStarted > LISTEN_TIMEOUT;

        if (clear)
        {
            Slot target = listening;
            StopListening(cancel: true);
            InputBindings.Clear(Entries[target.entry], scheme, target.slot);
            RefreshLabels();
        }
        else if (cancel)
        {
            StopListening(cancel: true);
        }
        else if (listening != null)
        {
            float left = Mathf.Max(0f, LISTEN_TIMEOUT - (Time.unscaledTime - listenStarted));
            listening.text.text = $"Press a key… {Mathf.CeilToInt(left)}";
        }
    }

    InputBindings.Entry[] Entries => scheme == InputBindings.Scheme.Gamepad ? InputBindings.GamepadEntries : InputBindings.KeyboardEntries;

    #region Listening

    void StartListening(Slot slot)
    {
        if (listening != null || Time.frameCount <= ignoreInputUntilFrame) return;
        listening = slot;
        listenStarted = Time.unscaledTime;
        waitingForRelease = true;
        slot.background.color = ListeningColor;
        slot.text.text = "Press a key…";
        hint.text = scheme == InputBindings.Scheme.Gamepad
            ? "Press a button.  Start cancels, Back clears."
            : "Press a key or mouse button.  Esc cancels, Backspace clears.";
        // Stop the menu from also reacting to the key being bound (arrows, Enter, A…).
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
    }

    void BeginOperation()
    {
        Slot target = listening;
        operation = InputBindings.StartRebind(Entries[target.entry], scheme, target.slot, changed =>
        {
            operation = null;
            if (listening == target) EndListening();
        });
    }

    void StopListening(bool cancel)
    {
        if (listening == null) return;
        var op = operation;
        operation = null;
        if (cancel && op != null) op.Cancel(); // triggers the done callback, which no longer matches
        EndListening();
    }

    void EndListening()
    {
        listening = null;
        waitingForRelease = false;
        ignoreInputUntilFrame = Time.frameCount + 1; // so Esc / the bound key doesn't also close or click
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
        RefreshLabels();
    }

    #endregion

    #region Build

    void Build()
    {
        font = PixelUIStyle.Instance != null && PixelUIStyle.Instance.font != null ? PixelUIStyle.Instance.font : TMP_Settings.defaultFontAsset;

        canvasGo = new GameObject("KeybindsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Image dim = NewImage("Dim", canvasGo.transform, DimColor);
        Stretch(dim.rectTransform);

        Image panel = NewImage("Panel", canvasGo.transform, PanelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.sizeDelta = new Vector2(PANEL_WIDTH, 0f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 30, 34);
        layout.spacing = 8f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI title = NewText("Title", panelRect, "Controls", 52, TextAlignmentOptions.Center, AccentColor);
        title.fontStyle = FontStyles.Bold;
        SetHeight(title.gameObject, 70f);

        RectTransform tabs = HorizontalRow("Tabs", panelRect, 64f, 20f);
        keyboardTab = AddButton(tabs, "Keyboard & Mouse", () => SetScheme(InputBindings.Scheme.KeyboardMouse), 360f);
        gamepadTab = AddButton(tabs, "Controller", () => SetScheme(InputBindings.Scheme.Gamepad), 360f);
        TextMeshProUGUI tabHint = NewText("TabHint", panelRect, "Q / E  or  LB / RB  to switch", 22, TextAlignmentOptions.Center, QuietColor);
        SetHeight(tabHint.gameObject, 28f);

        // Column headers
        Image header = NewImage("Header", panelRect, Color.clear);
        SetHeight(header.gameObject, 36f);
        TextMeshProUGUI h1 = NewText("Action", header.rectTransform, "ACTION", 22, TextAlignmentOptions.MidlineLeft, AccentColor);
        Anchor(h1.rectTransform, 0f, 0.4f, 20f, 0f);
        TextMeshProUGUI h2 = NewText("Primary", header.rectTransform, "PRIMARY", 22, TextAlignmentOptions.Center, AccentColor);
        Anchor(h2.rectTransform, 0.4f, 0.7f, 0f, 0f);
        TextMeshProUGUI h3 = NewText("Secondary", header.rectTransform, "SECONDARY", 22, TextAlignmentOptions.Center, AccentColor);
        Anchor(h3.rectTransform, 0.7f, 1f, 0f, 0f);

        var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list = (RectTransform)listGo.transform;
        list.SetParent(panelRect, false);
        var listLayout = listGo.GetComponent<VerticalLayoutGroup>();
        listLayout.spacing = 6f;
        listLayout.childControlWidth = listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;

        hint = NewText("Hint", panelRect, "", 22, TextAlignmentOptions.Center, QuietColor);
        SetHeight(hint.gameObject, 40f);

        RectTransform footer = HorizontalRow("Footer", panelRect, 70f, 24f);
        resetButton = AddButton(footer, "Reset Defaults", () => { InputBindings.ResetScheme(scheme); RefreshLabels(); }, 300f);
        backButton = AddButton(footer, "Back", Close, 300f);

        canvasGo.SetActive(false);
    }

    void SetScheme(InputBindings.Scheme newScheme)
    {
        if (listening != null) return;
        scheme = newScheme;
        Rebuild();
    }

    /// <summary>Rebuilds the rows for the current tab.</summary>
    void Rebuild()
    {
        foreach (GameObject go in rowObjects) Destroy(go);
        rowObjects.Clear();
        slots.Clear();

        InputBindings.Entry[] entries = Entries;
        for (int e = 0; e < entries.Length; e++)
        {
            Image row = NewImage(entries[e].label, list, RowColor);
            SetHeight(row.gameObject, ROW_HEIGHT);
            rowObjects.Add(row.gameObject);
            TextMeshProUGUI label = NewText("Label", row.rectTransform, entries[e].label, 28, TextAlignmentOptions.MidlineLeft, TextColor);
            Anchor(label.rectTransform, 0f, 0.4f, 20f, 0f);
            for (int s = 0; s < InputBindings.SLOTS; s++) slots.Add(AddSlot(row.rectTransform, e, s));
        }

        // Fixed controls, for reference.
        string fixedText = scheme == InputBindings.Scheme.Gamepad
            ? "Move: Left Stick     Aim: Right Stick     Pause: Start"
            : "Aim: Mouse     Pause: Esc";
        TextMeshProUGUI fixedRow = NewText("Fixed", list, fixedText, 24, TextAlignmentOptions.Center, QuietColor);
        SetHeight(fixedRow.gameObject, 40f);
        rowObjects.Add(fixedRow.gameObject);

        RefreshLabels();
        RebuildNavigation();
        UIInputMode.Focus(slots.Count > 0 ? slots[0].button.gameObject : backButton.gameObject);
    }

    Slot AddSlot(RectTransform row, int entry, int slotIndex)
    {
        Image bg = NewImage("Slot" + slotIndex, row, SlotColor);
        float x0 = slotIndex == 0 ? 0.4f : 0.7f;
        bg.rectTransform.anchorMin = new Vector2(x0, 0f);
        bg.rectTransform.anchorMax = new Vector2(x0 + 0.3f, 1f);
        bg.rectTransform.offsetMin = new Vector2(8f, 6f);
        bg.rectTransform.offsetMax = new Vector2(-8f, -6f);
        Button button = bg.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        TextMeshProUGUI text = NewText("Text", bg.rectTransform, "", 26, TextAlignmentOptions.Center, AccentColor);
        Stretch(text.rectTransform);
        var slot = new Slot { button = button, background = bg, text = text, entry = entry, slot = slotIndex };
        button.onClick.AddListener(() => StartListening(slot));
        return slot;
    }

    void RefreshLabels()
    {
        InputBindings.Entry[] entries = Entries;
        foreach (Slot s in slots)
        {
            if (s == listening) continue;
            s.text.text = InputBindings.SlotLabel(entries[s.entry], scheme, s.slot);
        }
        if (listening == null)
        {
            hint.text = scheme == InputBindings.Scheme.Gamepad
                ? "Select a slot and press the new button."
                : "Select a slot and press the new key or mouse button.";
        }
        SetTabLook(keyboardTab, scheme == InputBindings.Scheme.KeyboardMouse);
        SetTabLook(gamepadTab, scheme == InputBindings.Scheme.Gamepad);
        UpdateHighlights();
    }

    void SetTabLook(Button tab, bool active)
    {
        var text = tab.GetComponentInChildren<TextMeshProUGUI>();
        if (text != null) text.color = active ? AccentColor : QuietColor;
    }

    void UpdateHighlights()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        foreach (Slot s in slots)
        {
            if (s == listening) continue;
            s.background.color = s.button.gameObject == selected ? SlotSelectedColor : SlotColor;
        }
        foreach (Button b in new[] { keyboardTab, gamepadTab, resetButton, backButton })
            b.GetComponent<Outline>().enabled = b.gameObject == selected;
    }

    /// <summary>Grid navigation: tabs on top, slot grid, footer at the bottom; nothing escapes the panel.</summary>
    void RebuildNavigation()
    {
        int rows = Entries.Length;
        Selectable At(int r, int c) => slots[r * InputBindings.SLOTS + c].button;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < InputBindings.SLOTS; c++)
            {
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = r > 0 ? At(r - 1, c) : (c == 0 ? keyboardTab : gamepadTab);
                nav.selectOnDown = r < rows - 1 ? At(r + 1, c) : (c == 0 ? resetButton : backButton);
                nav.selectOnLeft = c > 0 ? At(r, c - 1) : null;
                nav.selectOnRight = c < InputBindings.SLOTS - 1 ? At(r, c + 1) : null;
                At(r, c).navigation = nav;
            }
        }

        Selectable firstLeft = rows > 0 ? At(0, 0) : resetButton;
        Selectable firstRight = rows > 0 ? At(0, 1) : backButton;
        Selectable lastLeft = rows > 0 ? At(rows - 1, 0) : keyboardTab;
        Selectable lastRight = rows > 0 ? At(rows - 1, 1) : gamepadTab;
        SetNav(keyboardTab, resetButton, firstLeft, null, gamepadTab);
        SetNav(gamepadTab, backButton, firstRight, keyboardTab, null);
        SetNav(resetButton, lastLeft, keyboardTab, null, backButton);
        SetNav(backButton, lastRight, gamepadTab, resetButton, null);
    }

    static void SetNav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }

    #endregion

    #region Helpers

    RectTransform HorizontalRow(string name, RectTransform parent, float height, float spacing)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var h = go.GetComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        SetHeight(go, height);
        return rt;
    }

    Button AddButton(RectTransform parent, string label, Action onClick, float width)
    {
        Image image = NewImage(label + "Button", parent, Color.white);
        var element = image.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = width;
        element.preferredHeight = 62f;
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
        button.onClick.AddListener(() => { if (listening == null && Time.frameCount > ignoreInputUntilFrame) onClick(); });
        TextMeshProUGUI text = NewText("Text", image.rectTransform, label, 28, TextAlignmentOptions.Center, TextColor);
        text.fontStyle = FontStyles.Bold;
        Stretch(text.rectTransform);
        if (PixelUI.Style(button, PixelUI.Skin.Blue, element.preferredHeight, 28f)) outline.effectDistance = new Vector2(4f, -4f);
        return button;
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

    static void Anchor(RectTransform rect, float xMin, float xMax, float left, float right)
    {
        rect.anchorMin = new Vector2(xMin, 0f);
        rect.anchorMax = new Vector2(xMax, 1f);
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(right, 0f);
    }

    #endregion
}
