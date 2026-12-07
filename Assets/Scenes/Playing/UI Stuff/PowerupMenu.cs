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
///
/// Slots: weapons and passives each have 4 slots (+ the WeaponSlots / PassiveSlots stats). Once a
/// category is full only powerups already owned are offered from it. Powerups granted by
/// Constellation stars (and their evolutions) are free: they don't take up a slot.
/// Evolutions: a maxed weapon plus its recipe passive (see PowerupSO.evolvesFrom / requires) puts the
/// evolution in the first option, framed in gold; it replaces the weapon in its slot. Class Ascensions
/// need a maxed passive and take no slot. When nothing else is left, fallback rewards are offered.
/// The pool is the scene's list plus Resources/PowerupCatalog.
///
/// Constellation stars can add an extra option slot (cloned from the last one at runtime),
/// Reroll charges (new offers) and Banish charges (remove a powerup from this run's pool);
/// the Reroll/Banish buttons are built in code next to the scroll.
/// </summary>
public class PowerupMenu : MonoBehaviour
{
    [Tooltip("Powerups that can be offered in this level (Resources/PowerupCatalog adds the rest).")]
    [SerializeField] PowerupSO[] powerups;
    [Tooltip("The option buttons, in order. Each needs an Image and a TextMeshProUGUI child.")]
    [SerializeField] GameObject[] optionSlots;
    [Tooltip("Option selected when the menu opens with a gamepad connected.")]
    [SerializeField] GameObject _powerupMenuFirst;

    static readonly string[] LEGACY_OPTION_NAMES = { "Option1", "Option2", "Option3" };
    const int BASE_CHOICES = 3;
    const int MAX_CHOICES = 5;
    public const int BASE_WEAPON_SLOTS = 4;
    public const int BASE_PASSIVE_SLOTS = 4;
    const string GOLD_HEX = "#FFD54A";
    static readonly Color BanishTint = new Color(1f, 0.45f, 0.45f);
    static readonly Color EvolutionGlow = new Color(1f, 0.82f, 0.25f, 1f);
    static readonly Color ActionButtonColor = new Color(0.35f, 0.22f, 0.14f, 0.95f);
    static readonly Color BanishActiveColor = new Color(0.55f, 0.12f, 0.12f, 0.95f);

    readonly Dictionary<PowerupSO, int> levels = new Dictionary<PowerupSO, int>();
    readonly List<PowerupSO> available = new List<PowerupSO>();
    readonly List<PowerupSO> evolutions = new List<PowerupSO>();
    readonly HashSet<PowerupSO> evolutionsTaken = new HashSet<PowerupSO>();
    readonly List<PowerupSO> fallbacks = new List<PowerupSO>();
    readonly List<PowerupSO> ownedWeapons = new List<PowerupSO>();
    readonly List<PowerupSO> ownedPassives = new List<PowerupSO>();
    readonly List<PowerupSO> ascensions = new List<PowerupSO>();
    /// <summary>Granted by Constellation stars; owned for the run but not counted against slots.</summary>
    readonly HashSet<PowerupSO> freeOwned = new HashSet<PowerupSO>();
    /// <summary>Aligned with optionSlots; null where a slot has nothing to offer.</summary>
    readonly List<PowerupSO> offered = new List<PowerupSO>();
    readonly List<GameObject> slots = new List<GameObject>();
    int pendingLevelUps;
    bool isOpen;
    IPlayer player;

    int rerollsLeft;
    int banishesLeft;
    bool banishing;
    Button rerollButton, banishButton;
    TextMeshProUGUI rerollLabel, banishLabel;

    /// <summary>Raised whenever a weapon, passive or evolution is gained or levelled.</summary>
    public event System.Action BuildChanged;

