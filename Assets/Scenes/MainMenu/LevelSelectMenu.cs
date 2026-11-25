using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Level select panel shown after picking a class. Each button calls PlayLevel(index).
/// Button labels are filled in from the level list, with a mark on levels whose boss has been beaten.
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

    [SerializeField] LevelEntry[] levels;
    [Tooltip("Panel to return to with the Back button.")]
    [SerializeField] GameObject classSelectPanel;
    [SerializeField] GameObject backButton;

    void OnEnable()
    {
        RefreshLabels();
    }

    void Update()
    {
        // Keep gamepad navigation alive if the selection gets cleared (e.g. by a mouse click elsewhere).
        if (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame && EventSystem.current != null
            && EventSystem.current.currentSelectedGameObject == null)
        {
            SelectFirst();
        }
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
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Called by the level buttons.</summary>
    public void PlayLevel(int index)
    {
        if (index < 0 || index >= levels.Length)
        {
            Debug.LogError($"No level at index {index}.", this);
            return;
        }
        GameManager.Instance.LoadScene(levels[index].sceneName);
    }

    void RefreshLabels()
    {
        if (levels == null) return;
        foreach (LevelEntry level in levels)
        {
            if (level.button == null) continue;
            var label = level.button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null) continue;

            string cleared = GameManager.IsLevelCleared(level.sceneName) ? "  <color=#FFD54A>[CLEARED]</color>" : "";
            label.text = $"<b>{level.displayName}</b>{cleared}\n<size=70%>{level.description}</size>";
        }
    }

    void SelectFirst()
    {
        if (EventSystem.current == null || levels == null || levels.Length == 0 || levels[0].button == null) return;
        EventSystem.current.SetSelectedGameObject(levels[0].button.gameObject);
    }
}
