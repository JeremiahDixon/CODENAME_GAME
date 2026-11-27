using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// Keeps menu highlighting consistent when switching between mouse, keyboard and gamepad.
///  - Mouse: hovering a button selects it and moving off clears it, so exactly one thing is ever highlighted
///    and clicks never leave a "stuck" selection behind.
///  - Keyboard / gamepad: the first press just picks something to highlight (the last hovered or selected
///    item, the menu's default, or the top-left button of the front-most menu); after that it navigates.
///  - The cursor hides while using a gamepad and comes back as soon as the mouse moves.
/// Menus call <see cref="Focus"/> instead of EventSystem.SetSelectedGameObject when they open.
/// Runs after the EventSystem each frame so a navigation press isn't applied twice.
/// </summary>
[DefaultExecutionOrder(1000)]
public class UIInputMode : MonoBehaviour
{
    public enum Device { Mouse, Keyboard, Gamepad }

    const float STICK_THRESHOLD = 0.45f;
    const float TRIGGER_THRESHOLD = 0.5f;
    const float MOUSE_MOVE_THRESHOLD_SQR = 9f; // pixels², so hand tremor on a resting mouse doesn't count

    static UIInputMode instance;
    static GameObject preferred;  // the open menu's default (from Focus)
    static GameObject remembered; // last thing hovered or selected
    static bool waitForMouseMove;  // a menu just opened under a resting pointer
    static GameObject clearedWhileWaiting;

    readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    PointerEventData pointerData;
    EventSystem pointerDataOwner;

    /// <summary>The device the player used last.</summary>
    public static Device Current { get; private set; } = Device.Mouse;

    /// <summary>True when menus should show a keyboard/gamepad selection (anything but the mouse).</summary>
    public static bool Navigating => Current != Device.Mouse;

    public static bool UsingGamepad => Current == Device.Gamepad;

