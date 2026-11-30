using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The class select screen. Each class sits on a card that lifts when hovered (mouse or gamepad), hops and
/// glows gold when picked, and shakes when it's locked. Unlocked cards list the class's base stats.
/// Picking the chosen class again goes straight on to the level select. Back / Esc / gamepad B return
/// to the main menu.
/// The cards, stat lines and Back button are built at runtime around the scene's buttons, so the scene
/// only needs the class buttons, their unlock labels and the Start button.
/// </summary>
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

    /// <summary>Runtime pieces and animation state for one class card.</summary>
    class Card
    {
        public ClassSlot slot;
        public RectTransform root;        // holds everything below; moved/scaled as one
        public CanvasGroup group;
        public Image plate;               // the card itself
        public Image glow;                // gold frame around the chosen card
        public RectTransform ribbon;      // "CHOSEN" tag on the bottom edge
        public TextMeshProUGUI stats;
        public RectTransform portrait;    // the button: bobs and hops
        public Vector2 portraitHome;
        public Vector3 portraitScale;
        public float x;                   // card centre x
        public float hover;               // 0..1 eased
        public float chosen;              // 0..1 eased
        public float hopTime = -1f;       // time since picked, -1 = idle
        public float shakeTime = -1f;     // time since a locked click, -1 = idle
        public bool unlocked;
    }

    static readonly Color LockedTint = new Color(0.08f, 0.06f, 0.05f, 0.85f);

    // Card plate colours over the parchment background.
    static readonly Color PlateIdle = new Color(0.22f, 0.13f, 0.07f, 0.38f);
    static readonly Color PlateHover = new Color(0.32f, 0.19f, 0.09f, 0.62f);
    static readonly Color PlateChosen = new Color(0.42f, 0.27f, 0.07f, 0.78f);
    static readonly Color PlateLocked = new Color(0.12f, 0.08f, 0.05f, 0.2f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);

    const float CardWidth = 360f;
    const float CardHeight = 550f;
    const float CardCenterY = -50f;
    const float EntranceStagger = 0.07f;
    const float EntranceDuration = 0.4f;

    // The last class picked this session, so coming back from a run (or the level select) keeps it.
    static string lastPicked;

    [Tooltip("Scene loaded directly if there is no level select.")]
    [SerializeField] string playSceneName = "VS";
    [Tooltip("If set, the Start button opens the level select instead of loading a scene.")]
    [SerializeField] LevelSelectMenu levelSelect;
    [Tooltip("Optional label showing which class is picked.")]
    [SerializeField] TextMeshProUGUI selectedClassText;
    [Tooltip("Class buttons, filled in by Tools/CODENAME/Build Unlock System.")]
    [SerializeField] ClassSlot[] classSlots = Array.Empty<ClassSlot>();
    [Tooltip("Main menu to return to with Back. Found automatically if empty.")]
    [SerializeField] MainMenuScript mainMenu;
    [Tooltip("Start button (moved beside the Back button). Found by name 'Startbtn' if empty.")]
    [SerializeField] Button startButton;

    readonly List<Card> cards = new List<Card>();
    Button backButton;
    AudioSource sfx;
    Canvas canvas;
    Card hovered;
    bool built;
    bool classSelected;
    string chosenClass;
    GameObject lastHighlighted;
    float openTime;
    int openedFrame;

    void OnEnable()
    {
        Build();
        openTime = Time.unscaledTime;
        openedFrame = Time.frameCount;
        hovered = null;

        // Keep the pick from earlier in the session.
        classSelected = false;
        chosenClass = null;
        if (!string.IsNullOrEmpty(lastPicked) && Unlocks.IsClassUnlocked(lastPicked))
        {
            GameManager.Instance.SelectClass(lastPicked);
            classSelected = true;
            chosenClass = lastPicked;
        }

        Refresh();
        ShowSelectionText();
        foreach (Card card in cards)
        {
            card.chosen = card.slot.className == chosenClass ? 1f : 0f;
            card.hover = 0f;
            card.hopTime = card.shakeTime = -1f;
        }
        Animate(0f);
    }

    void Update()
    {
        if (BackPressed())
        {
            Back();
            return;
        }

        // When a gamepad moves onto a locked class, say what unlocks it.
        GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (current != lastHighlighted)
        {
            lastHighlighted = current;
            ClassSlot slot = SlotFor(current);
            if (slot != null && !Unlocks.IsClassUnlocked(slot.className)) ShowLockedMessage(slot.className);
        }

        Card now = FindHovered(current);
        if (now != hovered)
        {
            hovered = now;
            if (now != null) PlaySfx(ConstellationSfx.Hover, 0.5f);
        }

        Animate(Time.unscaledDeltaTime);
    }

    bool BackPressed()
    {
        // Not on the frame we opened: the Esc/B that closed the level select would bounce us straight out.
        if (Time.frameCount == openedFrame) return false;
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
    }

    /// <summary>Back to the main menu. Hooked to the Back button, Esc and gamepad B.</summary>
    public void Back()
    {
        PlaySfx(ConstellationSfx.Close, 0.6f);
        if (mainMenu == null) mainMenu = FindFirstObjectByType<MainMenuScript>(FindObjectsInactive.Include);
        if (mainMenu != null) mainMenu.ReturnFromClassSelect();
        else gameObject.SetActive(false);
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
                RefreshReliquaryBadge(slot, unlocked);
            }
        }

        foreach (Card card in cards)
        {
            card.unlocked = Unlocks.IsClassUnlocked(card.slot.className);
            RefreshStats(card);
        }
    }

    /// <summary>
    /// Under an unlocked class: its Reliquary prestige (a framed plate in bronze / silver / gold) and
    /// Relic title, in the spot the lock text uses. Hidden when there's neither.
    /// </summary>
    static void RefreshReliquaryBadge(ClassSlot slot, bool unlocked)
    {
        Transform parent = slot.requirementLabel.transform.parent;
        string badgeName = slot.requirementLabel.name + "_Reliquary";
        Transform existing = parent.Find(badgeName);
        int prestige = Reliquary.Prestige(slot.className);
        string title = Reliquary.Title(slot.className);
        bool show = unlocked && (prestige > 0 || title != null);
        if (!show)
        {
            if (existing != null) existing.gameObject.SetActive(false);
            return;
        }

        Image plate;
        TextMeshProUGUI text;
        if (existing == null)
        {
            var source = (RectTransform)slot.requirementLabel.transform;
            plate = PixelUIKit.Panel(badgeName, parent, Color.white, 4f, raycast: false);
            PixelUIKit.Place(plate.rectTransform, source.anchorMin, source.anchoredPosition + new Vector2(0f, 20f), new Vector2(340f, 90f), source.pivot);
            text = PixelUIKit.Text("Text", plate.rectTransform, "", 26f, TextAlignmentOptions.Center);
            PixelUIKit.Stretch(text.rectTransform);
            text.margin = new Vector4(12f, 6f, 12f, 8f);
        }
        else
        {
            plate = existing.GetComponent<Image>();
            text = existing.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        plate.gameObject.SetActive(true);
        Color tier = prestige > 0 ? RunCosmetics.TierColor(prestige) : new Color(0.5f, 0.42f, 0.6f);
        plate.color = new Color(tier.r * 0.35f, tier.g * 0.35f, tier.b * 0.35f, 0.95f);
        string prestigeLine = prestige > 0 ? $"<color=#{ColorUtility.ToHtmlStringRGB(tier)}>Prestige {ReliquaryText.Roman(prestige)}</color>" : "";
        string titleLine = title != null ? $"<size=85%>{slot.className} {title}</size>" : "";
        text.text = string.IsNullOrEmpty(prestigeLine) ? titleLine : string.IsNullOrEmpty(titleLine) ? prestigeLine : prestigeLine + "\n" + titleLine;
    }

    /// <summary>Called by the class buttons with the ClassSO.className to play.</summary>
    public void SelectClass(string className)
    {
        Card card = CardFor(className);
        if (!Unlocks.IsClassUnlocked(className))
        {
            ShowLockedMessage(className);
            if (card != null) card.shakeTime = 0f;
            PlaySfx(ConstellationSfx.Denied, 0.7f);
            return;
        }

        // Picking the class that's already chosen is a shortcut for Start.
        if (classSelected && chosenClass == className)
        {
            LoadPlayScene();
            return;
        }

        GameManager.Instance.SelectClass(className);
        classSelected = true;
        chosenClass = className;
        lastPicked = className;
        if (card != null) card.hopTime = 0f;
        PlaySfx(JuiceSfx.Coin, 0.55f);
        ShowSelectionText();

        // With a gamepad, the next press most likely wants Start.
        if (UIInputMode.Navigating && startButton != null) UIInputMode.Remember(startButton.gameObject);
    }

    public void LoadPlayScene()
    {
        if (!classSelected)
        {
            if (selectedClassText != null) selectedClassText.text = "Pick a class first!";
            PlaySfx(ConstellationSfx.Denied, 0.7f);
            foreach (Card card in cards) if (card.unlocked) card.hopTime = 0f; // "over here"
            return;
        }

        PlaySfx(ConstellationSfx.Open, 0.6f);
        if (levelSelect != null) levelSelect.Open();
        else GameManager.Instance.LoadScene(playSceneName);
    }

    void ShowSelectionText()
    {
        if (selectedClassText == null) return;
        selectedClassText.text = classSelected
            ? $"Selected: <b>{chosenClass}</b>  <size=70%>- press Start</size>"
            : "Pick a class";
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

    Card CardFor(string className)
    {
        foreach (Card card in cards)
            if (string.Equals(card.slot.className, className, StringComparison.OrdinalIgnoreCase)) return card;
        return null;
    }

    #region Building

    /// <summary>Wraps each class button in a card and adds the Back button. Runs once.</summary>
    void Build()
    {
        if (built) return;
        built = true;
        canvas = GetComponentInParent<Canvas>();
        sfx = PixelUIKit.AudioOn(gameObject);

        foreach (ClassSlot slot in classSlots)
        {
            if (slot == null || slot.button == null) continue;
            cards.Add(BuildCard(slot));
        }

        if (startButton == null)
        {
            Transform start = transform.Find("Startbtn");
            if (start != null) startButton = start.GetComponent<Button>();
        }

        // Back and Start side by side along the bottom.
        backButton = PixelUIKit.Button("Backbtn", transform, "Back", Back, new Vector2(380f, 104f));
        PixelUI.Style(backButton, PixelUI.Skin.Red, 104f);
        PixelUIKit.Place((RectTransform)backButton.transform, new Vector2(0.5f, 0.5f), new Vector2(-230f, -412f), new Vector2(380f, 104f));
        if (startButton != null)
        {
            var startRect = (RectTransform)startButton.transform;
            startRect.anchoredPosition = new Vector2(230f, -412f);
        }
    }

    Card BuildCard(ClassSlot slot)
    {
        var button = (RectTransform)slot.button.transform;
        var card = new Card { slot = slot, portrait = button };
        int index = button.GetSiblingIndex();

        // A container at the card's centre that everything for this class moves with.
        card.root = PixelUIKit.Rect("Card_" + slot.className, transform);
        PixelUIKit.Place(card.root, new Vector2(0.5f, 0.5f), new Vector2(button.anchoredPosition.x, CardCenterY), new Vector2(CardWidth, CardHeight));
        card.root.SetSiblingIndex(index);
        card.group = card.root.gameObject.AddComponent<CanvasGroup>();

        card.glow = PixelUIKit.Panel("Glow", card.root, Gold, 5f, raycast: false);
        PixelUIKit.Stretch(card.glow.rectTransform);
        card.glow.rectTransform.offsetMin = new Vector2(-10f, -10f);
        card.glow.rectTransform.offsetMax = new Vector2(10f, 10f);
        card.glow.fillCenter = false;

        card.plate = PixelUIKit.Panel("Plate", card.root, PlateIdle, 5f, raycast: false);
        PixelUIKit.Stretch(card.plate.rectTransform);

        // Move the scene's pieces in. The name label leaves the button so it doesn't bob with the portrait.
        Transform nameLabel = button.childCount > 0 ? button.GetChild(0) : null;
        button.SetParent(card.root, true);
        if (nameLabel != null) nameLabel.SetParent(card.root, true);
        if (slot.requirementLabel != null) slot.requirementLabel.transform.SetParent(card.root, true);
        card.portraitHome = button.anchoredPosition;
        card.portraitScale = button.localScale;
        card.x = card.root.anchoredPosition.x;

        // A clear hitbox the size of the card, under the button so it counts as the button: the whole card is clickable.
        var hit = PixelUIKit.Image("Hitbox", button, null, new Color(0f, 0f, 0f, 0f), raycast: true);
        Vector2 scale = button.localScale;
        hit.rectTransform.anchorMin = hit.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        hit.rectTransform.sizeDelta = new Vector2(CardWidth / scale.x, CardHeight / scale.y);
        hit.rectTransform.anchoredPosition = -card.portraitHome / scale;
        hit.transform.SetAsFirstSibling();

        card.stats = PixelUIKit.Text("Stats", card.root, "", 26f, TextAlignmentOptions.Center);
        card.stats.rectTransform.sizeDelta = new Vector2(CardWidth - 20f, 40f);

        Image ribbonPlate = PixelUIKit.Panel("Chosen", card.root, new Color(0.55f, 0.32f, 0.05f, 1f), 4f, raycast: false);
        card.ribbon = ribbonPlate.rectTransform;
        PixelUIKit.Place(card.ribbon, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(170f, 46f), new Vector2(0.5f, 0.5f));
        var ribbonText = PixelUIKit.Text("Text", card.ribbon, "CHOSEN", 28f, TextAlignmentOptions.Center, Gold);
        PixelUIKit.Stretch(ribbonText.rectTransform);
        ribbonText.margin = new Vector4(0f, 0f, 0f, 4f);

        return card;
    }

    void RefreshStats(Card card)
    {
        if (card.stats == null) return;
        ClassSO data = FindClassData(card.slot.className);
        card.stats.gameObject.SetActive(card.unlocked && data != null);
        if (!card.unlocked || data == null) return;

        card.stats.text = $"<color=#FF8A7A>HP</color> {data.baseHp}   <color=#FFD54A>ATK</color> {data.baseAttackStrength}   <color=#8AD4FF>SPD</color> {data.moveSpeed:0.#}";
        // Under the Reliquary badge when there is one, else just under the name.
        Transform badge = card.slot.requirementLabel != null
            ? card.root.Find(card.slot.requirementLabel.name + "_Reliquary") : null;
        bool hasBadge = badge != null && badge.gameObject.activeSelf;
        card.stats.rectTransform.anchoredPosition = new Vector2(0f, (hasBadge ? -188f : -150f) - CardCenterY);
    }

    static ClassSO FindClassData(string className)
    {
        if (GameManager.Instance == null || GameManager.Instance.AvailableClasses == null) return null;
        foreach (ClassSO c in GameManager.Instance.AvailableClasses)
            if (c != null && string.Equals(c.className, className, StringComparison.OrdinalIgnoreCase)) return c;
        return null;
    }

    #endregion

    #region Animation

    Card FindHovered(GameObject selected)
    {
        if (UIInputMode.Navigating)
        {
            foreach (Card card in cards)
                if (card.slot.button != null && card.slot.button.gameObject == selected) return card;
            return null;
        }

        if (Mouse.current == null) return null;
        Vector2 mouse = Mouse.current.position.ReadValue();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        foreach (Card card in cards)
            if (RectTransformUtility.RectangleContainsScreenPoint(card.plate.rectTransform, mouse, cam)) return card;
        return null;
    }

    void Animate(float dt)
    {
        float now = Time.unscaledTime;
        float sinceOpen = now - openTime;
        float ease = 1f - Mathf.Exp(-14f * dt);

        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            bool isChosen = classSelected && card.slot.className == chosenClass;
            card.hover = Mathf.Lerp(card.hover, card == hovered ? 1f : 0f, dt <= 0f ? 1f : ease);
            card.chosen = Mathf.Lerp(card.chosen, isChosen ? 1f : 0f, dt <= 0f ? 1f : ease);

            // Entrance: each card rises in and fades up, one after another.
            float p = Mathf.Clamp01((sinceOpen - i * EntranceStagger) / EntranceDuration);
            float rise = (1f - EaseOutBack(p)) * -90f;
            card.group.alpha = Mathf.Clamp01(p * 1.6f) * (classSelected && !isChosen && card != hovered ? 0.88f : 1f);

            // Locked click: a quick sideways shake.
            float shake = 0f;
            if (card.shakeTime >= 0f)
            {
                card.shakeTime += dt;
                float k = 1f - card.shakeTime / 0.35f;
                if (k <= 0f) card.shakeTime = -1f;
                else shake = Mathf.Sin(card.shakeTime * 70f) * 12f * k;
            }

            float lift = card.hover * 12f + card.chosen * 6f;
            card.root.anchoredPosition = new Vector2(card.x + shake, CardCenterY + rise + lift);
            float scale = 1f + card.hover * 0.05f;
            card.root.localScale = new Vector3(scale, scale, 1f);

            // Portrait: idle bob while hovered or chosen, plus a hop when picked.
            float bobAmount = Mathf.Max(card.hover, card.chosen) * (card.unlocked ? 1f : 0f);
            float bob = Mathf.Sin(now * 5f + i) * 6f * bobAmount;
            float hop = 0f;
            float squash = 1f;
            if (card.hopTime >= 0f)
            {
                card.hopTime += dt;
                float h = card.hopTime / 0.4f;
                if (h >= 1f) card.hopTime = -1f;
                else
                {
                    hop = Mathf.Sin(h * Mathf.PI) * 34f;
                    squash = 1f + Mathf.Sin(h * Mathf.PI * 2f) * 0.08f;
                }
            }
            card.portrait.anchoredPosition = card.portraitHome + new Vector2(0f, bob + hop);
            Vector3 baseScale = card.portraitScale;
            card.portrait.localScale = new Vector3(baseScale.x / squash, baseScale.y * squash, baseScale.z);

            // Plate colour and the gold frame.
            Color plate = card.unlocked
                ? Color.Lerp(Color.Lerp(PlateIdle, PlateHover, card.hover), PlateChosen, card.chosen)
                : Color.Lerp(PlateLocked, PlateLocked * 1.6f, card.hover);
            card.plate.color = plate;
            float pulse = 0.65f + 0.35f * Mathf.Sin(now * 4f);
            float flash = card.hopTime >= 0f ? 1f - card.hopTime / 0.4f : 0f;
            Color glow = Gold;
            glow.a = Mathf.Clamp01(card.chosen * pulse + flash * 0.6f) + card.hover * 0.25f * (card.unlocked ? 1f : 0f);
            card.glow.color = glow;

            card.ribbon.gameObject.SetActive(card.chosen > 0.02f);
            float r = Mathf.Clamp01(card.chosen);
            card.ribbon.localScale = new Vector3(EaseOutBack(r), EaseOutBack(r), 1f);
        }

        // Start breathes once there's a class to start with; it's dimmed until then.
        if (startButton != null)
        {
            var image = startButton.targetGraphic as Image;
            if (image != null) image.color = classSelected ? Color.white : new Color(0.65f, 0.65f, 0.7f, 1f);
            float s = classSelected ? 1f + Mathf.Sin(now * 4f) * 0.035f : 1f;
            startButton.transform.localScale = new Vector3(s, s, 1f);
        }
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        t = Mathf.Clamp01(t);
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    #endregion

    void PlaySfx(AudioClip clip, float volume)
    {
        if (sfx == null) sfx = PixelUIKit.AudioOn(gameObject);
        PixelUIKit.Play(sfx, clip, volume);
    }
}
