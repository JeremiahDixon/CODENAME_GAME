using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Points <see cref="InputBindings"/> at the game's input actions, so the keybinds menu works in the
/// main menu too (before any player exists). Lives at Resources/InputBindingsConfig.
/// </summary>
[CreateAssetMenu(fileName = "InputBindingsConfig", menuName = "Scriptable Objects/Input Bindings Config")]
public class InputBindingsConfig : ScriptableObject
{
    public InputActionAsset actions;
}
