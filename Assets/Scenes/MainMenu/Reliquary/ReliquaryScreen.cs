using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Reliquary: each class's web of nodes bought with Essence, opened from the main menu. Built in
/// code the first time it opens (like the Constellation screen). Mouse: click a node to buy it (a far
/// node offers to buy the cheapest path to it), drag to pan, scroll to zoom. Gamepad: A buy, B back,
/// Y inventory, X prestige, LB/RB switch class, triggers zoom, right stick pans.
/// </summary>
public class ReliquaryScreen : MonoBehaviour
{
    [Tooltip("Hidden while the screen is open so gamepad navigation can't reach the menu behind it.")]
    [SerializeField] GameObject[] hideWhileOpen;
    [Tooltip("Selected again when the screen closes (gamepad).")]
    [SerializeField] GameObject returnSelection;
    [SerializeField] float startZoom = 0.72f;
    [Range(0f, 1f)]
    [SerializeField] float sfxVolume = 0.6f;

    static readonly Color LockedFill = new Color(0.2f, 0.15f, 0.26f, 1f);
    static readonly Color LockedRing = new Color(0.42f, 0.34f, 0.52f, 1f);
    static readonly Color OwnedBadge = new Color(0.3f, 0.78f, 0.42f, 1f);
    static readonly Color32 DimLine = new Color32(110, 80, 130, 150);
    static readonly Color32 ReachableLine = new Color32(175, 140, 200, 210);
    static readonly Color32 OwnedLine = new Color32(230, 90, 110, 255);
    static readonly Color DeniedColor = new Color(1f, 0.35f, 0.35f);
    static readonly Color TitleColor = new Color(0.95f, 0.82f, 0.9f);

    const string MOUSE_HINT = "Click a node to buy it  ·  Drag to pan  ·  Scroll to zoom  ·  Esc to go back";
    const string GAMEPAD_HINT = "A  Buy   ·   B  Back   ·   Y  Inventory   ·   LB / RB  Class   ·   Triggers  Zoom   ·   Right stick  Pan";
    const float BAR_HEIGHT = 114f;
    const float TAB_HEIGHT = 84f;
    const float HINT_BAR_HEIGHT = 62f;
    const float BEAM_SECONDS = 0.2f;
    const float STICK_PAN_SPEED = 1100f;
    const float ZOOM_SPEED = 1.3f;

    class NodeView
    {
        public ReliquaryNode node;
        public RectTransform rect;
        public Button button;
        public ReliquaryNodeButton events;
        public Image halo, fill, ring, icon, badge;
        public float pulseOffset, scale = 1f, punch, shake;
        public bool available, affordable;
    }

    readonly List<NodeView> views = new List<NodeView>();
    readonly List<Button> tabs = new List<Button>();
    readonly List<string> classIds = new List<string>();

    bool built;
    bool busy;               // buying a path / playing the level-up sequence
    bool unfolding;          // nodes are popping in ring by ring
    string classId;
    ReliquaryWeb web;
    RectTransform root, content, nodeLayer, fxLayer, tabBar;
    ConstellationPanZoom panZoom;
    ConstellationPixelArt.PixelCanvas lineCanvas;
    CanvasGroup group;
    AudioSource audioSource;
    Image screenFlash;
    TextMeshProUGUI essenceText, progressText, hintText, bannerText;
    Button backButton, inventoryButton, prestigeButton, paletteButton;
    GameObject tooltip;
    TextMeshProUGUI tipTitle, tipSubtitle, tipBody, tipStatus;
    Image tipIcon;
    GameObject modal;
    TextMeshProUGUI modalText;
    System.Action modalConfirm;
    GameObject inventoryPanel;
    RectTransform inventoryList;
    NodeView focused;
    float shownEssence, essenceFlash, bannerTimer = -1f;
    bool gamepadMode, tooltipOnLeft;

    #region Open / close

    /// <summary>Called by the main menu button.</summary>
    public void Open()
    {
        gameObject.SetActive(true);
        if (!built) Build();
        foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(false);
        transform.SetAsLastSibling();
        CloseModal();
        CloseInventory();
        shownEssence = Reliquary.Essence;

        string first = classId;
        if (string.IsNullOrEmpty(first) && GameManager.Instance != null && GameManager.Instance.SelectedClass != null) first = GameManager.Instance.SelectedClass.className;
        if (string.IsNullOrEmpty(first) || !classIds.Contains(first)) first = classIds.Count > 0 ? classIds[0] : "";
        ShowClass(first, animate: true);
        Play(ConstellationSfx.Open, 0.8f);
        StartCoroutine(FadeIn());
    }

    public void Close()
    {
        Play(ConstellationSfx.Close, 0.8f);
        StopAllCoroutines();
        busy = false;
        gameObject.SetActive(false);
        foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(true);
        UIInputMode.Focus(returnSelection);
    }

