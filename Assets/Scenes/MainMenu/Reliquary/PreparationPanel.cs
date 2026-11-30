using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shown after picking a level: choose one candle to burn, one item to bring and up to two add-ons for it,
/// then Begin. Built in code on its own overlay canvas. The picks are saved (<see cref="RunLoadout"/>);
/// nothing is spent until the run starts.
/// </summary>
public class PreparationPanel : MonoBehaviour
{
    enum Slot { Candle, Item, Addon1, Addon2 }

    static readonly string[] SlotNames = { "Candle", "Item", "Add-on", "Add-on" };

    string sceneName, levelName, classId;
    System.Action onBack;
    GameObject returnFocus;
    string candle = "", item = "", addon1 = "", addon2 = "";

    RectTransform root;
    readonly Button[] cards = new Button[4];
    Button beginButton, backButton;
    TextMeshProUGUI summary;
    GameObject picker;
    RectTransform pickerGrid;
    TextMeshProUGUI pickerTitle, pickerDetail;
    Slot pickingSlot;
    AudioSource audioSource;

    /// <summary>Opens the panel for <paramref name="scene"/>. <paramref name="back"/> runs if the player backs out.</summary>
    public static PreparationPanel Open(string scene, string displayName, GameObject focusOnBack, System.Action back)
    {
        Canvas canvas = PixelUIKit.OverlayCanvas("PreparationPanel", 60);
        var panel = canvas.gameObject.AddComponent<PreparationPanel>();
        panel.sceneName = scene;
        panel.levelName = displayName;
        panel.returnFocus = focusOnBack;
        panel.onBack = back;
        ClassSO selected = GameManager.Instance != null ? GameManager.Instance.SelectedClass : null;
        panel.classId = selected != null ? selected.className : "";
        panel.LoadPicks();
        panel.Build((RectTransform)canvas.transform);
        return panel;
    }

    void LoadPicks()
    {
        RunLoadout.Resolve(classId, out CandleDef c, out ItemDef i, out List<AddonDef> addons, out _);
        candle = c != null ? c.id : "";
        item = i != null ? i.id : "";
        addon1 = addons.Count > 0 ? addons[0].id : "";
        addon2 = addons.Count > 1 ? addons[1].id : "";
    }

    void Update()
    {
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (!back) return;
        if (picker.activeSelf) ClosePicker();
        else Back();
    }

    #region Actions

    void Back()
    {
        Play(ConstellationSfx.Close, 0.6f);
        Destroy(gameObject);
        onBack?.Invoke();
        UIInputMode.Focus(returnFocus);
    }

    void Begin()
    {
        RunLoadout.Set(candle, item, addon1, addon2);
        Play(ConstellationSfx.Light(StarKind.Notable), 0.8f);
        if (GameManager.Instance != null) GameManager.Instance.LoadScene(sceneName);
    }

    string Get(Slot slot) => slot == Slot.Candle ? candle : slot == Slot.Item ? item : slot == Slot.Addon1 ? addon1 : addon2;

    void SetSlot(Slot slot, string id)
    {
        switch (slot)
        {
            case Slot.Candle: candle = id; break;
            case Slot.Item:
                if (item != id) addon1 = addon2 = ""; // add-ons only fit their own item
                item = id;
                break;
            case Slot.Addon1: addon1 = id; break;
            default: addon2 = id; break;
        }
        RefreshCards();
    }

    /// <summary>Owned copies not already picked in another slot.</summary>
    int Spare(string id, Slot except)
    {
        int count = Reliquary.Count(id);
        foreach (Slot slot in new[] { Slot.Candle, Slot.Item, Slot.Addon1, Slot.Addon2 })
            if (slot != except && Get(slot) == id) count--;
        return count;
    }

    #endregion

    #region Picker

