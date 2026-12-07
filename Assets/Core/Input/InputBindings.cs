using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Player key bindings: which actions can be rebound, saving/loading the player's overrides
/// (PlayerPrefs), interactive rebinding with conflict swapping, and short display labels
/// ("Space", "RMB", "A", "RT") for on-screen prompts.
///
/// Every rebindable action has two slots per scheme (primary, secondary), backed by real bindings in
/// InputSystem_Actions (an empty path means "unbound"). Any action asset the game uses must be
/// passed to <see cref="Register"/> so it receives the overrides (VSPlayer does this on spawn).
/// </summary>
public static class InputBindings
{
    public enum Scheme { KeyboardMouse, Gamepad }

    public const int SLOTS = 2;
    const string PREFS_KEY = "Settings_BindingOverrides";
    const string MAP = "Player";
    const string CONFIG_PATH = "InputBindingsConfig";

    /// <summary>A rebindable row: the label shown, the action, and (for Move) the composite part.</summary>
    public readonly struct Entry
    {
        public readonly string label, action, part;
        public Entry(string label, string action, string part = null) { this.label = label; this.action = action; this.part = part; }
    }

    public static readonly Entry[] KeyboardEntries =
    {
        new Entry("Move Up", "Move", "up"),
        new Entry("Move Down", "Move", "down"),
        new Entry("Move Left", "Move", "left"),
        new Entry("Move Right", "Move", "right"),
        new Entry("Attack", "Attack"),
        new Entry("Special / Melee", "SwordAttack"),
        new Entry("Dash", "Dash"),
        new Entry("Use Item", "Interact"),
    };

    public static readonly Entry[] GamepadEntries =
    {
        new Entry("Attack", "Attack"),
        new Entry("Special / Melee", "SwordAttack"),
        new Entry("Dash", "Dash"),
        new Entry("Use Item", "Interact"),
    };

    /// <summary>Raised after any binding changes (rebind, swap, reset).</summary>
    public static event Action Changed;

    static InputActionAsset asset;
    static bool loaded;
    static readonly List<InputActionAsset> registered = new List<InputActionAsset>();

    /// <summary>The game's action asset (with the player's overrides applied).</summary>
    public static InputActionAsset Asset
    {
        get
        {
            if (asset == null)
            {
                var config = Resources.Load<InputBindingsConfig>(CONFIG_PATH);
                asset = config != null ? config.actions : null;
                if (asset == null) Debug.LogWarning("InputBindings: Resources/InputBindingsConfig is missing its actions asset.");
                loaded = false;
            }
            if (asset != null && !loaded)
            {
                loaded = true;
                ApplySaved(asset);
            }
            return asset;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        asset = null;
        loaded = false;
        registered.Clear();
        Changed = null;
    }

    /// <summary>Applies the saved overrides to an action asset and keeps it in sync with later changes.</summary>
    public static void Register(InputActionAsset actions)
    {
        if (actions == null) return;
        registered.RemoveAll(a => a == null);
        if (actions == Asset) return; // already has them
        if (!registered.Contains(actions)) registered.Add(actions);
        ApplySaved(actions);
    }

    static void ApplySaved(InputActionAsset actions)
    {
        actions.RemoveAllBindingOverrides();
        string json = PlayerPrefs.GetString(PREFS_KEY, "");
        if (string.IsNullOrEmpty(json)) return;
        try { actions.LoadBindingOverridesFromJson(json); }
        catch (Exception e) { Debug.LogWarning($"InputBindings: could not load saved bindings ({e.Message})."); }
    }

    static void SaveAndBroadcast()
    {
        InputActionAsset main = Asset;
        if (main == null) return;
        string json = main.SaveBindingOverridesAsJson();
        PlayerPrefs.SetString(PREFS_KEY, json);
        PlayerPrefs.Save();
        registered.RemoveAll(a => a == null);
        foreach (InputActionAsset other in registered) ApplySaved(other);
        Changed?.Invoke();
    }

    #region Lookup

    public static string GroupName(Scheme scheme) => scheme == Scheme.Gamepad ? "Gamepad" : "Keyboard&Mouse";

    public static InputAction FindAction(string action) => Asset != null ? Asset.FindActionMap(MAP)?.FindAction(action) : null;

    static bool InGroup(InputBinding binding, Scheme scheme)
    {
        if (string.IsNullOrEmpty(binding.groups)) return false;
        string group = GroupName(scheme);
        foreach (string g in binding.groups.Split(';')) if (g == group) return true;
        return false;
    }

    /// <summary>Binding index of a slot, or -1 if the action has no such binding.</summary>
    public static int BindingIndex(InputAction action, string part, Scheme scheme, int slot)
    {
        if (action == null) return -1;
        int found = 0;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding b = action.bindings[i];
            if (b.isComposite) continue;
            if (part != null ? (!b.isPartOfComposite || !string.Equals(b.name, part, StringComparison.OrdinalIgnoreCase))
                             : b.isPartOfComposite) continue;
            if (!InGroup(b, scheme)) continue;
            if (found == slot) return i;
            found++;
        }
        return -1;
    }