    /// <summary>Weapons in slot order (an evolution sits in the slot of the weapon it replaced).</summary>
    public IReadOnlyList<PowerupSO> OwnedWeapons => ownedWeapons;
    public IReadOnlyList<PowerupSO> OwnedPassives => ownedPassives;
    /// <summary>Class Ascensions taken this run (no slot).</summary>
    public IReadOnlyList<PowerupSO> Ascensions => ascensions;
    public int WeaponSlots => BASE_WEAPON_SLOTS + Mathf.Max(0, Mathf.RoundToInt(player != null ? player.Stats.Get(StatType.WeaponSlots) : 0f));
    public int PassiveSlots => BASE_PASSIVE_SLOTS + Mathf.Max(0, Mathf.RoundToInt(player != null ? player.Stats.Get(StatType.PassiveSlots) : 0f));
    public bool IsEvolutionTaken(PowerupSO evolution) => evolutionsTaken.Contains(evolution);
    /// <summary>True for a Constellation-granted powerup (or its evolution), which takes no slot.</summary>
    public bool IsFree(PowerupSO powerup) => powerup != null && freeOwned.Contains(powerup);
    public int FreeWeaponCount => ownedWeapons.FindAll(IsFree).Count;
    public int FreePassiveCount => ownedPassives.FindAll(IsFree).Count;
    /// <summary>Slots used by run picks (free Constellation powerups excluded).</summary>
    public int UsedWeaponSlots => ownedWeapons.Count - FreeWeaponCount;
    public int UsedPassiveSlots => ownedPassives.Count - FreePassiveCount;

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
        player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        ClassSO playerClass = player?.Class;
        PowerupCatalogSO catalog = PowerupCatalogSO.Load();

        var pool = new List<PowerupSO>();
        if (powerups != null) pool.AddRange(powerups);
        if (catalog != null) pool.AddRange(catalog.pool);
        foreach (PowerupSO powerup in pool)
        {
            if (powerup == null || levels.ContainsKey(powerup)) continue;
            if (powerup.IsEvolution || powerup.IsFallback) continue; // never offered at random
            if (powerup.MaxLevel > 0 && powerup.IsAvailableFor(playerClass))
            {
                available.Add(powerup);
                levels[powerup] = 0;
            }
        }
        if (catalog != null)
        {
            foreach (PowerupSO evolution in catalog.evolutions)
                if (evolution != null && evolution.MaxLevel > 0 && evolution.IsAvailableFor(playerClass)) evolutions.Add(evolution);
            foreach (PowerupSO fallback in catalog.fallbacks)
                if (fallback != null && fallback.MaxLevel > 0) fallbacks.Add(fallback);
        }
        else Debug.LogWarning("PowerupMenu: no Resources/PowerupCatalog; evolutions and fallback rewards are off. Run Tools/CODENAME/Build Evolutions.", this);