    IEnumerator FadeIn()
    {
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / 0.3f;
            yield return null;
        }
        group.alpha = 1f;
    }

    void OnEnable() => Reliquary.Changed += OnChanged;

    void OnDisable()
    {
        Reliquary.Changed -= OnChanged;
        busy = false;
        if (built)
        {
            unfolding = false;
            foreach (NodeView view in views) view.scale = 1f;
            for (int i = fxLayer.childCount - 1; i >= 0; i--) Destroy(fxLayer.GetChild(i).gameObject);
            screenFlash.color = Color.clear;
            group.alpha = 1f;
        }
    }

    void OnChanged()
    {
        if (!built || busy) return;
        // The web itself changes (level up / prestige) through ShowClass; this keeps colours and counts current.
        RefreshAll();
    }

    #endregion

    #region Update & input

    void Update()
    {
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back)
        {
            if (modal.activeSelf) CloseModal();
            else if (inventoryPanel.activeSelf) CloseInventory();
            else if (!busy) Close();
            return;
        }

        UpdateInputMode();
        if (!modal.activeSelf && !inventoryPanel.activeSelf) HandleControls();
        AnimateNodes();
        AnimateEssence();
        AnimateBanner();
        PlaceTooltip();
    }

    void HandleControls()
    {
        float dt = Time.unscaledDeltaTime;
        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude > 0.04f) panZoom.Nudge(-stick * STICK_PAN_SPEED * dt);
            if (pad.rightTrigger.ReadValue() > 0.3f) panZoom.ZoomBy(1f + ZOOM_SPEED * dt);
            if (pad.leftTrigger.ReadValue() > 0.3f) panZoom.ZoomBy(1f / (1f + ZOOM_SPEED * dt));
            if (!busy)
            {
                if (pad.rightShoulder.wasPressedThisFrame) CycleClass(1);
                if (pad.leftShoulder.wasPressedThisFrame) CycleClass(-1);
                if (pad.buttonNorth.wasPressedThisFrame) OpenInventory();
                if (pad.buttonWest.wasPressedThisFrame && Reliquary.CanPrestige(classId)) OnPrestigeClicked();
            }
        }

        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed) panZoom.ZoomBy(1f + ZOOM_SPEED * dt);
            if (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed) panZoom.ZoomBy(1f / (1f + ZOOM_SPEED * dt));
            if (keys.homeKey.wasPressedThisFrame) panZoom.EaseTo(Vector2.zero);
            if (!busy && keys.tabKey.wasPressedThisFrame) CycleClass(keys.shiftKey.isPressed ? -1 : 1);
        }
    }

    void UpdateInputMode()
    {
        bool was = gamepadMode;
        gamepadMode = UIInputMode.UsingGamepad;
        if (was != gamepadMode || string.IsNullOrEmpty(hintText.text))
        {
            hintText.text = gamepadMode ? GAMEPAD_HINT : MOUSE_HINT;
            if (focused != null && tooltip.activeSelf) ShowTooltip(focused);
        }
    }

    void CycleClass(int direction)
    {
        if (classIds.Count < 2) return;
        int index = classIds.IndexOf(classId);
        index = (index + direction + classIds.Count) % classIds.Count;
        ShowClass(classIds[index], animate: true);
        Play(ConstellationSfx.Hover, 0.5f);
    }

    #endregion

    #region Buying

    void OnNodeClicked(int index)
    {
        if (busy || panZoom.IsDragging || index < 0 || index >= views.Count) return;
        NodeView view = views[index];
        ShowTooltip(view);
        Reliquary.BuyCheck check = Reliquary.Check(web, view.node);
        switch (check)
        {
            case Reliquary.BuyCheck.Ok:
                StartCoroutine(BuySequence(new List<ReliquaryNode> { view.node }));
                break;
            case Reliquary.BuyCheck.NotConnected:
                List<ReliquaryNode> path = Reliquary.PathTo(web, view.node);
                int cost = Reliquary.PathCost(path);
                if (path.Count == 0) return;
                if (cost > Reliquary.Essence)
                {
                    Deny(view, essence: true);
                    return;
                }
                OpenModal($"Buy the <b>{path.Count}</b> nodes on the way to <b>{NodeName(view.node)}</b>\nfor <color={ReliquaryText.ESSENCE_HEX}>{cost:N0} Essence</color>?",
                    () => StartCoroutine(BuySequence(path)), "Buy path");
                break;
            case Reliquary.BuyCheck.NotEnoughEssence:
                Deny(view, essence: true);
                break;
            case Reliquary.BuyCheck.ClassLocked:
                Deny(view, essence: false);
                break;
        }
    }

    IEnumerator BuySequence(List<ReliquaryNode> path)
    {
        busy = true;
        foreach (ReliquaryNode node in path)
        {
            if (index(node) < 0) break;
            NodeView view = views[index(node)];
            NodeView from = OwnedNeighbour(view);
            Reliquary.BuyResult result = Reliquary.Buy(web, node);
            if (!result.success)
            {
                Deny(view, essence: true);
                break;
            }
            if (from != null) yield return Comet(from.node.position, node.position, ReliquaryText.RarityColor(node.rarity));
            Bought(view, result);
            RefreshAll(); // still the old web, even if it just levelled
            if (result.levelledUp || result.mastered)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return WebComplete(result);
                break;
            }
            yield return new WaitForSecondsRealtime(path.Count > 1 ? 0.1f : 0f);
        }
        busy = false;
        RefreshAll();
        if (focused != null && tooltip.activeSelf) ShowTooltip(focused);

        int index(ReliquaryNode n) => n.index < views.Count && views[n.index].node == n ? n.index : -1;
    }

    void Bought(NodeView view, Reliquary.BuyResult result)
    {
        ReliquaryNode node = view.node;
        Color colour = ReliquaryText.RarityColor(node.rarity);
        bool big = node.rarity >= Rarity.VeryRare || node.type == ReliquaryNodeType.Relic;
        view.punch = 1f;
        Play(ConstellationSfx.Light(big ? StarKind.Keystone : node.rarity >= Rarity.Rare ? StarKind.Notable : StarKind.Minor), big ? 1f : 0.8f);
        StartCoroutine(Ring(node.position, NodeSize(node), colour, big ? 4f : 2.6f, big ? 0.7f : 0.5f));
        for (int i = 0; i < (big ? 22 : 10); i++) StartCoroutine(Spark(node.position, colour, big));
        if (big) StartCoroutine(Flash(colour));

        switch (node.type)
        {
            case ReliquaryNodeType.EssenceCache:
                Banner($"Essence Cache: <color={ReliquaryText.ESSENCE_HEX}>+{result.refund:N0} Essence</color>", 2f);
                break;
            case ReliquaryNodeType.Relic:
                Banner($"<color=#FFD54A>{node.relic.displayName}</color>\n<size=70%>{node.relic.description}</size>", 3.5f);
                break;
        }
    }

    IEnumerator WebComplete(Reliquary.BuyResult result)
    {
        Play(ConstellationSfx.Light(StarKind.Mastery), 1f);
        StartCoroutine(Flash(new Color(1f, 0.5f, 0.6f)));
        foreach (NodeView view in views)
            StartCoroutine(Ring(view.node.position, NodeSize(view.node), ReliquaryText.RarityColor(view.node.rarity), 2f, 0.6f));
        if (result.levelledUp)
        {
            Banner($"WEB COMPLETE\n<size=70%>The {classId}'s web unravels into level {Reliquary.Level(classId)}</size>", 3f);
            yield return new WaitForSecondsRealtime(0.9f);
            ShowClass(classId, animate: true);
        }
        else
        {
            string next = Reliquary.CanPrestige(classId) ? "Prestige is now available." : "Every level is complete.";
            Banner($"WEB MASTERED\n<size=70%>{next}</size>", 3.5f);
            yield return new WaitForSecondsRealtime(0.6f);
        }
    }

    void Deny(NodeView view, bool essence)
    {
        Play(ConstellationSfx.Denied, 0.7f);
        view.shake = 0.35f;
        StartCoroutine(Ring(view.node.position, NodeSize(view.node), DeniedColor, 1.6f, 0.35f));
        if (essence) essenceFlash = 1f;
    }

    NodeView OwnedNeighbour(NodeView view)
    {
        NodeView best = null;
        foreach (int link in view.node.links)
        {
            if (!Reliquary.IsBought(classId, link)) continue;
            NodeView other = views[link];
            if (best == null || Vector2.Distance(other.node.position, view.node.position) < Vector2.Distance(best.node.position, view.node.position)) best = other;
        }
        return best;
    }

    void OnPrestigeClicked()
    {
        if (busy || !Reliquary.CanPrestige(classId)) return;
        int next = Reliquary.Prestige(classId) + 1;
        OpenModal($"Prestige the {classId} to <color=#FFD54A>Prestige {ReliquaryText.Roman(next)}</color>?\n\n" +
                  "The web goes back to level 1, rolling rarer nodes.\nInventory, Relics and Essence are kept.", () =>
        {
            if (!Reliquary.DoPrestige(classId)) return;
            Play(ConstellationSfx.Light(StarKind.Keystone), 1f);
            StartCoroutine(Flash(RunCosmetics.TierColor(next)));
            Banner($"PRESTIGE {ReliquaryText.Roman(next)}\n<size=70%>{PrestigeReward(next)}</size>", 4f);
            ShowClass(classId, animate: true);
        }, "Prestige");
    }

    static string PrestigeReward(int tier)
    {
        switch (tier)
        {
            case 1: return "Bronze class-card frame · webs roll rarer nodes";
            case 2: return "Silver frame · an outline glows around you in runs";
            default: return "Gold frame · a burst when your runs end · the Ascendant Candle can roll";
        }
    }

    void OnPaletteClicked()
    {
        Reliquary.SetPalette(classId, !Reliquary.PaletteOn(classId));
        Play(ConstellationSfx.Hover, 0.6f);
    }

    #endregion

    #region Effects

    IEnumerator Comet(Vector2 from, Vector2 to, Color colour)
    {
        const int tail = 4;
        var dots = new Image[tail];
        Color head = Color.Lerp(colour, Color.white, 0.6f);
        for (int i = 0; i < tail; i++)
        {
            dots[i] = PixelUIKit.Image("CometFx", fxLayer, null, new Color(head.r, head.g, head.b, 1f - i / (float)tail));
            float s = (i == 0 ? 3f : 2f) * ConstellationPixelArt.PIXEL;
            dots[i].rectTransform.sizeDelta = new Vector2(s, s);
        }
        for (float t = 0f; t < BEAM_SECONDS; t += Time.unscaledDeltaTime)
        {
            float k = t / BEAM_SECONDS;
            for (int i = 0; i < tail; i++)
                dots[i].rectTransform.anchoredPosition = ConstellationPixelArt.Snap(Vector2.Lerp(from, to, Mathf.Clamp01(k * k - i * 0.06f)));
            yield return null;
        }
        foreach (Image dot in dots) Destroy(dot.gameObject);
    }

    IEnumerator Ring(Vector2 position, float size, Color colour, float growth, float duration)
    {
        int count = Mathf.Clamp(Mathf.RoundToInt(size * growth / 14f), 12, 40);
        var dots = new Image[count];
        for (int i = 0; i < count; i++)
        {
            dots[i] = PixelUIKit.Image("RingFx", fxLayer, null, colour);
            dots[i].rectTransform.sizeDelta = Vector2.one * ConstellationPixelArt.PIXEL * 2f;
        }
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            float radius = size * 0.5f * Mathf.Lerp(1f, growth, 1f - (1f - k) * (1f - k));
            float alpha = colour.a * Mathf.Ceil((1f - k) * 4f) / 4f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                dots[i].rectTransform.anchoredPosition = ConstellationPixelArt.Snap(position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                dots[i].color = new Color(colour.r, colour.g, colour.b, alpha);
            }
            yield return null;
        }
        foreach (Image dot in dots) Destroy(dot.gameObject);
    }

    IEnumerator Spark(Vector2 position, Color colour, bool big)
    {
        Image dot = PixelUIKit.Image("SparkFx", fxLayer, null, Color.Lerp(colour, Color.white, Random.value * 0.6f));
        var rt = dot.rectTransform;
        float size = ConstellationPixelArt.PIXEL * (big && Random.value < 0.4f ? 3f : Random.value < 0.5f ? 2f : 1f);
        rt.sizeDelta = new Vector2(size, size);
        Vector2 velocity = Random.insideUnitCircle.normalized * Random.Range(180f, big ? 520f : 340f);
        float life = Random.Range(0.45f, big ? 0.95f : 0.7f);
        Color start = dot.color;
        Vector2 p = position;
        for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            p += velocity * dt;
            velocity *= Mathf.Exp(-4f * dt);
            rt.anchoredPosition = ConstellationPixelArt.Snap(p);
            dot.color = new Color(start.r, start.g, start.b, Mathf.Ceil((1f - t / life) * 3f) / 3f);
            yield return null;
        }
        Destroy(dot.gameObject);
    }

    IEnumerator Flash(Color colour)
    {
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / 0.35f;
            screenFlash.color = new Color(colour.r, colour.g, colour.b, 0.09f * k * k);
            yield return null;
        }
        screenFlash.color = Color.clear;
    }

    /// <summary>Nodes unfold ring by ring when a web is shown.</summary>
    IEnumerator Unfold()
    {
        unfolding = true;
        for (float t = 0f; t < 0.75f; t += Time.unscaledDeltaTime)
        {
            foreach (NodeView view in views)
            {
                float k = Mathf.Clamp01((t - view.node.ring * 0.12f) / 0.25f);
                view.scale = Mathf.Round(k * 4f) / 4f; // pops in visible steps
            }
            yield return null;
        }
        foreach (NodeView view in views) view.scale = 1f;
        unfolding = false;
    }

    void Banner(string text, float seconds)
    {
        bannerText.text = text;
        bannerTimer = seconds;
        bannerText.gameObject.SetActive(true);
    }

    void AnimateBanner()
    {
        if (bannerTimer < 0f) return;
        bannerTimer -= Time.unscaledDeltaTime;
        float alpha = Mathf.Clamp01(bannerTimer / 0.4f);
        bannerText.alpha = Mathf.Ceil(alpha * 4f) / 4f;
        if (bannerTimer < 0f) bannerText.gameObject.SetActive(false);
    }

    void Play(AudioClip clip, float volume) => PixelUIKit.Play(audioSource, clip, volume * sfxVolume);

    #endregion

    #region Refresh & animation

    void ShowClass(string id, bool animate)
    {
        classId = id;
        web = string.IsNullOrEmpty(id) ? null : Reliquary.Web(id);
        BuildMap();
        RefreshAll();
        panZoom.SetView(Vector2.zero, startZoom);
        if (animate) StartCoroutine(Unfold());
        if (views.Count > 0)
        {
            ShowTooltip(views[0]);
            UIInputMode.Focus(views[0].button.gameObject);
        }
    }

    void RefreshAll()
    {
        if (!built) return;
        for (int i = 0; i < tabs.Count; i++)
        {
            string id = classIds[i];
            var label = tabs[i].GetComponentInChildren<TextMeshProUGUI>();
            bool unlocked = Unlocks.IsClassUnlocked(id);
            string tier = Reliquary.Prestige(id) > 0 ? $" {ReliquaryText.Roman(Reliquary.Prestige(id))}" : "";
            label.text = unlocked ? $"{id}  <size=75%>Lv {Reliquary.Level(id)}{tier}</size>" : $"{id}  <size=75%>locked</size>";
            label.color = id == classId ? new Color(1f, 0.84f, 0.35f) : unlocked ? PixelUIKit.TextColor : PixelUIKit.QuietText;
        }

        if (web == null) return;
        int owned = 0;
        foreach (NodeView view in views) if (view.node.type != ReliquaryNodeType.Core && Reliquary.IsBought(classId, view.node.index)) owned++;
        int level = Reliquary.Level(classId), prestige = Reliquary.Prestige(classId);
        string prestigeText = prestige > 0 ? $"  ·  Prestige {ReliquaryText.Roman(prestige)}" : "";
        string title = Reliquary.Title(classId);
        progressText.text = $"{classId}{(title != null ? " " + title : "")}  ·  Web level {level} / {Reliquary.Config.maxLevel}{prestigeText}  ·  Nodes {owned} / {views.Count - 1}";

        prestigeButton.gameObject.SetActive(Reliquary.CanPrestige(classId));
        paletteButton.gameObject.SetActive(Reliquary.HasPalette(classId));
        paletteButton.GetComponentInChildren<TextMeshProUGUI>().text = Reliquary.PaletteOn(classId) ? "Palette: On" : "Palette: Off";

        foreach (NodeView view in views) RefreshNode(view);
        RedrawLines();
    }

    void RefreshNode(NodeView view)
    {
        ReliquaryNode node = view.node;
        Color rarity = node.type == ReliquaryNodeType.Core ? new Color(0.85f, 0.35f, 0.45f) : ReliquaryText.RarityColor(node.rarity);
        bool owned = Reliquary.IsBought(classId, node.index);
        Reliquary.BuyCheck check = Reliquary.Check(web, node);
        view.available = !owned && (check == Reliquary.BuyCheck.Ok || check == Reliquary.BuyCheck.NotEnoughEssence);
        view.affordable = check == Reliquary.BuyCheck.Ok;

        // Bought: lit-up gem in its rarity colour, warm ring, steady glow and a check badge.
        // Not bought: dark empty socket (only the ring shows the rarity), icon dimmed.
        if (view.badge != null) view.badge.gameObject.SetActive(owned);
        if (view.badge != null) view.badge.enabled = owned;
        if (owned)
        {
            view.fill.color = Color.Lerp(rarity, Color.white, 0.12f);
            view.ring.color = new Color(1f, 0.9f, 0.62f, 1f);
            view.icon.color = Color.white;
            view.halo.enabled = true;
            view.halo.color = new Color(rarity.r, rarity.g, rarity.b, 0.55f);
        }
        else if (view.available)
        {
            view.fill.color = Color.Lerp(LockedFill, Color.black, 0.25f);
            view.ring.color = rarity;
            view.icon.color = new Color(0.8f, 0.8f, 0.8f, view.affordable ? 0.9f : 0.65f);
            view.halo.enabled = false;
        }
        else
        {
            view.fill.color = Color.Lerp(LockedFill, Color.black, 0.4f);
            view.ring.color = Color.Lerp(LockedRing, rarity, 0.25f) * new Color(0.75f, 0.75f, 0.75f, 1f);
            view.icon.color = new Color(0.6f, 0.6f, 0.6f, 0.35f);
            view.halo.enabled = false;
        }
    }

    void RedrawLines()
    {
        lineCanvas.Clear();
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (NodeView view in views)
            {
                foreach (int link in view.node.links)
                {
                    if (link < view.node.index) continue; // each link once
                    NodeView other = views[link];
                    bool a = Reliquary.IsBought(classId, view.node.index), b = Reliquary.IsBought(classId, link);
                    int state = a && b ? 2 : a || b ? 1 : 0;
                    if (state != pass) continue;
                    Color32 colour = state == 2 ? OwnedLine : state == 1 ? ReachableLine : DimLine;
                    Vector2 dir = (other.node.position - view.node.position).normalized;
                    Vector2 from = view.node.position + dir * NodeSize(view.node) * 0.45f;
                    Vector2 to = other.node.position - dir * NodeSize(other.node) * 0.45f;
                    lineCanvas.Line(from, to, colour, dotted: state == 0, thick: state == 2);
                }
            }
        }
        lineCanvas.Apply();
    }

    void AnimateNodes()
    {
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        float follow = 1f - Mathf.Exp(-14f * dt);
        foreach (NodeView view in views)
        {
            float target = view.events.IsHighlighted ? 1.12f : 1f;
            if (!unfolding) view.scale = Mathf.Lerp(view.scale, target, follow);
            float punch = view.punch * view.punch;
            view.punch = Mathf.Max(0f, view.punch - dt / 0.35f);
            view.rect.localScale = Vector3.one * (view.scale + 0.45f * punch);
            view.halo.rectTransform.localScale = Vector3.one * (1f + 1.2f * punch);

            Vector2 offset = Vector2.zero;
            if (view.shake > 0f)
            {
                view.shake = Mathf.Max(0f, view.shake - dt);
                offset.x = Mathf.Round(Mathf.Sin(t * 70f) * 2.4f * (view.shake / 0.35f)) * ConstellationPixelArt.PIXEL;
            }
            view.rect.anchoredPosition = view.node.position + offset;

            if (view.available && !Reliquary.IsBought(classId, view.node.index))
            {
                float pulse = Mathf.Round((0.5f + 0.5f * Mathf.Sin(t * 3f + view.pulseOffset)) * 3f) / 3f;
                Color ring = view.ring.color;
                ring.a = view.affordable ? Mathf.Lerp(0.45f, 1f, pulse) : 0.45f;
                view.ring.color = ring;
            }
        }
    }

    void AnimateEssence()
    {
        float dt = Time.unscaledDeltaTime;
        float target = Reliquary.Essence;
        shownEssence = Mathf.Abs(target - shownEssence) < 1f ? target : Mathf.Lerp(shownEssence, target, 1f - Mathf.Exp(-10f * dt));
        essenceText.text = $"{Mathf.RoundToInt(shownEssence):N0}";
        essenceFlash = Mathf.Max(0f, essenceFlash - dt / 0.6f);
        essenceText.color = Color.Lerp(ReliquaryText.EssenceColor, DeniedColor, essenceFlash);
    }

    #endregion

    #region Tooltip, modal, inventory

    static string NodeName(ReliquaryNode node)
    {
        switch (node.type)
        {
            case ReliquaryNodeType.Core: return "The Heart";
            case ReliquaryNodeType.EssenceCache: return "Essence Cache";
            case ReliquaryNodeType.Relic: return node.relic.displayName;
            default:
                ReliquaryEntry entry = Reliquary.Config.FindEntry(node.contentId);
                return entry != null ? entry.displayName : node.contentId;
        }
    }

    void OnNodeFocused(int index, bool fromNavigation)
    {
        if (index < 0 || index >= views.Count) return;
        ShowTooltip(views[index]);
        if (fromNavigation) panZoom.EaseTo(views[index].node.position);
        UIInputMode.Remember(views[index].button.gameObject);
        Play(ConstellationSfx.Hover, 0.3f);
    }

    void OnNodeUnhovered(int index)
    {
        if (UIInputMode.Navigating || modal.activeSelf || focused == null || focused.node.index != index) return;
        tooltip.SetActive(false);
    }

    void ShowTooltip(NodeView view)
    {
        focused = view;
        ReliquaryNode node = view.node;
        tooltip.SetActive(true);
        Color rarity = ReliquaryText.RarityColor(node.rarity);
        tipIcon.sprite = ReliquaryArt.For(node);
        tipIcon.enabled = tipIcon.sprite != null;
        tipTitle.text = NodeName(node);
        tipTitle.color = node.type == ReliquaryNodeType.Core ? TitleColor : Color.Lerp(rarity, Color.white, 0.3f);

        string body = "";
        switch (node.type)
        {
            case ReliquaryNodeType.Core:
                tipSubtitle.text = $"{classId}'s web";
                body = "Every web grows out from here. Buy every node to complete the web and move on to the next level.";
                break;
            case ReliquaryNodeType.EssenceCache:
                tipSubtitle.text = $"<color={ReliquaryText.RarityHex(node.rarity)}>{ReliquaryText.RarityName(node.rarity)}</color>  ·  Essence Cache";
                Vector2 range = Reliquary.Config.cacheRefund;
                body = $"Pays back {Mathf.RoundToInt(node.cost * range.x)}–{Mathf.RoundToInt(node.cost * range.y)} Essence. A small gamble.";
                break;
            case ReliquaryNodeType.Relic:
                tipSubtitle.text = "<color=#FFD54A>Relic</color>  ·  permanent unlock";
                body = node.relic.description;
                break;
            default:
                ReliquaryEntry entry = Reliquary.Config.FindEntry(node.contentId);
                string kind = ReliquaryText.TypeName(node.type);
                if (entry is CandleDef candle) kind = $"{candle.family} candle";
                if (entry is AddonDef addon) kind = $"Add-on for {Reliquary.Config.FindItem(addon.itemId)?.displayName}";
                tipSubtitle.text = $"<color={ReliquaryText.RarityHex(node.rarity)}>{ReliquaryText.RarityName(node.rarity)}</color>  ·  {kind}";
                if (entry != null)
                {
                    body = entry.description;
                    if (entry is ItemDef item) body += item.charges > 0 ? $"\n<color=#C9BEDB>{item.charges} charge{(item.charges == 1 ? "" : "s")} per run · lost if you die before the boss</color>" : "\n<color=#C9BEDB>Passive · lost if you die before the boss</color>";
                    if (!string.IsNullOrEmpty(entry.flavor)) body += $"\n<color=#9C90AE><i>{entry.flavor}</i></color>";
                    body += $"\n<color=#9C90AE>Owned: {Reliquary.Count(entry.id)}</color>";
                }
                break;
        }
        tipBody.text = body;
        tipStatus.text = StatusText(node);
        PlaceTooltip(force: true);
    }

    string StatusText(ReliquaryNode node)
    {
        string action = gamepadMode ? "press A to buy" : "click to buy";
        switch (Reliquary.Check(web, node))
        {
            case Reliquary.BuyCheck.Core: return "";
            case Reliquary.BuyCheck.Owned: return "<color=#7CFF9A>Bought</color>";
            case Reliquary.BuyCheck.ClassLocked:
                return $"<color=#FFB36B>Unlock the {classId} to use this web.</color>\n<color=#8A8FA8>{Unlocks.ClassRequirementText(classId).Replace("\n", "  ·  ")}</color>";
            case Reliquary.BuyCheck.NotEnoughEssence:
                return $"<color=#FFB36B>Cost: {node.cost:N0} Essence  (need {node.cost - Reliquary.Essence:N0} more)</color>";
            case Reliquary.BuyCheck.NotConnected:
                int pathCost = Reliquary.PathCost(Reliquary.PathTo(web, node));
                string path = gamepadMode ? "press A to buy the path" : "click to buy the path";
                return $"<color=#8A8FA8>Not connected yet.   Path: {pathCost:N0} Essence  ·  {path}</color>";
            default:
                return $"<color={ReliquaryText.ESSENCE_HEX}>Cost: {node.cost:N0} Essence</color>  ·  {action}";
        }
    }

    void PlaceTooltip(bool force = false)
    {
        if (focused == null || !tooltip.activeSelf) return;
        Vector2 local = root.InverseTransformPoint(content.TransformPoint(focused.node.position));
        bool before = tooltipOnLeft;
        if (local.x > 80f) tooltipOnLeft = true;
        else if (local.x < -80f) tooltipOnLeft = false;
        if (!force && before == tooltipOnLeft) return;
        var rt = (RectTransform)tooltip.transform;
        Vector2 anchor = tooltipOnLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = new Vector2(tooltipOnLeft ? 40f : -40f, HINT_BAR_HEIGHT + 20f);
    }

    void OpenModal(string message, System.Action onConfirm, string confirmLabel)
    {
        modalText.text = message;
        modalConfirm = onConfirm;
        modal.SetActive(true);
        modal.transform.SetAsLastSibling();
        var confirm = modal.GetComponentInChildren<Button>();
        confirm.GetComponentInChildren<TextMeshProUGUI>().text = confirmLabel;
        UIInputMode.Focus(confirm.gameObject);
    }

    void CloseModal()
    {
        if (modal == null || !modal.activeSelf) return;
        modal.SetActive(false);
        modalConfirm = null;
        UIInputMode.Focus(focused != null ? focused.button.gameObject : null);
    }

    void OpenInventory()
    {
        if (busy) return;
        for (int i = inventoryList.childCount - 1; i >= 0; i--) Destroy(inventoryList.GetChild(i).gameObject);

        var entries = new List<(ReliquaryEntry entry, int count)>();
        foreach (var pair in Reliquary.Owned())
        {
            ReliquaryEntry entry = Reliquary.Config.FindEntry(pair.Key);
            if (entry != null) entries.Add((entry, pair.Value));
        }
        entries.Sort((a, b) =>
        {
            int ka = a.entry is CandleDef ? 0 : a.entry is ItemDef ? 1 : 2, kb = b.entry is CandleDef ? 0 : b.entry is ItemDef ? 1 : 2;
            if (ka != kb) return ka.CompareTo(kb);
            if (a.entry.rarity != b.entry.rarity) return b.entry.rarity.CompareTo(a.entry.rarity);
            return string.CompareOrdinal(a.entry.displayName, b.entry.displayName);
        });

        if (entries.Count == 0)
        {
            var empty = PixelUIKit.Text("Empty", inventoryList, "Nothing yet. Buy candles, items and add-ons in the web, then bring them into a run from the Preparation screen.", 26f, TextAlignmentOptions.Center, PixelUIKit.QuietText);
            empty.rectTransform.sizeDelta = new Vector2(1100f, 120f);
        }
        foreach (var (entry, count) in entries) InventoryRow(entry, count);

        inventoryPanel.SetActive(true);
        inventoryPanel.transform.SetAsLastSibling();
        Play(ConstellationSfx.Open, 0.5f);
        UIInputMode.Focus(inventoryPanel.GetComponentInChildren<Button>().gameObject);
    }

    void InventoryRow(ReliquaryEntry entry, int count)
    {
        Image row = PixelUIKit.Panel("Row_" + entry.id, inventoryList, new Color(0.13f, 0.1f, 0.18f, 0.95f), 4f, raycast: false);
        var layout = row.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 104f;
        Image icon = PixelUIKit.Icon("Icon", row.rectTransform, ReliquaryArt.For(entry), 64f);
        PixelUIKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
        string kind = entry is CandleDef c ? $"{c.family} candle" : entry is ItemDef ? "Item" : $"Add-on for {Reliquary.Config.FindItem(((AddonDef)entry).itemId)?.displayName}";
        string only = entry.IsClassOnly ? $"  ·  <color=#FFD54A>{entry.requiredClass} only</color>" : "";
        var name = PixelUIKit.Text("Name", row.rectTransform,
            $"{entry.displayName}  <color=#FFD54A>x{count}</color>\n<size=70%><color={ReliquaryText.RarityHex(entry.rarity)}>{ReliquaryText.RarityName(entry.rarity)}</color>  ·  {kind}{only}</size>",
            27f, TextAlignmentOptions.MidlineLeft);
        PixelUIKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(104f, 0f), new Vector2(430f, 90f), new Vector2(0f, 0.5f));
        var desc = PixelUIKit.Text("Description", row.rectTransform, entry.description.Replace("\n", "  ·  "), 21f, TextAlignmentOptions.MidlineLeft, PixelUIKit.QuietText);
        PixelUIKit.Place(desc.rectTransform, new Vector2(0f, 0.5f), new Vector2(550f, 0f), new Vector2(590f, 90f), new Vector2(0f, 0.5f));
    }

    void CloseInventory()
    {
        if (inventoryPanel == null || !inventoryPanel.activeSelf) return;
        inventoryPanel.SetActive(false);
        UIInputMode.Focus(focused != null ? focused.button.gameObject : null);
    }

    #endregion

    #region Build

    void Build()
    {
        root = (RectTransform)transform;
        PixelUIKit.Stretch(root);
        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        // Sounds play from an object beside this screen so closing it doesn't cut them off.
        var audioGo = new GameObject("ReliquaryAudio");
        audioGo.transform.SetParent(transform.parent, false);
        audioSource = PixelUIKit.AudioOn(audioGo);

        PixelUIKit.Stretch(PixelUIKit.Image("Backdrop", root, null, new Color(0.045f, 0.025f, 0.06f, 0.985f), raycast: true).rectTransform);
        var rng = new System.Random(4321);
        var dustLayer = PixelUIKit.Rect("Embers", root);
        PixelUIKit.Stretch(dustLayer);
        for (int i = 0; i < 120; i++)
        {
            float a = (float)(0.15 + rng.NextDouble() * 0.35);
            Color tint = rng.NextDouble() < 0.5 ? new Color(0.95f, 0.45f, 0.5f, a) : new Color(0.7f, 0.5f, 0.95f, a);
            Image dot = PixelUIKit.Image("Ember", dustLayer, null, tint);
            float size = rng.NextDouble() < 0.3 ? 8f : 4f;
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            dot.rectTransform.sizeDelta = new Vector2(size, size);
        }

        // Pannable map (below the bars).
        Image viewportImage = PixelUIKit.Image("Viewport", root, null, Color.clear, raycast: true);
        var viewport = viewportImage.rectTransform;
        PixelUIKit.Stretch(viewport);
        viewport.offsetMax = new Vector2(0f, -(BAR_HEIGHT + TAB_HEIGHT - 12f));
        viewport.offsetMin = new Vector2(0f, HINT_BAR_HEIGHT);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = PixelUIKit.Rect("Map", viewport);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.sizeDelta = Vector2.zero;
        panZoom = viewport.gameObject.AddComponent<ConstellationPanZoom>();
        panZoom.content = content;
        panZoom.mapExtent = 700f;
        panZoom.minZoom = 0.4f;
        panZoom.maxZoom = 1.4f;

        Image web = PixelUIKit.Image("WebGlow", content, ConstellationPixelArt.Glow(120, 2.4f), new Color(0.75f, 0.2f, 0.35f, 0.08f));
        web.rectTransform.sizeDelta = new Vector2(1500f, 1500f);
        lineCanvas = new ConstellationPixelArt.PixelCanvas(720f);
        var lineImage = PixelUIKit.Rect("Lines", content).gameObject.AddComponent<RawImage>();
        lineImage.texture = lineCanvas.Texture;
        lineImage.raycastTarget = false;
        lineImage.rectTransform.sizeDelta = new Vector2(lineCanvas.UiSize, lineCanvas.UiSize);
        lineImage.rectTransform.pivot = Vector2.zero;
        lineImage.rectTransform.anchoredPosition = new Vector2(-lineCanvas.Extent, -lineCanvas.Extent);
        nodeLayer = PixelUIKit.Rect("Nodes", content);
        fxLayer = PixelUIKit.Rect("Effects", content);

        screenFlash = PixelUIKit.Image("Flash", root, null, Color.clear);
        PixelUIKit.Stretch(screenFlash.rectTransform);

        BuildTopBar();
        BuildTabs();
        BuildTooltip();
        BuildHintBar();
        BuildBanner();
        BuildInventory();
        BuildModal();
        built = true;
    }

    void BuildMap()
    {
        for (int i = nodeLayer.childCount - 1; i >= 0; i--) Destroy(nodeLayer.GetChild(i).gameObject);
        for (int i = fxLayer.childCount - 1; i >= 0; i--) Destroy(fxLayer.GetChild(i).gameObject);
        views.Clear();
        focused = null;
        if (web == null) return;

        foreach (ReliquaryNode node in web.nodes) BuildNode(node);
        BuildNavigation();
    }

    void BuildNode(ReliquaryNode node)
    {
        float size = NodeSize(node);
        var rect = PixelUIKit.Rect("Node_" + node.index, nodeLayer);
        rect.anchoredPosition = node.position;
        rect.sizeDelta = new Vector2(size, size);
        var view = new NodeView { node = node, rect = rect, pulseOffset = node.index * 0.7f };
        ConstellationPixelArt.Shape shape = NodeShape(node);
        int texels = ConstellationPixelArt.Texels(size);

        view.halo = PixelUIKit.Image("Halo", rect, ConstellationPixelArt.Glow(ConstellationPixelArt.Texels(size * 2.4f)), Color.clear);
        view.halo.rectTransform.sizeDelta = new Vector2(size * 2.4f, size * 2.4f);
        if (node.type == ReliquaryNodeType.Core || node.type == ReliquaryNodeType.Relic)
        {
            Image outer = PixelUIKit.Image("OuterRing", rect, ConstellationPixelArt.Outline1(ConstellationPixelArt.Texels(size * 1.25f), shape), new Color(1f, 0.85f, 0.6f, 0.35f));
            outer.rectTransform.sizeDelta = new Vector2(size * 1.25f, size * 1.25f);
        }
        view.fill = PixelUIKit.Image("Fill", rect, ConstellationPixelArt.Gem(texels, shape), LockedFill, raycast: true);
        PixelUIKit.Stretch(view.fill.rectTransform);
        view.ring = PixelUIKit.Image("Ring", rect, ConstellationPixelArt.Rim(texels, shape), LockedRing);
        PixelUIKit.Stretch(view.ring.rectTransform);
        float iconSize = node.type == ReliquaryNodeType.Core ? 64f : node.type == ReliquaryNodeType.EssenceCache ? 32f : 48f;
        view.icon = PixelUIKit.Icon("Icon", rect, ReliquaryArt.For(node), iconSize);

        // Bought marker: a green disc with a check mark on the node's lower-right edge.
        if (node.type != ReliquaryNodeType.Core)
        {
            float badgeSize = Mathf.Max(32f, Mathf.Round(size * 0.48f / 4f) * 4f);
            view.badge = PixelUIKit.Image("Bought", rect, ConstellationPixelArt.Gem(ConstellationPixelArt.Texels(badgeSize), ConstellationPixelArt.Shape.Circle), OwnedBadge);
            PixelUIKit.Place(view.badge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.4f, -size * 0.4f), new Vector2(badgeSize, badgeSize));
            Image rim = PixelUIKit.Image("Rim", view.badge.rectTransform, ConstellationPixelArt.Rim(ConstellationPixelArt.Texels(badgeSize), ConstellationPixelArt.Shape.Circle), new Color(0.08f, 0.06f, 0.1f, 1f));
            PixelUIKit.Stretch(rim.rectTransform);
            Image check = PixelUIKit.Icon("Check", view.badge.rectTransform, ReliquaryArt.Check(), badgeSize * 0.9f);
            check.rectTransform.anchoredPosition = Vector2.zero;
            view.badge.enabled = false;
            view.badge.gameObject.SetActive(false);
        }

        view.button = rect.gameObject.AddComponent<Button>();
        view.button.targetGraphic = view.fill;
        view.button.transition = Selectable.Transition.None;
        int index = node.index;
        view.button.onClick.AddListener(() => OnNodeClicked(index));

        float markerSize = size * 1.4f;
        Image marker = PixelUIKit.Image("SelectMarker", rect, ConstellationPixelArt.Brackets(ConstellationPixelArt.Texels(markerSize)), new Color(1f, 0.92f, 0.75f, 1f));
        marker.rectTransform.sizeDelta = new Vector2(markerSize, markerSize);
        marker.enabled = false;

        view.events = rect.gameObject.AddComponent<ReliquaryNodeButton>();
        view.events.Index = index;
        view.events.Focused = OnNodeFocused;
        view.events.Unhovered = OnNodeUnhovered;
        view.events.marker = marker;
        views.Add(view);
    }

    static float NodeSize(ReliquaryNode node)
    {
        switch (node.type)
        {
            case ReliquaryNodeType.Core: return 124f;
            case ReliquaryNodeType.Relic: return 112f;
            case ReliquaryNodeType.Item: return 92f;
            case ReliquaryNodeType.EssenceCache: return 64f;
            default: return 80f;
        }
    }

    static ConstellationPixelArt.Shape NodeShape(ReliquaryNode node)
    {
        switch (node.type)
        {
            case ReliquaryNodeType.Core:
            case ReliquaryNodeType.Relic:
            case ReliquaryNodeType.Item: return ConstellationPixelArt.Shape.Octagon;
            case ReliquaryNodeType.Addon: return ConstellationPixelArt.Shape.Diamond;
            default: return ConstellationPixelArt.Shape.Circle;
        }
    }

    /// <summary>Each direction goes to the best node in a 60° cone, preferring linked nodes.</summary>
    void BuildNavigation()
    {
        Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        foreach (NodeView view in views)
        {
            var picks = new Selectable[4];
            for (int d = 0; d < 4; d++)
            {
                float best = float.MaxValue;
                foreach (NodeView other in views)
                {
                    if (other == view) continue;
                    Vector2 delta = other.node.position - view.node.position;
                    float distance = delta.magnitude;
                    float cos = Vector2.Dot(delta / distance, directions[d]);
                    if (cos < 0.5f) continue;
                    float score = distance * (1f + 2f * (1f - cos)) * (view.node.links.Contains(other.node.index) ? 0.6f : 1f);
                    if (score < best) { best = score; picks[d] = other.button; }
                }
            }
            view.button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = picks[0], selectOnDown = picks[1], selectOnLeft = picks[2], selectOnRight = picks[3],
            };
        }
    }

    void BuildTopBar()
    {
        Image barImage = PixelUIKit.Panel("TopBar", root, PixelUIKit.BarColor, 5f);
        var bar = barImage.rectTransform;
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.offsetMin = new Vector2(-12f, -BAR_HEIGHT);
        bar.offsetMax = new Vector2(12f, 12f);

        var title = PixelUIKit.Text("Title", bar, "THE RELIQUARY", 50f, TextAlignmentOptions.Left, TitleColor);
        title.characterSpacing = 8f;
        PixelUIKit.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 12f), new Vector2(800f, 70f), new Vector2(0f, 0.5f));
        progressText = PixelUIKit.Text("Progress", bar, "", 24f, TextAlignmentOptions.Left, PixelUIKit.QuietText);
        PixelUIKit.Place(progressText.rectTransform, new Vector2(0f, 0.5f), new Vector2(52f, -30f), new Vector2(1000f, 36f), new Vector2(0f, 0.5f));

        backButton = PixelUIKit.Button("BackButton", bar, "Back", Close, new Vector2(200f, 70f));
        PixelUIKit.Place((RectTransform)backButton.transform, new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(200f, 70f), new Vector2(1f, 0.5f));
        inventoryButton = PixelUIKit.Button("InventoryButton", bar, "Inventory", OpenInventory, new Vector2(240f, 70f));
        PixelUIKit.Place((RectTransform)inventoryButton.transform, new Vector2(1f, 0.5f), new Vector2(-260f, 0f), new Vector2(240f, 70f), new Vector2(1f, 0.5f));

        essenceText = PixelUIKit.Text("Essence", bar, "0", 44f, TextAlignmentOptions.Right, ReliquaryText.EssenceColor);
        PixelUIKit.Place(essenceText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-600f, 0f), new Vector2(320f, 70f), new Vector2(1f, 0.5f));
        Image drop = PixelUIKit.Icon("EssenceIcon", bar, ReliquaryArt.EssenceDrop(), 48f);
        PixelUIKit.Place(drop.rectTransform, new Vector2(1f, 0.5f), new Vector2(-532f, 0f), new Vector2(48f, 48f), new Vector2(1f, 0.5f));
    }

    void BuildTabs()
    {
        tabBar = PixelUIKit.Rect("ClassTabs", root);
        tabBar.anchorMin = new Vector2(0f, 1f);
        tabBar.anchorMax = new Vector2(1f, 1f);
        tabBar.pivot = new Vector2(0.5f, 1f);
        tabBar.offsetMin = new Vector2(0f, -(BAR_HEIGHT + TAB_HEIGHT));
        tabBar.offsetMax = new Vector2(0f, -BAR_HEIGHT);
        var layout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 16f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.padding = new RectOffset(0, 0, 10, 4);

        classIds.Clear();
        classIds.AddRange(Reliquary.KnownClasses());
        foreach (string id in classIds)
        {
            string captured = id;
            Button tab = PixelUIKit.Button("Tab_" + id, tabBar, id, () => { if (!busy) ShowClass(captured, animate: true); }, new Vector2(290f, 62f), 28f);
            tabs.Add(tab);
        }
    }

    void BuildTooltip()
    {
        Image panelImage = PixelUIKit.Panel("Tooltip", root, PixelUIKit.PanelColor, 5f, raycast: false);
        var panel = panelImage.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
        panel.anchoredPosition = new Vector2(-40f, HINT_BAR_HEIGHT + 20f);
        panel.sizeDelta = new Vector2(560f, 0f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 22, 24);
        layout.spacing = 10f;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var header = PixelUIKit.Rect("Header", panel);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
        tipIcon = PixelUIKit.Icon("Icon", header, null, 64f);
        PixelUIKit.Place(tipIcon.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(64f, 64f), new Vector2(0f, 0.5f));
        tipTitle = PixelUIKit.Text("Name", header, "", 34f, TextAlignmentOptions.MidlineLeft);
        tipTitle.rectTransform.anchorMin = Vector2.zero;
        tipTitle.rectTransform.anchorMax = Vector2.one;
        tipTitle.rectTransform.offsetMin = new Vector2(80f, 0f);
        tipTitle.rectTransform.offsetMax = Vector2.zero;

        tipSubtitle = PixelUIKit.Text("Kind", panel, "", 21f, TextAlignmentOptions.Left, PixelUIKit.QuietText);
        tipBody = PixelUIKit.Text("Body", panel, "", 25f, TextAlignmentOptions.Left);
        tipStatus = PixelUIKit.Text("Status", panel, "", 22f, TextAlignmentOptions.Left);
        tooltip = panel.gameObject;
        tooltip.SetActive(false);
    }

    void BuildHintBar()
    {
        Image barImage = PixelUIKit.Panel("BottomBar", root, PixelUIKit.BarColor, 5f);
        var bar = barImage.rectTransform;
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(-12f, -12f);
        bar.offsetMax = new Vector2(12f, HINT_BAR_HEIGHT);
        hintText = PixelUIKit.Text("Hint", bar, "", 22f, TextAlignmentOptions.MidlineLeft, PixelUIKit.QuietText);
        hintText.rectTransform.anchorMin = Vector2.zero;
        hintText.rectTransform.anchorMax = Vector2.one;
        hintText.rectTransform.offsetMin = new Vector2(52f, 12f);
        hintText.rectTransform.offsetMax = new Vector2(-640f, -4f);

        prestigeButton = PixelUIKit.Button("PrestigeButton", bar, "Prestige", OnPrestigeClicked, new Vector2(240f, 50f));
        PixelUIKit.Place((RectTransform)prestigeButton.transform, new Vector2(1f, 0.5f), new Vector2(-40f, 6f), new Vector2(240f, 50f), new Vector2(1f, 0.5f));
        paletteButton = PixelUIKit.Button("PaletteButton", bar, "Palette", OnPaletteClicked, new Vector2(260f, 50f));
        PixelUIKit.Place((RectTransform)paletteButton.transform, new Vector2(1f, 0.5f), new Vector2(-300f, 6f), new Vector2(260f, 50f), new Vector2(1f, 0.5f));
    }

    void BuildBanner()
    {
        bannerText = PixelUIKit.Text("Banner", root, "", 52f, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.9f));
        PixelUIKit.Place(bannerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -(BAR_HEIGHT + TAB_HEIGHT + 20f)), new Vector2(1400f, 150f), new Vector2(0.5f, 1f));
        bannerText.outlineWidth = 0.15f;
        bannerText.outlineColor = new Color32(20, 8, 24, 255);
        bannerText.gameObject.SetActive(false);
    }

    void BuildInventory()
    {
        Image dim = PixelUIKit.Image("Inventory", root, null, new Color(0.02f, 0f, 0.03f, 0.75f), raycast: true);
        PixelUIKit.Stretch(dim.rectTransform);
        inventoryPanel = dim.gameObject;
        PixelUIKit.OwnLayer(inventoryPanel, 10);

        Image panel = PixelUIKit.Panel("Panel", dim.rectTransform, PixelUIKit.PanelColor, 6f);
        PixelUIKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 860f));
        var title = PixelUIKit.Text("Title", panel.rectTransform, "INVENTORY", 44f, TextAlignmentOptions.Left, TitleColor);
        title.characterSpacing = 6f;
        PixelUIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -28f), new Vector2(700f, 60f), new Vector2(0f, 1f));
        var note = PixelUIKit.Text("Note", panel.rectTransform, "Shared by every class. Bring them into a run from the Preparation screen after picking a level.", 21f, TextAlignmentOptions.Left, PixelUIKit.QuietText);
        PixelUIKit.Place(note.rectTransform, new Vector2(0f, 1f), new Vector2(42f, -86f), new Vector2(1000f, 32f), new Vector2(0f, 1f));

        var scrollRoot = PixelUIKit.Image("Scroll", panel.rectTransform, null, new Color(0f, 0f, 0f, 0.2f), raycast: true).rectTransform;
        scrollRoot.anchorMin = Vector2.zero;
        scrollRoot.anchorMax = Vector2.one;
        scrollRoot.offsetMin = new Vector2(30f, 120f);
        scrollRoot.offsetMax = new Vector2(-30f, -130f);
        scrollRoot.gameObject.AddComponent<RectMask2D>();
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        inventoryList = PixelUIKit.Rect("List", scrollRoot);
        inventoryList.anchorMin = new Vector2(0f, 1f);
        inventoryList.anchorMax = new Vector2(1f, 1f);
        inventoryList.pivot = new Vector2(0.5f, 1f);
        inventoryList.offsetMin = inventoryList.offsetMax = Vector2.zero;
        var list = inventoryList.gameObject.AddComponent<VerticalLayoutGroup>();
        list.spacing = 8f;
        list.padding = new RectOffset(8, 8, 8, 8);
        list.childControlHeight = list.childControlWidth = true;
        list.childForceExpandHeight = false;
        inventoryList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = inventoryList;
        scroll.viewport = scrollRoot;

        Button close = PixelUIKit.Button("Close", panel.rectTransform, "Close", CloseInventory, new Vector2(240f, 70f));
        PixelUIKit.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(240f, 70f), new Vector2(0.5f, 0f));
        close.navigation = new Navigation { mode = Navigation.Mode.None };
        inventoryPanel.SetActive(false);

        // Gamepad: the right stick scrolls the list.
        scrollRoot.gameObject.AddComponent<GamepadScroll>().scroll = scroll;
    }

    void BuildModal()
    {
        Image dim = PixelUIKit.Image("Modal", root, null, new Color(0f, 0f, 0.02f, 0.7f), raycast: true);
        PixelUIKit.Stretch(dim.rectTransform);
        modal = dim.gameObject;
        PixelUIKit.OwnLayer(modal, 20);
        Image panel = PixelUIKit.Panel("Panel", dim.rectTransform, PixelUIKit.PanelColor, 6f);
        panel.rectTransform.sizeDelta = new Vector2(780f, 400f);
        modalText = PixelUIKit.Text("Message", panel.rectTransform, "", 30f, TextAlignmentOptions.Center);
        PixelUIKit.Place(modalText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 240f), new Vector2(0.5f, 1f));

        Button yes = PixelUIKit.Button("Confirm", panel.rectTransform, "Confirm", () =>
        {
            System.Action confirm = modalConfirm;
            CloseModal();
            confirm?.Invoke();
        }, new Vector2(240f, 76f));
        PixelUIKit.Place((RectTransform)yes.transform, new Vector2(0.5f, 0f), new Vector2(-140f, 40f), new Vector2(240f, 76f), new Vector2(0.5f, 0f));
        Button no = PixelUIKit.Button("Cancel", panel.rectTransform, "Cancel", CloseModal, new Vector2(240f, 76f));
        PixelUIKit.Place((RectTransform)no.transform, new Vector2(0.5f, 0f), new Vector2(140f, 40f), new Vector2(240f, 76f), new Vector2(0.5f, 0f));
        yes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = no, selectOnLeft = no };
        no.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = yes, selectOnRight = yes };
        modal.SetActive(false);
    }

    #endregion
}

/// <summary>Scrolls a ScrollRect with the gamepad's right stick (or left stick when nothing is selectable).</summary>
public class GamepadScroll : MonoBehaviour
{
    public ScrollRect scroll;

    void Update()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null || scroll == null || scroll.content == null) return;
        float y = pad.rightStick.ReadValue().y + pad.dpad.ReadValue().y;
        if (Mathf.Abs(y) < 0.2f) return;
        float height = Mathf.Max(1f, scroll.content.rect.height - ((RectTransform)scroll.transform).rect.height);
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + y * 900f * Time.unscaledDeltaTime / height);
    }
}
