using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Level-up menu: offers up to three random powerups and applies the chosen one.
/// Tracks each powerup's level for the current run. Option buttons call PowerupSelected(1..3).
/// </summary>
public class PowerupMenu : MonoBehaviour
{
    [Tooltip("Powerups that can be offered in this level.")]
    [SerializeField] PowerupSO[] powerups;
    [Tooltip("The option buttons, in order. Each needs an Image and a TextMeshProUGUI child.")]
    [SerializeField] GameObject[] optionSlots;
    [Tooltip("Option selected when the menu opens with a gamepad connected.")]
    [SerializeField] GameObject _powerupMenuFirst;

    static readonly string[] LEGACY_OPTION_NAMES = { "Option1", "Option2", "Option3" };

    readonly Dictionary<PowerupSO, int> levels = new Dictionary<PowerupSO, int>();
    readonly List<PowerupSO> available = new List<PowerupSO>();
    readonly List<PowerupSO> offered = new List<PowerupSO>();
    int pendingLevelUps;
    bool isOpen;

    void Awake()
    {
        if (optionSlots == null || optionSlots.Length == 0)
        {
            optionSlots = new GameObject[LEGACY_OPTION_NAMES.Length];
            for (int i = 0; i < LEGACY_OPTION_NAMES.Length; i++)
            {
                Transform slot = FindDeep(transform, LEGACY_OPTION_NAMES[i]);
                optionSlots[i] = slot != null ? slot.gameObject : null;
            }
            Debug.LogWarning("PowerupMenu.optionSlots is not assigned; found the options by name. Assign them in the inspector.", this);
        }
    }

    void OnEnable()
    {
        GameEvents.LevelUp += OnLevelUp;
    }

    void OnDisable()
    {
        GameEvents.LevelUp -= OnLevelUp;
    }

    void Start()
    {
        IPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        ClassSO playerClass = player?.Class;

        foreach (PowerupSO powerup in powerups)
        {
            if (powerup != null && powerup.MaxLevel > 0 && powerup.IsAvailableFor(playerClass))
            {
                available.Add(powerup);
                levels[powerup] = 0;
            }
        }
    }

    void OnLevelUp(int newLevel)
    {
        pendingLevelUps++;
        if (!isOpen) TryOpen();
    }

    void TryOpen()
    {
        if (pendingLevelUps == 0) return;
        if (available.Count == 0)
        {
            pendingLevelUps = 0; // Everything is maxed out.
            return;
        }

        pendingLevelUps--;
        isOpen = true;
        GameManager.Instance.BeginPowerupSelection();
        SetHudVisible(false);
        SetMenuVisible(true);

        PickRandomOffers(optionSlots.Length);
        for (int i = 0; i < optionSlots.Length; i++)
        {
            GameObject slot = optionSlots[i];
            if (slot == null) continue;

            bool hasOffer = i < offered.Count;
            slot.SetActive(hasOffer);
            if (!hasOffer) continue;

            PowerupSO powerup = offered[i];
            int level = levels[powerup];
            slot.GetComponent<Image>().sprite = powerup.sprite;
            slot.GetComponentInChildren<TextMeshProUGUI>().text =
                $"{powerup.powerupName} : {powerup.levels[level].description} : {level} out of {powerup.MaxLevel}";
        }

        if (Gamepad.current != null)
        {
            EventSystem.current.SetSelectedGameObject(_powerupMenuFirst);
        }
    }

    void PickRandomOffers(int count)
    {
        offered.Clear();
        var candidates = new List<PowerupSO>(available);
        while (offered.Count < count && candidates.Count > 0)
        {
            int index = Random.Range(0, candidates.Count);
            offered.Add(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    /// <summary>Called by the option buttons with 1, 2 or 3.</summary>
    public void PowerupSelected(int option)
    {
        int index = option - 1;
        if (!isOpen || index < 0 || index >= offered.Count) return;

        PowerupSO powerup = offered[index];
        int level = levels[powerup];
        powerup.ApplyLevel(level, GameManager.Instance.Player);
        levels[powerup] = level + 1;
        if (levels[powerup] >= powerup.MaxLevel) available.Remove(powerup);

        Close();
        TryOpen(); // Another level-up may have happened while the menu was open.
    }

    void Close()
    {
        isOpen = false;
        SetMenuVisible(false);
        SetHudVisible(true);
        EventSystem.current.SetSelectedGameObject(null);
        GameManager.Instance.EndPowerupSelection();
    }

    void SetMenuVisible(bool visible)
    {
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(visible);
            foreach (Transform grandchild in child)
            {
                grandchild.gameObject.SetActive(visible);
            }
        }
    }

    static void SetHudVisible(bool visible)
    {
        var context = GameplayContext.Current;
        if (context != null && context.HudRoot != null) context.HudRoot.SetActive(visible);
    }

    static Transform FindDeep(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName) return child;
            Transform found = FindDeep(child, childName);
            if (found != null) return found;
        }
        return null;
    }
}
