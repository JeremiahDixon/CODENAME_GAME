using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Level select panel shown after picking a class. Each button calls PlayLevel(index).
/// Button labels are filled in from the level list, with a mark on levels whose boss has been beaten.
/// Locked levels (see Resources/UnlockConfig) are greyed out and show what unlocks them.
/// </summary>
public class LevelSelectMenu : MonoBehaviour
{
    [Serializable]
    public class LevelEntry
    {
        public string displayName;
        [Tooltip("Scene to load. Must be in the build settings.")]
        public string sceneName;
        [TextArea] public string description;
        [Tooltip("Button for this level. Its child TextMeshProUGUI gets the name and description.")]
        public Button button;
    }

    // With the pixel button sprite (Tools/CODENAME/Build Pixel UI) these multiply the sprite: white shows it as drawn.
    static readonly Color UnlockedColor = Color.white;
    static readonly Color LockedColor = new Color(0.55f, 0.55f, 0.62f, 1f);
    static readonly Color LegacyUnlockedColor = new Color(0.35f, 0.22f, 0.14f, 0.9f);
    static readonly Color LegacyLockedColor = new Color(0.18f, 0.16f, 0.15f, 0.9f);

    [SerializeField] LevelEntry[] levels;
    [Tooltip("Panel to return to with the Back button.")]
    [SerializeField] GameObject classSelectPanel;
    [SerializeField] GameObject backButton;

    int openedFrame;

    void OnEnable()
    {
        openedFrame = Time.frameCount;
        RefreshLabels();
    }

    void Update()
    {
        // Esc / gamepad B: back to the class select (not on the frame we opened, or a held press would bounce).
        if (Time.frameCount == openedFrame) return;
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back) Back();
    }

    public void Open()
    {
        if (classSelectPanel != null) classSelectPanel.SetActive(false);
        gameObject.SetActive(true);
        SelectFirst();
    }

    public void Back()
    {
        gameObject.SetActive(false);
        if (classSelectPanel != null) classSelectPanel.SetActive(true);
        UIInputMode.Focus(null); // UIInputMode picks the class screen's first button if the player is navigating
    }

    /// <summary>Called by the level buttons.</summary>
    public void PlayLevel(int index)
    {
        if (index < 0 || index >= levels.Length)
        {
            Debug.LogError($"No level at index {index}.", this);
            return;
        }
        if (!Unlocks.IsLevelUnlocked(levels[index].sceneName)) return; // The label already says what's needed.

        // Pick a candle / item for the run first. This panel hides meanwhile so navigation can't reach it.
        LevelEntry level = levels[index];
        GameObject button = level.button != null ? level.button.gameObject : null;
        gameObject.SetActive(false);
        PreparationPanel.Open(level.sceneName, level.displayName, button, () => gameObject.SetActive(true));
    }

    void RefreshLabels()
    {
        if (levels == null) return;
        foreach (LevelEntry level in levels)
        {
            if (level.button == null) continue;
            var label = level.button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null) continue;

            bool unlocked = Unlocks.IsLevelUnlocked(level.sceneName);
            if (level.button.targetGraphic != null)
            {
                bool pixelStyle = level.button.transition == Selectable.Transition.SpriteSwap;
                level.button.targetGraphic.color = pixelStyle
                    ? (unlocked ? UnlockedColor : LockedColor)
                    : (unlocked ? LegacyUnlockedColor : LegacyLockedColor);
            }

            if (unlocked)
            {
                string cleared = GameManager.IsLevelCleared(level.sceneName) ? "  <color=#FFD54A>[CLEARED]</color>" : "";
                label.text = $"<b>{level.displayName}</b>{cleared}\n<size=70%>{level.description}</size>";
            }
            else
            {
                string requirement = Unlocks.LevelRequirementText(level.sceneName).Replace("\n", "  -  ");
                label.text = $"<color=#9A9A9A><b>{level.displayName}</b>  [LOCKED]</color>\n<size=70%><color=#FFB36B>{requirement}</color></size>";
            }
        }
    }

    void SelectFirst()
    {
        if (levels == null || levels.Length == 0 || levels[0].button == null) return;
        UIInputMode.Focus(levels[0].button.gameObject);
    }
}