    void OpenPicker(Slot slot)
    {
        if ((slot == Slot.Addon1 || slot == Slot.Addon2) && string.IsNullOrEmpty(item))
        {
            Play(ConstellationSfx.Denied, 0.6f);
            summary.text = "<color=#FFB36B>Pick an item first: add-ons fit one item each.</color>";
            return;
        }

        pickingSlot = slot;
        for (int i = pickerGrid.childCount - 1; i >= 0; i--) Destroy(pickerGrid.GetChild(i).gameObject);

        var options = new List<ReliquaryEntry>();
        ReliquaryConfigSO config = Reliquary.Config;
        if (slot == Slot.Candle) foreach (CandleDef c in config.candles) Consider(c, options);
        else if (slot == Slot.Item) foreach (ItemDef i in config.items) Consider(i, options);
        else foreach (AddonDef a in config.addons) if (a.itemId == item) Consider(a, options);
        options.Sort((a, b) => a.rarity != b.rarity ? b.rarity.CompareTo(a.rarity) : string.CompareOrdinal(a.displayName, b.displayName));

        pickerTitle.text = slot == Slot.Candle ? "Choose a candle to burn" : slot == Slot.Item ? "Choose an item to bring" : $"Choose an add-on for the {config.FindItem(item)?.displayName}";
        Button first = Option(null, 0);
        Button current = null;
        foreach (ReliquaryEntry entry in options)
        {
            Button option = Option(entry, Spare(entry.id, slot));
            if (entry.id == Get(slot)) current = option;
        }
        if (options.Count == 0)
            pickerDetail.text = "<color=#9C90AE>You don't own any. Spend Essence in the Reliquary (main menu) to get some.</color>";

        SetMainInteractable(false); // keyboard/gamepad navigation stays inside the picker
        picker.SetActive(true);
        picker.transform.SetAsLastSibling();
        Play(ConstellationSfx.Open, 0.5f);
        UIInputMode.Focus((current != null ? current : first).gameObject);
    }

    void Consider(ReliquaryEntry entry, List<ReliquaryEntry> options)
    {
        if (Reliquary.Count(entry.id) <= 0 || !entry.UsableBy(classId)) return;
        options.Add(entry);
    }