    public static string EffectivePath(InputAction action, int index) =>
        action == null || index < 0 ? "" : action.bindings[index].effectivePath ?? "";

    #endregion

    #region Display

    /// <summary>Short label for one slot, or "—" when unbound.</summary>
    public static string SlotLabel(Entry entry, Scheme scheme, int slot)
    {
        InputAction action = FindAction(entry.action);
        int index = BindingIndex(action, entry.part, scheme, slot);
        string label = PathLabel(EffectivePath(action, index));
        return string.IsNullOrEmpty(label) ? "—" : label;
    }

    /// <summary>The first bound control for an action, e.g. "Space" or "RT" (empty if unbound).</summary>
    public static string ShortLabel(string actionName, Scheme scheme)
    {
        InputAction action = FindAction(actionName);
        if (action == null) return "";
        if (actionName == "Move")
        {
            if (scheme == Scheme.Gamepad) return "Left Stick";
            string up = PartLabel(action, "up"), left = PartLabel(action, "left"), down = PartLabel(action, "down"), right = PartLabel(action, "right");
            string joined = up + left + down + right;
            return joined.Length == 4 ? joined : $"{up}/{left}/{down}/{right}";
        }
        for (int slot = 0; slot < SLOTS + 2; slot++)
        {
            string label = PathLabel(EffectivePath(action, BindingIndex(action, null, scheme, slot)));
            if (!string.IsNullOrEmpty(label)) return label;
        }
        return "";
    }

    static string PartLabel(InputAction action, string part)
    {
        for (int slot = 0; slot < SLOTS; slot++)
        {
            string label = PathLabel(EffectivePath(action, BindingIndex(action, part, Scheme.KeyboardMouse, slot)));
            if (!string.IsNullOrEmpty(label)) return label;
        }
        return "?";
    }

    /// <summary>Prompt for the device the player is using now: "[Space]" on keyboard, "(A)" on a gamepad.</summary>
    public static string Prompt(string actionName)
    {
        Scheme scheme = UIInputMode.UsingGamepad ? Scheme.Gamepad : Scheme.KeyboardMouse;
        if (actionName == "Look") return scheme == Scheme.Gamepad ? "(Right Stick)" : "[Mouse]";
        string label = ShortLabel(actionName, scheme);
        if (string.IsNullOrEmpty(label)) label = "unbound";
        return scheme == Scheme.Gamepad ? $"({label})" : $"[{label}]";
    }

