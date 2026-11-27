using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Level-up menu: offers random powerups and applies the chosen one.
/// Tracks each powerup's level for the current run. Option buttons call PowerupSelected(1..n).
/// Constellation stars can add an extra option slot (cloned from the last one at runtime),
/// Reroll charges (new offers) and Banish charges (remove a powerup from this run's pool);
/// the Reroll/Banish buttons are built in code next to the scroll.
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
    const int BASE_CHOICES = 3;
    const int MAX_CHOICES = 5;
    static readonly Color BanishTint = new Color(1f, 0.45f, 0.45f);
    static readonly Color ActionButtonColor = new Color(0.35f, 0.22f, 0.14f, 0.95f);
    static readonly Color BanishActiveColor = new Color(0.55f, 0.12f, 0.12f, 0.95f);

    readonly Dictionary<PowerupSO, int> levels = new Dictionary<PowerupSO, int>();
    readonly List<PowerupSO> available = new List<PowerupSO>();
    /// <summary>Aligned with optionSlots; null where a slot has nothing to offer.</summary>
    readonly List<PowerupSO> offered = new List<PowerupSO>();
    readonly List<GameObject> slots = new List<GameObject>();
    int pendingLevelUps;
    bool isOpen;

    int rerollsLeft;
    int banishesLeft;
    bool banishing;
    Button rerollButton, banishButton;
    TextMeshProUGUI rerollLabel, banishLabel;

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
        foreach (GameObject slot in optionSlots)
            if (slot != null) slots.Add(slot);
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

        if (player != null)
        {
            rerollsLeft = Mathf.RoundToInt(player.Stats.Get(StatType.Rerolls));
            banishesLeft = Mathf.RoundToInt(player.Stats.Get(StatType.Banishes));
            int choices = Mathf.Clamp(BASE_CHOICES + Mathf.RoundToInt(player.Stats.Get(StatType.PowerupChoices)), 1, MAX_CHOICES);
            AddExtraSlots(choices);
            if (rerollsLeft > 0 || banishesLeft > 0) BuildActionButtons();

            foreach (PowerupSO starting in Constellation.StartingPowerups(player.Class)) GrantStartingPowerup(starting, player);
        }
    }

    /// <summary>Gives level 1 of a constellation starting powerup, counted as a normal pick.</summary>
    void GrantStartingPowerup(PowerupSO powerup, IPlayer player)
    {
        if (powerup.MaxLevel == 0 || !powerup.IsAvailableFor(player.Class)) return;
        if (levels.TryGetValue(powerup, out int level))
        {
            if (level == 0) Apply(powerup);
        }
        else
        {
            // Not offered in this level: still honour the star, it just can't be levelled further.
            powerup.ApplyLevel(0, player);
        }
    }

    void OnLevelUp(int newLevel)
    {
        if (DevCheats.SkipPowerups) return;
        if (DevCheats.AutoPickPowerups)
        {
            // Separate from `offered` so an already-open menu keeps its options.
            if (available.Count > 0) Apply(available[Random.Range(0, available.Count)]);
            return;
        }

        pendingLevelUps++;
        if (!isOpen) TryOpen();
    }

    #region Dev tools

    /// <summary>Every powerup this class can get in this level, maxed or not.</summary>
    public IEnumerable<PowerupSO> DevPowerups => levels.Keys;

    public int GetLevel(PowerupSO powerup) => levels.TryGetValue(powerup, out int level) ? level : 0;

    /// <summary>Applies the next level of <paramref name="powerup"/> without a level-up. False if maxed.</summary>
    public bool DevGrant(PowerupSO powerup)
    {
        if (!available.Contains(powerup)) return false;
        Apply(powerup);
        return true;
    }

    #endregion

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
        banishing = false;
        GameManager.Instance.BeginPowerupSelection();
        SetHudVisible(false);
        SetMenuVisible(true);

        PickRandomOffers(avoidCurrent: false);
        ShowOffers();

        // Keyboard/gamepad players start on the first option; mouse players just hover.
        UIInputMode.Focus(slots.Count > 0 && slots[0].activeSelf ? slots[0] : _powerupMenuFirst);
    }

    void PickRandomOffers(bool avoidCurrent)
    {
        var candidates = new List<PowerupSO>(available);
        // A reroll should show something new when the pool is big enough.
        if (avoidCurrent && candidates.Count - CountOffered() >= slots.Count)
            candidates.RemoveAll(p => offered.Contains(p));

        offered.Clear();
        for (int i = 0; i < slots.Count; i++)
        {
            if (candidates.Count == 0) { offered.Add(null); continue; }
            int index = Random.Range(0, candidates.Count);
            offered.Add(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    int CountOffered()
    {
        int count = 0;
        foreach (PowerupSO p in offered) if (p != null) count++;
        return count;
    }

    void ShowOffers()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            GameObject slot = slots[i];
            PowerupSO powerup = i < offered.Count ? offered[i] : null;
            slot.SetActive(powerup != null);
            if (powerup == null) continue;

            int level = levels[powerup];
            var image = slot.GetComponent<Image>();
            image.sprite = powerup.sprite;
            image.color = banishing ? BanishTint : Color.white;
            slot.GetComponentInChildren<TextMeshProUGUI>(true).text =
                $"{powerup.powerupName} : {powerup.levels[level].description} : {level} out of {powerup.MaxLevel}";
        }
        RefreshActionButtons();
    }

    /// <summary>Called by the option buttons with 1, 2, 3...</summary>
    public void PowerupSelected(int option)
    {
        int index = option - 1;
        if (!isOpen || index < 0 || index >= offered.Count || offered[index] == null) return;

        if (banishing)
        {
            Banish(index);
            return;
        }

        Apply(offered[index]);

        Close();
        TryOpen(); // Another level-up may have happened while the menu was open.
    }

    void Apply(PowerupSO powerup)
    {
        int level = levels[powerup];
        powerup.ApplyLevel(level, GameManager.Instance.Player);
        levels[powerup] = level + 1;
        if (levels[powerup] >= powerup.MaxLevel) available.Remove(powerup);
    }

    #region Reroll & banish

    public void Reroll()
    {
        if (!isOpen || rerollsLeft <= 0) return;
        rerollsLeft--;
        banishing = false;
        PickRandomOffers(avoidCurrent: true);
        ShowOffers();
    }

    public void ToggleBanish()
    {
        if (!isOpen || banishesLeft <= 0) return;
        banishing = !banishing;
        ShowOffers();
    }

    /// <summary>Removes the powerup in <paramref name="index"/> from this run's pool and refills that slot.</summary>
    void Banish(int index)
    {
        PowerupSO banished = offered[index];
        available.Remove(banished);
        banishesLeft--;
        banishing = false;

        var candidates = available.FindAll(p => !offered.Contains(p));
        offered[index] = candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : null;
        ShowOffers();

        if (CountOffered() == 0)
        {
            // Banished the last thing on offer: nothing left to pick this time.
            Close();
            TryOpen();
        }
    }

    void BuildActionButtons()
    {
        Transform scroll = slots.Count > 0 ? slots[0].transform.parent : transform;
        TMP_FontAsset font = slots.Count > 0 ? slots[0].GetComponentInChildren<TextMeshProUGUI>(true)?.font : null;

        rerollButton = NewActionButton("RerollButton", scroll, font, new Vector2(40f, 60f), Reroll, out rerollLabel);
        banishButton = NewActionButton("BanishButton", scroll, font, new Vector2(40f, -60f), ToggleBanish, out banishLabel);
    }

    static Button NewActionButton(string name, Transform parent, TMP_FontAsset font, Vector2 offset, UnityAction onClick, out TextMeshProUGUI label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(300f, 90f);
        go.GetComponent<Image>().color = ActionButtonColor;
        var button = go.GetComponent<Button>();
        button.onClick.AddListener(onClick);

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.layer = go.layer;
        var textRt = (RectTransform)textGo.transform;
        textRt.SetParent(rt, false);
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = textRt.offsetMax = Vector2.zero;
        label = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.fontSize = 34;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.95f, 0.85f);
        PixelUI.Style(button, PixelUI.Skin.Blue, rt.sizeDelta.y, 32f); // the game's shared pixel button, if built
        return button;
    }

    bool banishSkinRed;

    void RefreshActionButtons()
    {
        if (rerollButton != null)
        {
            rerollButton.gameObject.SetActive(isOpen && rerollsLeft > 0);
            rerollLabel.text = $"Reroll ({rerollsLeft})";
        }
        if (banishButton != null)
        {
            banishButton.gameObject.SetActive(isOpen && banishesLeft > 0);
            banishLabel.text = banishing ? "Pick one to banish" : $"Banish ({banishesLeft})";
            if (banishButton.transition == Selectable.Transition.SpriteSwap)
            {
                // Pixel style: the red skin shows banish mode is armed.
                if (banishSkinRed != banishing)
                {
                    banishSkinRed = banishing;
                    PixelUI.Style(banishButton, banishing ? PixelUI.Skin.Red : PixelUI.Skin.Blue, 90f, 32f);
                }
            }
            else banishButton.targetGraphic.color = banishing ? BanishActiveColor : ActionButtonColor;
        }
    }

    #endregion

    /// <summary>Clones the last option slot until there are <paramref name="count"/>, then spaces them evenly.</summary>
    void AddExtraSlots(int count)
    {
        if (slots.Count == 0 || count <= slots.Count) return;

        var firstRect = (RectTransform)slots[0].transform;
        var lastRect = (RectTransform)slots[slots.Count - 1].transform;
        float top = firstRect.anchoredPosition.y;
        float bottom = lastRect.anchoredPosition.y;

        while (slots.Count < count)
        {
            GameObject template = slots[slots.Count - 1];
            GameObject clone = Instantiate(template, template.transform.parent);
            clone.name = $"Option{slots.Count + 1}";
            var button = clone.GetComponent<Button>();
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
            int option = slots.Count + 1;
            button.onClick.AddListener(() => PowerupSelected(option));
            slots.Add(clone);
        }

        // Tighter spacing: shrink the descriptions so long ones don't run into the next option.
        float textScale = (float)BASE_CHOICES / slots.Count + 0.1f;
        for (int i = 0; i < slots.Count; i++)
        {
            var rt = (RectTransform)slots[i].transform;
            float t = slots.Count == 1 ? 0f : i / (float)(slots.Count - 1);
            rt.anchoredPosition = new Vector2(firstRect.anchoredPosition.x, Mathf.Lerp(top, bottom, t));

            var text = slots[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (text == null) continue;
            if (text.enableAutoSizing) text.fontSizeMax *= textScale;
            else text.fontSize *= textScale;
        }
    }

    void Close()
    {
        isOpen = false;
        banishing = false;
        SetMenuVisible(false);
        SetHudVisible(true);
        UIInputMode.Focus(null);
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
        if (visible) RefreshActionButtons();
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