    Button Option(ReliquaryEntry entry, int spare)
    {
        string label = entry == null ? "None" : entry.displayName;
        Button button = PixelUIKit.Button("Option", pickerGrid, "", null, new Vector2(330f, 110f));
        var text = button.GetComponentInChildren<TextMeshProUGUI>();
        text.enableAutoSizing = true;
        text.fontSizeMin = 15f;
        text.fontSizeMax = 24f;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.margin = new Vector4(86f, 4f, 12f, 8f);
        text.text = entry == null ? "<color=#C9BEDB>None</color>" :
            $"{label}\n<size=75%><color={ReliquaryText.RarityHexOnButton(entry.rarity)}>{ReliquaryText.RarityName(entry.rarity)}</color>  <color=#FFD54A>x{spare}</color></size>";
        Image icon = PixelUIKit.Icon("Icon", button.transform, entry != null ? ReliquaryArt.For(entry) : null, 64f);
        PixelUIKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 2f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));

        bool usable = entry == null || spare > 0;
        button.interactable = usable;
        string id = entry != null ? entry.id : "";
        button.onClick.AddListener(() =>
        {
            SetSlot(pickingSlot, id);
            Play(ConstellationSfx.Light(StarKind.Minor), 0.6f);
            ClosePicker();
        });
        var hover = button.gameObject.AddComponent<HoverRelay>();
        hover.onFocus = () => pickerDetail.text = entry == null ? "<color=#9C90AE>Leave this slot empty.</color>" : Describe(entry, spare);
        return button;
    }

    void ClosePicker()
    {
        picker.SetActive(false);
        SetMainInteractable(true);
        UIInputMode.Focus(cards[(int)pickingSlot].gameObject);
    }

    static string Describe(ReliquaryEntry entry, int spare)
    {
        string text = $"<b>{entry.displayName}</b>  <color={ReliquaryText.RarityHex(entry.rarity)}>{ReliquaryText.RarityName(entry.rarity)}</color>\n{entry.description.Replace("\n", "  ·  ")}";
        if (spare <= 0) text += "\n<color=#FF8A8A>All of these are already picked in another slot.</color>";
        return text;
    }

    #endregion

    #region Build & refresh

    void Build(RectTransform canvasRoot)
    {
        root = canvasRoot;
        audioSource = PixelUIKit.AudioOn(gameObject);
        PixelUIKit.Stretch(PixelUIKit.Image("Dim", root, null, new Color(0.03f, 0.015f, 0.05f, 0.94f), raycast: true).rectTransform);

        Image panel = PixelUIKit.Panel("Panel", root, PixelUIKit.PanelColor, 6f);
        var p = panel.rectTransform;
        PixelUIKit.Place(p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));

        var title = PixelUIKit.Text("Title", p, "PREPARE THE RITE", 54f, TextAlignmentOptions.Center, new Color(0.95f, 0.82f, 0.9f));
        title.characterSpacing = 8f;
        PixelUIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1200f, 70f), new Vector2(0.5f, 1f));
        string prestige = Reliquary.Prestige(classId) > 0 ? $"  ·  Prestige {ReliquaryText.Roman(Reliquary.Prestige(classId))}" : "";
        var subtitle = PixelUIKit.Text("Subtitle", p, $"{classId}  ·  {levelName}{prestige}", 30f, TextAlignmentOptions.Center, PixelUIKit.QuietText);
        PixelUIKit.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1200f, 44f), new Vector2(0.5f, 1f));

        for (int i = 0; i < 4; i++)
        {
            var slot = (Slot)i;
            cards[i] = PixelUIKit.Button("Slot_" + slot, p, "", () => OpenPicker(slot), new Vector2(340f, 440f));
            PixelUIKit.Place((RectTransform)cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2(-555f + i * 370f, 40f), new Vector2(340f, 440f));
            var label = cards[i].GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = false;
            label.fontSize = 24f;
            label.alignment = TextAlignmentOptions.Top;
            label.margin = new Vector4(20f, 190f, 20f, 20f);
            var header = PixelUIKit.Text("Header", cards[i].transform, SlotNames[i].ToUpperInvariant(), 26f, TextAlignmentOptions.Center, new Color(1f, 0.84f, 0.35f));
            PixelUIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 36f), new Vector2(0.5f, 1f));
            Image icon = PixelUIKit.Icon("Icon", cards[i].transform, null, 96f);
            PixelUIKit.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(96f, 96f), new Vector2(0.5f, 1f));
        }

        summary = PixelUIKit.Text("Summary", p, "", 24f, TextAlignmentOptions.Center, PixelUIKit.QuietText);
        PixelUIKit.Place(summary.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 70f), new Vector2(0.5f, 0f));

        backButton = PixelUIKit.Button("Back", p, "Back", Back, new Vector2(280f, 90f));
        PixelUIKit.Place((RectTransform)backButton.transform, new Vector2(0.5f, 0f), new Vector2(-200f, 40f), new Vector2(280f, 90f), new Vector2(0.5f, 0f));
        beginButton = PixelUIKit.Button("Begin", p, "Begin", Begin, new Vector2(280f, 90f));
        PixelUIKit.Place((RectTransform)beginButton.transform, new Vector2(0.5f, 0f), new Vector2(200f, 40f), new Vector2(280f, 90f), new Vector2(0.5f, 0f));

        BuildPicker();
        RefreshCards();
        Play(ConstellationSfx.Open, 0.6f);
        UIInputMode.Focus(beginButton.gameObject);
    }

    void BuildPicker()
    {
        Image dim = PixelUIKit.Image("Picker", root, null, new Color(0f, 0f, 0.02f, 0.75f), raycast: true);
        PixelUIKit.Stretch(dim.rectTransform);
        picker = dim.gameObject;
        PixelUIKit.OwnLayer(picker, 10);
        Image panel = PixelUIKit.Panel("Panel", dim.rectTransform, PixelUIKit.PanelColor, 6f);
        PixelUIKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1480f, 880f));

        pickerTitle = PixelUIKit.Text("Title", panel.rectTransform, "", 40f, TextAlignmentOptions.Center, new Color(0.95f, 0.82f, 0.9f));
        PixelUIKit.Place(pickerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(1300f, 60f), new Vector2(0.5f, 1f));

        var scrollRoot = PixelUIKit.Image("Scroll", panel.rectTransform, null, new Color(0f, 0f, 0f, 0.2f), raycast: true).rectTransform;
        scrollRoot.anchorMin = Vector2.zero;
        scrollRoot.anchorMax = Vector2.one;
        scrollRoot.offsetMin = new Vector2(36f, 170f);
        scrollRoot.offsetMax = new Vector2(-36f, -100f);
        scrollRoot.gameObject.AddComponent<RectMask2D>();
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        pickerGrid = PixelUIKit.Rect("Grid", scrollRoot);
        pickerGrid.anchorMin = new Vector2(0f, 1f);
        pickerGrid.anchorMax = new Vector2(1f, 1f);
        pickerGrid.pivot = new Vector2(0.5f, 1f);
        pickerGrid.offsetMin = pickerGrid.offsetMax = Vector2.zero;
        var grid = pickerGrid.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(330f, 110f);
        grid.spacing = new Vector2(14f, 14f);
        grid.padding = new RectOffset(14, 14, 14, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        pickerGrid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = pickerGrid;
        scroll.viewport = scrollRoot;
        scrollRoot.gameObject.AddComponent<KeepSelectionVisible>().scroll = scroll;

        pickerDetail = PixelUIKit.Text("Detail", panel.rectTransform, "", 24f, TextAlignmentOptions.Center);
        PixelUIKit.Place(pickerDetail.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1360f, 120f), new Vector2(0.5f, 0f));
        picker.SetActive(false);
    }

    void RefreshCards()
    {
        ReliquaryConfigSO config = Reliquary.Config;
        for (int i = 0; i < 4; i++)
        {
            var slot = (Slot)i;
            ReliquaryEntry entry = config.FindEntry(Get(slot));
            var label = cards[i].GetComponentInChildren<TextMeshProUGUI>();
            Image icon = cards[i].transform.Find("Icon").GetComponent<Image>();
            bool addonSlot = slot == Slot.Addon1 || slot == Slot.Addon2;
            if (entry != null)
            {
                icon.sprite = ReliquaryArt.For(entry);
                icon.enabled = true;
                icon.color = Color.white;
                label.text = $"<size=120%>{entry.displayName}</size>\n<color={ReliquaryText.RarityHexOnButton(entry.rarity)}>{ReliquaryText.RarityName(entry.rarity)}</color>\n\n<color=#F2EEF8>{entry.description}</color>";
            }
            else
            {
                icon.sprite = slot == Slot.Candle ? ReliquaryArt.Candle(new Color(0.5f, 0.45f, 0.55f)) : ReliquaryArt.Trinket(new Color(0.5f, 0.45f, 0.55f));
                icon.enabled = true;
                icon.color = new Color(1f, 1f, 1f, 0.3f);
                string hint = addonSlot && string.IsNullOrEmpty(item) ? "Pick an item first" : $"{Owned(slot)} available";
                label.text = $"<color=#F0EAF8>Empty</color>\n<size=85%><color=#DCE6FA>{hint}</color></size>";
            }
        }

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(candle)) parts.Add("The candle burns when the run starts.");
        if (!string.IsNullOrEmpty(item)) parts.Add("<color=#FFB36B>The item is lost if you die before the boss</color> (add-ons are always used up).");
        if (parts.Count == 0) parts.Add("Nothing picked: a plain run. Candles, items and add-ons come from the Reliquary.");
        summary.text = string.Join("  ", parts);
    }

    int Owned(Slot slot)
    {
        ReliquaryConfigSO config = Reliquary.Config;
        int total = 0;
        if (slot == Slot.Candle) { foreach (CandleDef c in config.candles) if (c.UsableBy(classId)) total += Mathf.Max(0, Spare(c.id, slot)); }
        else if (slot == Slot.Item) { foreach (ItemDef i in config.items) if (i.UsableBy(classId)) total += Mathf.Max(0, Spare(i.id, slot)); }
        else foreach (AddonDef a in config.addons) if (a.itemId == item) total += Mathf.Max(0, Spare(a.id, slot));
        return total;
    }

    void SetMainInteractable(bool on)
    {
        foreach (Button card in cards) card.interactable = on;
        beginButton.interactable = on;
        backButton.interactable = on;
    }

    void Play(AudioClip clip, float volume) => PixelUIKit.Play(audioSource, clip, volume);

    #endregion
}