    /// <summary>Replaces {Action} tokens with the current prompt, e.g. "{Dash} to dash" → "[Shift] to dash".</summary>
    public static string Format(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
        var sb = new System.Text.StringBuilder(text.Length + 16);
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('{', i);
            int close = open >= 0 ? text.IndexOf('}', open) : -1;
            if (open < 0 || close < 0) { sb.Append(text, i, text.Length - i); break; }
            sb.Append(text, i, open - i);
            sb.Append(Prompt(text.Substring(open + 1, close - open - 1)));
            i = close + 1;
        }
        return sb.ToString();
    }

    static readonly Dictionary<string, string> Short = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "<Mouse>/leftButton", "LMB" }, { "<Mouse>/rightButton", "RMB" }, { "<Mouse>/middleButton", "MMB" },
        { "<Mouse>/forwardButton", "Mouse 5" }, { "<Mouse>/backButton", "Mouse 4" },
        { "<Gamepad>/buttonSouth", "A" }, { "<Gamepad>/buttonEast", "B" }, { "<Gamepad>/buttonWest", "X" }, { "<Gamepad>/buttonNorth", "Y" },
        { "<Gamepad>/leftShoulder", "LB" }, { "<Gamepad>/rightShoulder", "RB" },
        { "<Gamepad>/leftTrigger", "LT" }, { "<Gamepad>/rightTrigger", "RT" },
        { "<Gamepad>/leftStickPress", "L3" }, { "<Gamepad>/rightStickPress", "R3" },
        { "<Gamepad>/dpad/up", "D-Pad Up" }, { "<Gamepad>/dpad/down", "D-Pad Down" },
        { "<Gamepad>/dpad/left", "D-Pad Left" }, { "<Gamepad>/dpad/right", "D-Pad Right" },
        { "<Gamepad>/start", "Start" }, { "<Gamepad>/select", "Back" },
        { "<Keyboard>/leftShift", "Shift" }, { "<Keyboard>/rightShift", "R-Shift" },
        { "<Keyboard>/leftCtrl", "Ctrl" }, { "<Keyboard>/rightCtrl", "R-Ctrl" },
        { "<Keyboard>/leftAlt", "Alt" }, { "<Keyboard>/rightAlt", "R-Alt" },
        { "<Keyboard>/upArrow", "Up" }, { "<Keyboard>/downArrow", "Down" },
        { "<Keyboard>/leftArrow", "Left" }, { "<Keyboard>/rightArrow", "Right" },
        { "<Keyboard>/space", "Space" }, { "<Keyboard>/enter", "Enter" }, { "<Keyboard>/tab", "Tab" },
    };

    /// <summary>Short human-readable label for a control path ("" for none).</summary>
    public static string PathLabel(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        // Device-specific layouts (e.g. <XInputController>, <DualShockGamepad>) read like the generic gamepad.
        string generic = path;
        int close = path.IndexOf('>');
        if (path.StartsWith("<") && close > 0)
        {
            string layout = path.Substring(1, close - 1);
            if (layout != "Keyboard" && layout != "Mouse" && InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad"))
                generic = "<Gamepad>" + path.Substring(close + 1);
        }
        if (Short.TryGetValue(generic, out string label)) return label;
        string readable = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return string.IsNullOrEmpty(readable) ? path : readable;
    }

    #endregion

    #region Rebinding

    /// <summary>Control paths the rebind listens to, per scheme.</summary>
    static readonly string[] KeyboardExcluded =
    {
        "<Mouse>/position", "<Mouse>/delta", "<Mouse>/scroll", "<Mouse>/scroll/*", "<Pointer>/position", "<Pointer>/delta",
        "<Keyboard>/anyKey", "<Keyboard>/escape", "<Keyboard>/backspace", "<Keyboard>/delete",
    };

    static readonly string[] GamepadExcluded =
    {
        "<Gamepad>/start", "<Gamepad>/select",
        "<Gamepad>/leftStick", "<Gamepad>/leftStick/*", "<Gamepad>/rightStick", "<Gamepad>/rightStick/*",
    };

    /// <summary>
    /// Listens for the next key/button and binds it to the slot. If another rebindable slot in the same
    /// scheme already uses that control, the two swap. <paramref name="done"/> gets true if something changed.
    /// The returned operation can be cancelled by the caller (Esc / Start / timeout).
    /// </summary>
    public static InputActionRebindingExtensions.RebindingOperation StartRebind(Entry entry, Scheme scheme, int slot, Action<bool> done)
    {
        InputAction action = FindAction(entry.action);
        int index = BindingIndex(action, entry.part, scheme, slot);
        if (index < 0) { done?.Invoke(false); return null; }

        string oldPath = EffectivePath(action, index);
        bool wasEnabled = action.enabled;
        action.Disable();

        var op = action.PerformInteractiveRebinding(index)
            .WithExpectedControlType("Button")
            .WithMagnitudeHavingToBeGreaterThan(0.5f)
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.05f);

        if (scheme == Scheme.Gamepad)
        {
            op.WithControlsHavingToMatchPath("<Gamepad>");
            foreach (string path in GamepadExcluded) op.WithControlsExcluding(path);
        }
        else
        {
            op.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
            foreach (string path in KeyboardExcluded) op.WithControlsExcluding(path);
        }

        void Finish(InputActionRebindingExtensions.RebindingOperation o, bool changed)
        {
            o.Dispose();
            if (wasEnabled) action.Enable();
            if (changed) SaveAndBroadcast();
            done?.Invoke(changed);
        }

        op.OnComplete(o =>
        {
            // Store the generic gamepad path so the binding works on any controller, not just the one used to rebind.
            string newPath = Normalize(EffectivePath(action, index));
            if (newPath != EffectivePath(action, index)) action.ApplyBindingOverride(index, newPath);
            if (newPath != oldPath) SwapConflicts(action, index, newPath, oldPath, scheme);
            Finish(o, newPath != oldPath);
        });
        op.OnCancel(o => Finish(o, false));
        op.Start();
        return op;
    }

    /// <summary>Unbinds a slot (shown as "—").</summary>
    public static void Clear(Entry entry, Scheme scheme, int slot)
    {
        InputAction action = FindAction(entry.action);
        int index = BindingIndex(action, entry.part, scheme, slot);
        if (index < 0) return;
        action.ApplyBindingOverride(index, new InputBinding { overridePath = "" });
        SaveAndBroadcast();
    }

    /// <summary>Gives the old control to whatever other rebindable slot was using the new one.</summary>
    static void SwapConflicts(InputAction changedAction, int changedIndex, string newPath, string oldPath, Scheme scheme)
    {
        Entry[] entries = scheme == Scheme.Gamepad ? GamepadEntries : KeyboardEntries;
        foreach (Entry other in entries)
        {
            InputAction action = FindAction(other.action);
            for (int slot = 0; slot < SLOTS; slot++)
            {
                int index = BindingIndex(action, other.part, scheme, slot);
                if (index < 0 || (action == changedAction && index == changedIndex)) continue;
                if (!SamePath(EffectivePath(action, index), newPath)) continue;
                action.ApplyBindingOverride(index, new InputBinding { overridePath = oldPath ?? "" });
            }
        }
    }

    static bool SamePath(string a, string b) =>
        !string.IsNullOrEmpty(a) && string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Treats device-specific gamepad paths as the generic gamepad, so "&lt;XInputController&gt;/buttonSouth" equals "&lt;Gamepad&gt;/buttonSouth".</summary>
    static string Normalize(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        int close = path.IndexOf('>');
        if (!path.StartsWith("<") || close <= 0) return path;
        string layout = path.Substring(1, close - 1);
        if (layout != "Gamepad" && InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad")) return "<Gamepad>" + path.Substring(close + 1);
        return path;
    }

    /// <summary>Restores the defaults for one scheme.</summary>
    public static void ResetScheme(Scheme scheme)
    {
        if (Asset == null) return;
        string group = GroupName(scheme);
        foreach (InputAction action in Asset.FindActionMap(MAP).actions)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (InGroup(action.bindings[i], scheme)) action.RemoveBindingOverride(i);
            }
        }
        SaveAndBroadcast();
    }

    #endregion
}
