using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ClassSelectMenu : MonoBehaviour
{
    /// <summary>One class button. Locked classes show as a dark silhouette with their unlock requirement underneath.</summary>
    [Serializable]
    public class ClassSlot
    {
        [Tooltip("ClassSO.className.")]
        public string className;
        public Button button;
        [Tooltip("Portrait image; darkened while locked.")]
        public Image portrait;
        [Tooltip("Shows the requirement and progress while locked; hidden once unlocked.")]
        public TextMeshProUGUI requirementLabel;
    }

    static readonly Color LockedTint = new Color(0.08f, 0.06f, 0.05f, 0.85f);

    [Tooltip("Scene loaded directly if there is no level select.")]
    [SerializeField] string playSceneName = "VS";
    [Tooltip("If set, the Start button opens the level select instead of loading a scene.")]
    [SerializeField] LevelSelectMenu levelSelect;
    [Tooltip("Optional label showing which class is picked.")]
    [SerializeField] TextMeshProUGUI selectedClassText;
    [Tooltip("Class buttons, filled in by Tools/CODENAME/Build Unlock System.")]
    [SerializeField] ClassSlot[] classSlots = Array.Empty<ClassSlot>();

    bool classSelected;
    GameObject lastHighlighted;

    void OnEnable()
    {
        Refresh();
    }

    void Update()
    {
        // When a gamepad moves onto a locked class, say what unlocks it.
        GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (current == lastHighlighted) return;
        lastHighlighted = current;
        ClassSlot slot = SlotFor(current);
        if (slot != null && !Unlocks.IsClassUnlocked(slot.className)) ShowLockedMessage(slot.className);
    }

    /// <summary>Updates the locked/unlocked look of every class button.</summary>
    public void Refresh()
    {
        foreach (ClassSlot slot in classSlots)
        {
            if (slot == null) continue;
            bool unlocked = Unlocks.IsClassUnlocked(slot.className);
            if (slot.portrait != null) slot.portrait.color = unlocked ? Color.white : LockedTint;
            if (slot.requirementLabel != null)
            {
                slot.requirementLabel.gameObject.SetActive(!unlocked);
                if (!unlocked)
                    slot.requirementLabel.text = "<b>LOCKED</b>\n<size=85%>" + Unlocks.ClassRequirementText(slot.className) + "</size>";
            }
        }
    }

    /// <summary>Called by the class buttons with the ClassSO.className to play.</summary>
    public void SelectClass(string className)
    {
        if (!Unlocks.IsClassUnlocked(className))
        {
            ShowLockedMessage(className);
            return;
        }

        GameManager.Instance.SelectClass(className);
        classSelected = true;
        if (selectedClassText != null) selectedClassText.text = $"Selected: {className}";
    }

    public void LoadPlayScene()
    {
        if (!classSelected)
        {
            if (selectedClassText != null) selectedClassText.text = "Pick a class first!";
            Debug.Log("Select a class first.");
            return;
        }

        if (levelSelect != null) levelSelect.Open();
        else GameManager.Instance.LoadScene(playSceneName);
    }

    void ShowLockedMessage(string className)
    {
        if (selectedClassText == null) return;
        var entry = Unlocks.ClassEntry(className);
        string requirement = entry != null ? entry.requirement.Describe() : "";
        selectedClassText.text = $"{className} is locked: {requirement}";
    }

    ClassSlot SlotFor(GameObject go)
    {
        if (go == null) return null;
        foreach (ClassSlot slot in classSlots)
            if (slot != null && slot.button != null && slot.button.gameObject == go) return slot;
        return null;
    }
}