        if (player != null)
        {
            rerollsLeft = Mathf.RoundToInt(player.Stats.Get(StatType.Rerolls));
            banishesLeft = Mathf.RoundToInt(player.Stats.Get(StatType.Banishes));
            int choices = Mathf.Clamp(BASE_CHOICES + Mathf.RoundToInt(player.Stats.Get(StatType.PowerupChoices)), 1, MAX_CHOICES);
            AddExtraSlots(choices);
            if (rerollsLeft > 0 || banishesLeft > 0) BuildActionButtons();

            foreach (PowerupSO starting in Constellation.StartingPowerups(player.Class)) GrantStartingPowerup(starting, player);
            PowerupSlotsHud.Create(this);
        }
    }

    /// <summary>Gives level 1 of a constellation starting powerup. It can be levelled like a normal pick but takes no slot.</summary>
    void GrantStartingPowerup(PowerupSO powerup, IPlayer player)
    {
        if (powerup.MaxLevel == 0 || !powerup.IsAvailableFor(player.Class)) return;
        if (levels.TryGetValue(powerup, out int level))
        {
            if (level == 0 && available.Contains(powerup))
            {
                freeOwned.Add(powerup);
                Apply(powerup);
            }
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
            List<PowerupSO> picks = BuildOffers(BASE_CHOICES, null);
            picks.RemoveAll(p => p == null);
            if (picks.Count > 0) Apply(picks[0].IsEvolution ? picks[0] : picks[Random.Range(0, picks.Count)]);
            return;
        }

        pendingLevelUps++;
        if (!isOpen) TryOpen();
    }

    #region Slots & evolutions

    public int GetLevel(PowerupSO powerup) => levels.TryGetValue(powerup, out int level) ? level : 0;

    bool Owns(PowerupSO powerup) => GetLevel(powerup) > 0;

    bool HasFreeSlot(PowerupSO powerup)
    {
        if (powerup.IsWeapon) return UsedWeaponSlots < WeaponSlots;
        if (powerup.IsPassive) return UsedPassiveSlots < PassiveSlots;
        return true;
    }

    /// <summary>Not maxed or banished, and either owned or there's a free slot for it.</summary>
    bool CanOffer(PowerupSO powerup) => available.Contains(powerup) && (Owns(powerup) || HasFreeSlot(powerup));

    /// <summary>Evolutions whose recipe is complete and that haven't been taken.</summary>
    List<PowerupSO> ReadyEvolutions()
    {
        var ready = new List<PowerupSO>();
        foreach (PowerupSO evolution in evolutions)
        {
            if (evolutionsTaken.Contains(evolution)) continue;
            if (evolution.evolvesFrom != null)
            {
                if (!ownedWeapons.Contains(evolution.evolvesFrom) || GetLevel(evolution.evolvesFrom) < evolution.evolvesFrom.MaxLevel) continue;
            }
            if (evolution.requires != null)
            {
                int needed = evolution.requiresMaxedPassive ? evolution.requires.MaxLevel : 1;
                if (GetLevel(evolution.requires) < needed) continue;
            }
            ready.Add(evolution);
        }
        return ready;
    }

    /// <summary>
    /// Ready evolutions first, then random offerable powerups, then fallback rewards for any empty
    /// options. <paramref name="avoid"/> (a reroll's previous offers) is skipped when the pool allows.
    /// </summary>
    List<PowerupSO> BuildOffers(int count, List<PowerupSO> avoid)
    {
        var result = new List<PowerupSO>();
        foreach (PowerupSO evolution in ReadyEvolutions())
            if (result.Count < count) result.Add(evolution);

        var candidates = available.FindAll(CanOffer);
        if (avoid != null)
        {
            var fresh = candidates.FindAll(p => !avoid.Contains(p));
            if (fresh.Count >= count - result.Count) candidates = fresh;
        }
        while (result.Count < count && candidates.Count > 0)
        {
            int index = Random.Range(0, candidates.Count);
            result.Add(candidates[index]);
            candidates.RemoveAt(index);
        }

        var spare = new List<PowerupSO>(fallbacks);
        while (result.Count < count && spare.Count > 0)
        {
            int index = Random.Range(0, spare.Count);
            result.Add(spare[index]);
            spare.RemoveAt(index);
        }
        while (result.Count < count) result.Add(null);
        return result;
    }

    bool HasAnythingToOffer() => fallbacks.Count > 0 || ReadyEvolutions().Count > 0 || available.Exists(CanOffer);

    /// <summary>Short recipe hint for an offer, e.g. "Evolves Hammer Spin".</summary>
    string RecipeHint(PowerupSO powerup)
    {
        foreach (PowerupSO evolution in evolutions)
        {
            if (evolutionsTaken.Contains(evolution)) continue;
            if (powerup.IsWeapon && evolution.evolvesFrom == powerup && evolution.requires != null)
                return Owns(evolution.requires)
                    ? $"<color={GOLD_HEX}>Max it to evolve into {evolution.powerupName}!</color>"
                    : $"<color={GOLD_HEX}>Evolves with {evolution.requires.powerupName}</color>";
            if (powerup.IsPassive && evolution.requires == powerup)
            {
                if (evolution.evolvesFrom != null && ownedWeapons.Contains(evolution.evolvesFrom))
                    return $"<color={GOLD_HEX}>Evolves {evolution.evolvesFrom.powerupName}</color>";
                if (evolution.IsAscension)
                    return $"<color={GOLD_HEX}>At max: Class Ascension ({evolution.powerupName})</color>";
            }
        }
        return null;
    }

    #endregion

    #region Dev tools

    /// <summary>Every powerup this class can get in this level, maxed or not.</summary>
    public IEnumerable<PowerupSO> DevPowerups => levels.Keys;

    /// <summary>Every evolution recipe this class can complete.</summary>
    public IEnumerable<PowerupSO> DevEvolutions => evolutions;

    /// <summary>Applies the next level of <paramref name="powerup"/> without a level-up. False if maxed or no slot is free.</summary>
    public bool DevGrant(PowerupSO powerup)
    {
        if (!CanOffer(powerup)) return false;
        Apply(powerup);
        return true;
    }

    /// <summary>Completes the recipe (ignoring slot limits) and takes the evolution.</summary>
    public bool DevEvolve(PowerupSO evolution)
    {
        if (evolution == null || evolutionsTaken.Contains(evolution)) return false;
        if (evolution.evolvesFrom != null && levels.ContainsKey(evolution.evolvesFrom))
            while (available.Contains(evolution.evolvesFrom)) Apply(evolution.evolvesFrom);
        if (evolution.requires != null && levels.ContainsKey(evolution.requires))
        {
            int needed = evolution.requiresMaxedPassive ? evolution.requires.MaxLevel : 1;
            while (GetLevel(evolution.requires) < needed && available.Contains(evolution.requires)) Apply(evolution.requires);
        }
        if (!ReadyEvolutions().Contains(evolution)) return false;
        Apply(evolution);
        return true;
    }

    #endregion

    void TryOpen()
    {
        if (pendingLevelUps == 0) return;
        if (!HasAnythingToOffer())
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
        List<PowerupSO> previous = avoidCurrent ? new List<PowerupSO>(offered) : null;
        offered.Clear();
        offered.AddRange(BuildOffers(slots.Count, previous));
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

            var image = slot.GetComponent<Image>();
            image.sprite = powerup.sprite;
            bool special = powerup.IsEvolution || powerup.IsFallback;
            image.color = banishing && !special ? BanishTint : Color.white;
            SetGlow(image, powerup.IsEvolution);
            slot.GetComponentInChildren<TextMeshProUGUI>(true).text = Describe(powerup);
        }
        RefreshActionButtons();
    }

    string Describe(PowerupSO powerup)
    {
        if (powerup.IsEvolution)
        {
            string kind = powerup.IsAscension ? "CLASS ASCENSION" : "EVOLUTION";
            return $"<color={GOLD_HEX}>{kind}: {powerup.powerupName}</color> : {powerup.levels[0].description}";
        }
        if (powerup.IsFallback) return $"{powerup.powerupName} : {powerup.levels[0].description}";

        int level = levels[powerup];
        string slotNote = level == 0 ? (powerup.IsWeapon ? " [new weapon]" : " [new passive]") : "";
        string text = $"{powerup.powerupName}{slotNote} : {powerup.levels[level].description} : {level} out of {powerup.MaxLevel}";
        string hint = RecipeHint(powerup);
        return hint != null ? $"{text}\n{hint}" : text;
    }

    /// <summary>Gold outline around evolution icons.</summary>
    static void SetGlow(Image image, bool on)
    {
        var outline = image.GetComponent<Outline>();
        if (outline == null)
        {
            if (!on) return;
            outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = EvolutionGlow;
            outline.effectDistance = new Vector2(6f, -6f);
        }
        outline.enabled = on;
    }

    /// <summary>Called by the option buttons with 1, 2, 3...</summary>
    public void PowerupSelected(int option)
    {
        int index = option - 1;
        if (!isOpen || index < 0 || index >= offered.Count || offered[index] == null) return;

        if (banishing)
        {
            // Evolutions and fallback rewards can't be banished.
            if (!offered[index].IsEvolution && !offered[index].IsFallback) Banish(index);
            return;
        }

        Apply(offered[index]);

        Close();
        TryOpen(); // Another level-up may have happened while the menu was open.
    }

    void Apply(PowerupSO powerup)
    {
        IPlayer target = GameManager.Instance.Player;
        if (powerup.IsFallback)
        {
            powerup.ApplyLevel(0, target);
            return;
        }

        if (powerup.IsEvolution)
        {
            powerup.ApplyLevel(0, target);
            evolutionsTaken.Add(powerup);
            int slot = powerup.evolvesFrom != null ? ownedWeapons.IndexOf(powerup.evolvesFrom) : -1;
            if (slot >= 0)
            {
                ownedWeapons[slot] = powerup;
                if (freeOwned.Contains(powerup.evolvesFrom)) freeOwned.Add(powerup); // stays free
            }
            else if (powerup.evolvesFrom != null) ownedWeapons.Add(powerup);
            else ascensions.Add(powerup);
            Juice.Shake(0.35f);
            BuildChanged?.Invoke();
            return;
        }

        int level = levels[powerup];
        powerup.ApplyLevel(level, target);
        levels[powerup] = level + 1;
        if (level == 0)
        {
            if (powerup.IsWeapon) ownedWeapons.Add(powerup);
            else ownedPassives.Add(powerup);
        }
        if (levels[powerup] >= powerup.MaxLevel) available.Remove(powerup);
        BuildChanged?.Invoke();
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

        var candidates = available.FindAll(p => CanOffer(p) && !offered.Contains(p));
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