    /// <summary>Raised when the active device changes.</summary>
    public static event Action<Device> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("UIInputMode");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UIInputMode>();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>
    /// A new screen starts in mouse mode unless the player is on a gamepad: keyboard navigation is something
    /// they opt into per menu (by pressing an arrow key), not something carried over from the last screen.
    /// </summary>
    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (Current != Device.Gamepad) WaitForMouseMove();
        if (Current != Device.Keyboard) return;
        Current = Device.Mouse;
        Changed?.Invoke(Device.Mouse);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
        preferred = remembered = null;
        waitForMouseMove = false;
        clearedWhileWaiting = null;
        wasDown.Clear();
        Current = Device.Mouse;
        Changed = null;
    }

    /// <summary>
    /// A menu opened (or changed page): <paramref name="go"/> is where keyboard/gamepad selection should start.
    /// It's selected right away only when the player is navigating; with the mouse it's just remembered.
    /// </summary>
    public static void Focus(GameObject go)
    {
        preferred = go;
        remembered = go;
        if (!Navigating) WaitForMouseMove();
        var es = EventSystem.current;
        if (es == null) return;
        if (Navigating && go != null && go.activeInHierarchy) es.SetSelectedGameObject(go);
        else es.SetSelectedGameObject(null); // mouse: hover decides; navigating with no default: Update picks one
    }

    static void WaitForMouseMove()
    {
        waitForMouseMove = true;
        clearedWhileWaiting = null;
    }

    /// <summary>Notes <paramref name="go"/> as where navigation should resume, without selecting it.</summary>
    public static void Remember(GameObject go)
    {
        if (go != null) remembered = go;
    }

    void Update()
    {
        Device? used = DetectInput();
        if (used.HasValue && used.Value != Current) Switch(used.Value);

        var es = EventSystem.current;
        if (es == null) return;

        if (Current == Device.Mouse)
        {
            HoverSelect(es);
        }
        else
        {
            GameObject selected = es.currentSelectedGameObject;
            if (selected == null || !IsUsable(selected))
            {
                GameObject target = PickTarget();
                if (target != null && target != selected) es.SetSelectedGameObject(target);
            }
            else remembered = selected;
        }
    }

    void Switch(Device device)
    {
        Device previous = Current;
        Current = device;
        Cursor.visible = device != Device.Gamepad;

        var es = EventSystem.current;
        if (es != null)
        {
            if (device == Device.Mouse)
            {
                if (es.currentSelectedGameObject != null && !IsTextInput(es.currentSelectedGameObject))
                {
                    remembered = es.currentSelectedGameObject;
                    es.SetSelectedGameObject(null); // HoverSelect picks up whatever is under the pointer
                }
            }
            else if (previous == Device.Mouse)
            {
                // Drop the mouse-hover highlight so only the navigation selection shows.
                ClearPointerHighlight(es);
            }
        }
        Changed?.Invoke(device);
    }

    #region Detection

    static Device? DetectInput()
    {
        // Every device's buttons are checked every frame (no short-circuit) so the press tracking stays current.
        Gamepad pad = Gamepad.current;
        bool padUsed = pad != null && GamepadUsed(pad);

        Mouse mouse = Mouse.current;
        bool mouseClicked = mouse != null && AnyPressed(mouse.leftButton, mouse.rightButton);
        bool mouseUsed = mouse != null && (mouseClicked || mouse.delta.ReadValue().sqrMagnitude > MOUSE_MOVE_THRESHOLD_SQR
            || mouse.scroll.ReadValue().sqrMagnitude > 0.01f);

        // Keys only mean "navigating a menu" while a menu is actually up. WASD during a run is movement, and
        // counting it made mouse players' next menu (level-up, game over, main menu) open with a button highlighted.
        Keyboard keys = Keyboard.current;
        bool keyPressed = keys != null && AnyPressed(keys.upArrowKey, keys.downArrowKey, keys.leftArrowKey, keys.rightArrowKey,
            keys.wKey, keys.aKey, keys.sKey, keys.dKey, keys.tabKey, keys.enterKey, keys.numpadEnterKey);

        if (padUsed) return Device.Gamepad;
        if (mouseUsed) return Device.Mouse;
        if (keyPressed && MenuOpen()) return Device.Keyboard;
        return null;
    }

    static readonly Dictionary<ButtonControl, bool> wasDown = new Dictionary<ButtonControl, bool>();

    /// <summary>
    /// True if any of the buttons went down since the last check. Tracked here rather than with wasPressedThisFrame,
    /// which depends on which input update (game or editor) processed the press.
    /// </summary>
    static bool AnyPressed(params ButtonControl[] buttons)
    {
        bool any = false;
        foreach (ButtonControl button in buttons)
        {
            bool down = button.isPressed;
            wasDown.TryGetValue(button, out bool before);
            wasDown[button] = down;
            if (down && !before) any = true;
        }
        return any;
    }

    /// <summary>Not in active gameplay, and something on screen can be navigated to.</summary>
    static bool MenuOpen()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Playing
            && !SettingsMenu.IsOpen)
            return false;
        foreach (Selectable s in Selectable.allSelectablesArray)
            if (Usable(s)) return true;
        return false;
    }

    /// <summary>Real input only: sticks past a deadzone, the d-pad, or a button press (not just "the pad sent something").</summary>
    static bool GamepadUsed(Gamepad pad)
    {
        bool buttons = AnyPressed(pad.buttonSouth, pad.buttonEast, pad.buttonWest, pad.buttonNorth,
            pad.leftShoulder, pad.rightShoulder, pad.startButton, pad.selectButton, pad.leftStickButton, pad.rightStickButton);
        if (buttons) return true;
        if (pad.leftStick.ReadValue().sqrMagnitude > STICK_THRESHOLD * STICK_THRESHOLD) return true;
        if (pad.rightStick.ReadValue().sqrMagnitude > STICK_THRESHOLD * STICK_THRESHOLD) return true;
        if (pad.dpad.ReadValue() != Vector2.zero) return true;
        return pad.leftTrigger.ReadValue() > TRIGGER_THRESHOLD || pad.rightTrigger.ReadValue() > TRIGGER_THRESHOLD;
    }

    #endregion

    #region Mouse

    /// <summary>With the mouse, the selection follows the pointer: the hovered selectable, or nothing.</summary>
    void HoverSelect(EventSystem es)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        // Leave things alone mid-drag (sliders, panning the constellation map).
        if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed) return;

        GameObject selected = es.currentSelectedGameObject;
        if (selected != null && IsTextInput(selected)) return;

        Selectable hovered = SelectableUnderPointer(es, mouse.position.ReadValue());

        // A menu just opened: a button that appeared under a pointer that hasn't moved isn't being "hovered".
        // Keep everything un-highlighted until the mouse actually moves.
        if (waitForMouseMove)
        {
            if (mouse.delta.ReadValue().sqrMagnitude > MOUSE_MOVE_THRESHOLD_SQR)
            {
                waitForMouseMove = false;
                clearedWhileWaiting = null;
            }
            else
            {
                if (selected != null) es.SetSelectedGameObject(null);
                if (hovered != null && hovered.gameObject != clearedWhileWaiting)
                {
                    clearedWhileWaiting = hovered.gameObject;
                    ClearPointerHighlight(es); // undo Unity's own pointer-enter highlight on it
                }
                return;
            }
        }

        if (hovered != null)
        {
            if (selected != hovered.gameObject) es.SetSelectedGameObject(hovered.gameObject);
            remembered = hovered.gameObject;
        }
        else if (selected != null)
        {
            es.SetSelectedGameObject(null);
        }
    }

    Selectable SelectableUnderPointer(EventSystem es, Vector2 screenPosition)
    {
        if (pointerData == null || pointerDataOwner != es)
        {
            pointerData = new PointerEventData(es);
            pointerDataOwner = es; // each scene has its own EventSystem
        }
        pointerData.position = screenPosition;
        raycastResults.Clear();
        es.RaycastAll(pointerData, raycastResults);
        if (raycastResults.Count == 0) return null;
        // Only the top-most thing under the pointer counts (a panel in front blocks what's behind it).
        Selectable selectable = raycastResults[0].gameObject.GetComponentInParent<Selectable>();
        return selectable != null && selectable.IsInteractable() && selectable.navigation.mode != Navigation.Mode.None ? selectable : null;
    }

    void ClearPointerHighlight(EventSystem es)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Selectable hovered = SelectableUnderPointer(es, mouse.position.ReadValue());
        if (hovered == null) return;
        if (pointerData == null) pointerData = new PointerEventData(es);
        ExecuteEvents.Execute(hovered.gameObject, pointerData, ExecuteEvents.pointerExitHandler);
    }

    static bool IsTextInput(GameObject go) =>
        go.GetComponent<TMPro.TMP_InputField>() != null || go.GetComponent<InputField>() != null;

    #endregion

    #region Navigation targets

    /// <summary>Where keyboard/gamepad selection should (re)start: last used, the menu's default, or the top-left button.</summary>
    static GameObject PickTarget()
    {
        if (remembered != null && IsUsable(remembered)) return remembered;
        if (preferred != null && IsUsable(preferred)) return preferred;

        Selectable best = null;
        int bestSort = int.MinValue;
        Vector3 bestPos = default;
        foreach (Selectable s in Selectable.allSelectablesArray)
        {
            if (!Usable(s)) continue;
            int sort = SortOrder(s);
            Vector3 p = s.transform.position;
            bool better = best == null || sort > bestSort
                || (sort == bestSort && (p.y > bestPos.y + 1f || (Mathf.Abs(p.y - bestPos.y) <= 1f && p.x < bestPos.x)));
            if (better) { best = s; bestSort = sort; bestPos = p; }
        }
        return best != null ? best.gameObject : null;
    }

    /// <summary>Active, interactable, navigable, and in the front-most menu (so it can't land behind a pop-up).</summary>
    static bool IsUsable(GameObject go)
    {
        if (go == null || !go.TryGetComponent(out Selectable s) || !Usable(s)) return false;
        int sort = SortOrder(s);
        foreach (Selectable other in Selectable.allSelectablesArray)
            if (Usable(other) && SortOrder(other) > sort) return false;
        return true;
    }

    static bool Usable(Selectable s) =>
        s != null && s.isActiveAndEnabled && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None;

    static int SortOrder(Selectable s)
    {
        Canvas canvas = s.GetComponentInParent<Canvas>();
        return canvas != null ? canvas.rootCanvas.sortingOrder : 0;
    }

    #endregion
}