/// <summary>Calls <see cref="onFocus"/> when this button is hovered or selected.</summary>
public class HoverRelay : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    public System.Action onFocus;
    public void OnPointerEnter(PointerEventData eventData) => onFocus?.Invoke();
    public void OnSelect(BaseEventData eventData) => onFocus?.Invoke();
}

/// <summary>Scrolls a ScrollRect so the keyboard/gamepad selection inside it stays in view.</summary>
public class KeepSelectionVisible : MonoBehaviour
{
    public ScrollRect scroll;

    void Update()
    {
        if (scroll == null || EventSystem.current == null || !UIInputMode.Navigating) return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null || !selected.transform.IsChildOf(scroll.content)) return;

        var viewport = (RectTransform)scroll.transform;
        var item = (RectTransform)selected.transform;
        Vector3[] corners = new Vector3[4];
        item.GetWorldCorners(corners);
        Vector2 top = viewport.InverseTransformPoint(corners[1]);
        Vector2 bottom = viewport.InverseTransformPoint(corners[0]);
        float overTop = top.y - viewport.rect.yMax;
        float underBottom = viewport.rect.yMin - bottom.y;
        if (overTop > 0f) scroll.content.anchoredPosition -= new Vector2(0f, overTop + 10f);
        else if (underBottom > 0f) scroll.content.anchoredPosition += new Vector2(0f, underBottom + 10f);
    }
}
