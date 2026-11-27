using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen star map for the constellation skill tree, opened from the main menu.
/// Everything under this object is built in code from Resources/Constellation the first time it opens.
/// Mouse: drag to pan, scroll to zoom, click to light. Gamepad: left stick moves between stars along
/// the tree, right stick pans, LB/RB (or triggers) zoom, A lights, B back, X respec, Y recentre.
/// </summary>
public class ConstellationScreen : MonoBehaviour
{
    [Tooltip("Pixel font for the whole screen (Tools/CODENAME/Build Constellation makes one from Assets/Fonts/Jersey10).")]
    [SerializeField] TMP_FontAsset font;
    [Tooltip("Multiplies every text size on the screen. The Jersey 10 font asset is already scaled up 1.45x, so leave this at 1.")]
    [SerializeField] float fontScale = 1f;
    [Tooltip("Hidden while the screen is open so gamepad navigation can't reach the menu behind it.")]
    [SerializeField] GameObject[] hideWhileOpen;
    [Tooltip("Selected again when the screen closes (gamepad).")]
    [SerializeField] GameObject returnSelection;
    [SerializeField] float startZoom = 0.6f;
    [Range(0f, 1f)]
    [SerializeField] float sfxVolume = 0.6f;

    // Pixel art palette. Gem and frame sprites are greyscale, so these tint them.
    static readonly Color ButtonColor = new Color(0.62f, 0.4f, 0.24f, 1f);
    static readonly Color ButtonDisabledColor = new Color(0.32f, 0.3f, 0.3f, 1f);
    static readonly Color PanelColor = new Color(0.16f, 0.18f, 0.32f, 0.97f);
    static readonly Color LockedFill = new Color(0.2f, 0.22f, 0.34f, 1f);
    static readonly Color LockedRing = new Color(0.38f, 0.41f, 0.58f, 1f);
    static readonly Color ExcludedFill = new Color(0.34f, 0.13f, 0.15f, 1f);
    static readonly Color ExcludedRing = new Color(0.6f, 0.24f, 0.24f, 1f);
    static readonly Color32 DimLine = new Color32(92, 100, 145, 150);
    static readonly Color32 ReachableLine = new Color32(150, 165, 225, 200);
    static readonly Color GoldColor = new Color(1f, 0.84f, 0.3f);
    static readonly Color DeniedColor = new Color(1f, 0.35f, 0.35f);

    const string MOUSE_HINT = "Drag to pan  ·  Scroll to zoom  ·  Click a star to light it  ·  Esc to go back";
    const string GAMEPAD_HINT = "A  Light   ·   B  Back   ·   X  Respec   ·   Y  Recentre   ·   Right stick  Pan   ·   LB / RB  Zoom";
    const float BEAM_SECONDS = 0.22f;
    const float PUNCH_SECONDS = 0.35f;
    const float SHAKE_SECONDS = 0.35f;
    const float STICK_PAN_SPEED = 1100f;
    const float ZOOM_SPEED = 1.3f;
    const float HINT_BAR_HEIGHT = 62f;

    class StarView
    {
        public StarNode node;
        public RectTransform rect;
        public Button button;
        public ConstellationStarButton events;
        public Image halo, fill, ring, icon;
        public TextMeshProUGUI label;   // on the name layer above all stars, placed where it blocks least
        public Image labelPlate;
        public float pulseOffset;
        public bool available, affordable;
        public float scale = 1f;
        public float punch;      // 1 -> 0 after lighting
        public float shake;      // seconds left of the "denied" shake
        public float revealAt;   // drawn as unlit until this time (the light beam is still travelling)
    }

    class LineView
    {
        public StarNode a, b;
    }

    class DustDot
    {
        public Image image;
        public float baseAlpha, phase, speed;
    }

    readonly List<StarView> stars = new List<StarView>();
    readonly Dictionary<StarNode, StarView> starByNode = new Dictionary<StarNode, StarView>();
    readonly List<LineView> lines = new List<LineView>();
    readonly List<DustDot> dust = new List<DustDot>();

    bool built;
    ConstellationSO tree;
    RectTransform content, fxLayer;
    ConstellationPanZoom panZoom;
    CanvasGroup group;
    AudioSource audioSource;
    Image screenFlash;
    TextMeshProUGUI goldText, progressText, respecLabel, hintText;
    Button respecButton, backButton;
    GameObject tooltip;
    TextMeshProUGUI tipTitle, tipSubtitle, tipFlavor, tipEffects, tipStatus;
    GameObject modal;
    TextMeshProUGUI modalText;
    System.Action modalConfirm;
    StarNode focused;
    ConstellationPixelArt.PixelCanvas lineCanvas;
    float shownGold;
    float goldFlash;
    float hoverSoundBlockedUntil;
    bool gamepadMode;
    bool tooltipOnLeft;

    #region Open / close

    /// <summary>Called by the main menu button.</summary>
    public void Open()
    {
        gameObject.SetActive(true);
        if (!built) Build();
        if (!built) { gameObject.SetActive(false); return; }

        foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(false);
        transform.SetAsLastSibling();
        CloseModal();
        shownGold = CurrentGold;
        Refresh();
        hoverSoundBlockedUntil = Time.unscaledTime + 0.3f;
        Play(ConstellationSfx.Open, 0.8f);
        StartCoroutine(OpenAnimation());

        StarView core = CoreView;
        if (core != null)
        {
            ShowTooltip(core.node);
            UIInputMode.Focus(core.button.gameObject);
        }
    }

    public void Close()
    {
        Play(ConstellationSfx.Close, 0.8f);
        gameObject.SetActive(false);
        foreach (GameObject go in hideWhileOpen) if (go != null) go.SetActive(true);
        UIInputMode.Focus(returnSelection);
    }

    IEnumerator OpenAnimation()
    {
        const float duration = 0.35f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / duration, 3f); // ease out
            group.alpha = k;
            panZoom.SetView(Vector2.zero, Mathf.Lerp(startZoom * 0.75f, startZoom, k));
            yield return null;
        }
        group.alpha = 1f;
        panZoom.SetView(Vector2.zero, startZoom);
    }

    void OnEnable()
    {
        Constellation.Changed += Refresh;
        GameEvents.GoldChanged += OnGoldChanged;
    }

    void OnDisable()
    {
        Constellation.Changed -= Refresh;
        GameEvents.GoldChanged -= OnGoldChanged;
        ClearEffects();
    }

    /// <summary>Coroutines stop when the screen closes, so remove anything they were animating.</summary>
    void ClearEffects()
    {
        if (!built) return;
        for (int i = fxLayer.childCount - 1; i >= 0; i--) Destroy(fxLayer.GetChild(i).gameObject);
        screenFlash.color = Color.clear;
        group.alpha = 1f;
        foreach (StarView view in stars)
        {
            view.revealAt = 0f;
            view.punch = 0f;
            view.shake = 0f;
        }
        Refresh();
    }

    void OnGoldChanged(int gold) => Refresh();

    static int CurrentGold => GameManager.Instance != null ? GameManager.Instance.Gold : 0;

    StarView CoreView => stars.Find(s => s.node.kind == StarKind.Core);

    void Update()
    {
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back)
        {
            if (modal != null && modal.activeSelf) CloseModal();
            else Close();
            return;
        }

        UpdateInputMode();
        if (modal == null || !modal.activeSelf) HandleViewControls();
        // (Re-selecting a star for keyboard/gamepad after mouse use is UIInputMode's job; OnStarFocused
        // tells it which star to resume from.)

        AnimateStars();
        AnimateDust();
        AnimateGold();
        PlaceTooltip(); // the view may have panned the focused star across the middle
    }

    /// <summary>Gamepad: right stick pans, shoulders/triggers zoom, Y recentres, X respecs. Keyboard: +/- zoom, Home recentres.</summary>
    void HandleViewControls()
    {
        float dt = Time.unscaledDeltaTime;
        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude > 0.04f) panZoom.Nudge(-stick * STICK_PAN_SPEED * dt);
            if (pad.rightShoulder.isPressed || pad.rightTrigger.ReadValue() > 0.3f) panZoom.ZoomBy(1f + ZOOM_SPEED * dt);
            if (pad.leftShoulder.isPressed || pad.leftTrigger.ReadValue() > 0.3f) panZoom.ZoomBy(1f / (1f + ZOOM_SPEED * dt));
            if (pad.buttonNorth.wasPressedThisFrame) Recentre();
            if (pad.buttonWest.wasPressedThisFrame) OnRespecClicked();
        }

        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed) panZoom.ZoomBy(1f + ZOOM_SPEED * dt);
            if (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed) panZoom.ZoomBy(1f / (1f + ZOOM_SPEED * dt));
            if (keys.homeKey.wasPressedThisFrame) Recentre();
        }
    }

    void Recentre()
    {
        panZoom.EaseTo(Vector2.zero);
        StarView core = CoreView;
        if (core != null) UIInputMode.Focus(core.button.gameObject);
    }

    /// <summary>Shows gamepad or mouse hints depending on what was used last (tracked by UIInputMode).</summary>
    void UpdateInputMode()
    {
        bool wasGamepad = gamepadMode;
        gamepadMode = UIInputMode.UsingGamepad;
        if (hintText != null && (wasGamepad != gamepadMode || string.IsNullOrEmpty(hintText.text)))
        {
            hintText.text = gamepadMode ? GAMEPAD_HINT : MOUSE_HINT;
            if (focused != null) ShowTooltip(focused); // "click" vs "press A" in the status line
        }
    }

    #endregion

    #region Interaction

    void OnStarClicked(StarNode node)
    {
        if (panZoom.IsDragging) return;
        ShowTooltip(node);
        Constellation.LightCheck check = Constellation.Check(node);
        if (check == Constellation.LightCheck.AlreadyLit) return;
        if (check != Constellation.LightCheck.Ok)
        {
            Deny(node, check);
            return;
        }

        if (node.kind == StarKind.Keystone)
        {
            string others = RivalNames(node);
            string warning = string.IsNullOrEmpty(others) ? "" : $"\n\n<color=#FFB36B>This locks {others} until you respec.</color>";
            OpenModal($"Light <b>{node.displayName}</b> for {node.cost:N0} gold?{warning}", () => Light(node));
        }
        else
        {
            Light(node);
        }
    }

    void Light(StarNode node)
    {
        StarNode from = LitNeighbourNearest(node);
        if (!starByNode.TryGetValue(node, out StarView view)) return;
        // Hold the lit look back until the beam arrives (Refresh runs as soon as the star is lit).
        view.revealAt = Time.unscaledTime + (from != null ? BEAM_SECONDS : 0f);
        if (!Constellation.TryLight(node))
        {
            view.revealAt = 0f;
            return;
        }
        StartCoroutine(LightSequence(view, from));
        ShowTooltip(node);
    }

    StarNode LitNeighbourNearest(StarNode node)
    {
        StarNode best = null;
        float bestDistance = float.MaxValue;
        foreach (StarNode neighbour in tree.Neighbours(node))
        {
            if (!Constellation.IsLit(neighbour)) continue;
            float distance = Vector2.Distance(neighbour.position, node.position);
            if (distance < bestDistance) { best = neighbour; bestDistance = distance; }
        }
        return best;
    }

    void Deny(StarNode node, Constellation.LightCheck check)
    {
        Play(ConstellationSfx.Denied, 0.7f);
        if (starByNode.TryGetValue(node, out StarView view))
        {
            view.shake = SHAKE_SECONDS;
            StartCoroutine(Ring(node.position, StarSize(node.kind), DeniedColor, 1.6f, 0.35f));
        }
        if (check == Constellation.LightCheck.NotEnoughGold) goldFlash = 1f;
    }

    void OnRespecClicked()
    {
        if (!Constellation.CanRespec)
        {
            if (Constellation.LitCount > 0) Play(ConstellationSfx.Denied, 0.7f);
            return;
        }
        int refund = Constellation.RefundValue;
        int fee = Constellation.RespecCost;
        OpenModal($"Unlight all {Constellation.LitCount} stars?\n\nYou get <color=#FFD54A>{refund - fee:N0}</color> gold back " +
                  $"({refund:N0} spent minus the {fee:N0} gold respec fee).", () =>
        {
            var wasLit = stars.FindAll(s => s.node.kind != StarKind.Core && Constellation.IsLit(s.node));
            if (!Constellation.Respec()) return;
            StartCoroutine(RespecCascade(wasLit));
            if (focused != null) ShowTooltip(focused);
        });
    }

    void OnStarFocused(StarNode node, bool fromNavigation)
    {
        ShowTooltip(node);
        if (fromNavigation) panZoom.EaseTo(node.position);
        if (starByNode.TryGetValue(node, out StarView view)) UIInputMode.Remember(view.button.gameObject);
        if (Time.unscaledTime >= hoverSoundBlockedUntil)
        {
            Play(ConstellationSfx.Hover, 0.35f);
            hoverSoundBlockedUntil = Time.unscaledTime + 0.04f;
        }
    }

    /// <summary>
    /// With the mouse, the tooltip only shows while a star is under the pointer, so it doesn't sit over
    /// the map. With a gamepad there's always a selected star, so it stays.
    /// </summary>
    void OnStarUnhovered(StarNode node)
    {
        if (UIInputMode.Navigating || node != focused) return;
        if (modal != null && modal.activeSelf) return;
        tooltip.SetActive(false);
    }

    string RivalNames(StarNode node)
    {
        var names = new List<string>();
        if (string.IsNullOrEmpty(node.exclusiveGroup)) return "";
        foreach (StarNode other in tree.nodes)
            if (other != node && other.exclusiveGroup == node.exclusiveGroup) names.Add($"<b>{other.displayName}</b>");
        return string.Join(" and ", names);
    }

    void Play(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume * sfxVolume * GameSettings.SfxVolume);
    }

    #endregion

    #region Effects

    IEnumerator LightSequence(StarView view, StarNode from)
    {
        Color colour = tree.BranchColor(view.node);
        bool big = view.node.kind == StarKind.Keystone || view.node.kind == StarKind.Mastery;

        if (from != null)
        {
            // A little comet of pixels runs along the link from the lit neighbour.
            const int tail = 4;
            const float px = ConstellationPixelArt.PIXEL;
            var comet = new Image[tail];
            Color head = Color.Lerp(colour, Color.white, 0.6f);
            for (int i = 0; i < tail; i++)
            {
                comet[i] = NewImage("CometFx", fxLayer, null, new Color(head.r, head.g, head.b, 1f - i / (float)tail));
                comet[i].raycastTarget = false;
                float s = (i == 0 ? 3f : 2f) * px;
                comet[i].rectTransform.sizeDelta = new Vector2(s, s);
            }
            for (float t = 0f; t < BEAM_SECONDS; t += Time.unscaledDeltaTime)
            {
                float k = t / BEAM_SECONDS;
                for (int i = 0; i < tail; i++)
                {
                    float ki = Mathf.Clamp01(k * k - i * 0.06f);
                    comet[i].rectTransform.anchoredPosition = ConstellationPixelArt.Snap(Vector2.Lerp(from.position, view.node.position, ki));
                }
                yield return null;
            }
            foreach (Image dot in comet) Destroy(dot.gameObject);
        }

        view.revealAt = 0f;
        RefreshStar(view);
        RedrawLines();

        view.punch = 1f;
        Play(ConstellationSfx.Light(view.node.kind), big ? 1f : 0.8f);
        float size = StarSize(view.node.kind);
        StartCoroutine(Ring(view.node.position, size, colour, big ? 4f : 2.6f, big ? 0.7f : 0.5f));
        if (big) StartCoroutine(Ring(view.node.position, size, Color.white, 2.2f, 0.45f));
        for (int i = 0; i < (big ? 24 : 12); i++) StartCoroutine(Spark(view.node.position, colour, big));
        if (big) StartCoroutine(Flash(colour));
    }

    IEnumerator RespecCascade(List<StarView> wasLit)
    {
        Play(ConstellationSfx.Respec, 0.9f);
        wasLit.Sort((a, b) => b.node.position.sqrMagnitude.CompareTo(a.node.position.sqrMagnitude)); // outside in
        float step = Mathf.Min(0.03f, 0.7f / Mathf.Max(1, wasLit.Count));
        foreach (StarView view in wasLit)
        {
            StartCoroutine(Ring(view.node.position, StarSize(view.node.kind), tree.BranchColor(view.node), 1.8f, 0.45f));
            if (step > 0f) yield return new WaitForSecondsRealtime(step);
        }
    }

    /// <summary>An expanding, fading ring of square pixels on the map (stays crisp at any radius).</summary>
    IEnumerator Ring(Vector2 position, float size, Color colour, float growth, float duration)
    {
        const float px = ConstellationPixelArt.PIXEL;
        int count = Mathf.Clamp(Mathf.RoundToInt(size * growth / 14f), 12, 40);
        var dots = new Image[count];
        for (int i = 0; i < count; i++)
        {
            dots[i] = NewImage("RingFx", fxLayer, null, colour);
            dots[i].raycastTarget = false;
            dots[i].rectTransform.sizeDelta = new Vector2(px * 2f, px * 2f);
        }
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            float eased = 1f - (1f - k) * (1f - k);
            float radius = size * 0.5f * Mathf.Lerp(1f, growth, eased);
            // Fade in visible steps, like a sprite animation.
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
        var dot = NewImage("SparkFx", fxLayer, null, Color.Lerp(colour, Color.white, Random.value * 0.6f));
        dot.raycastTarget = false;
        var rt = dot.rectTransform;
        float size = ConstellationPixelArt.PIXEL * (big && Random.value < 0.4f ? 3f : Random.value < 0.5f ? 2f : 1f);
        rt.sizeDelta = new Vector2(size, size);
        Vector2 velocity = Random.insideUnitCircle.normalized * Random.Range(180f, big ? 520f : 340f);
        float life = Random.Range(0.45f, big ? 0.95f : 0.7f);
        Vector2 p = position;
        Color start = dot.color;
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
        const float duration = 0.35f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / duration;
            screenFlash.color = new Color(colour.r, colour.g, colour.b, 0.08f * k * k);
            yield return null;
        }
        screenFlash.color = Color.clear;
    }

    #endregion

    #region Refresh & animation

    /// <summary>Lit, and not still waiting for its light beam to arrive.</summary>
    bool ShownLit(StarNode node) =>
        Constellation.IsLit(node) && !(starByNode.TryGetValue(node, out StarView view) && Time.unscaledTime < view.revealAt);

    void Refresh()
    {
        if (!built) return;

        int total = 0;
        foreach (StarNode node in tree.nodes) if (node.kind != StarKind.Core) total++;
        progressText.text = $"Stars lit: {Constellation.LitCount} / {total}";

        respecLabel.text = $"Respec ({Constellation.RespecCost:N0})";
        respecButton.interactable = Constellation.CanRespec;
        // The shared pixel button has its own disabled sprite; only the fallback frame needs tinting.
        if (respecButton.transition != Selectable.Transition.SpriteSwap)
            respecButton.targetGraphic.color = Constellation.CanRespec ? ButtonColor : ButtonDisabledColor;

        foreach (StarView view in stars) RefreshStar(view);
        RedrawLines();
        if (focused != null && tooltip.activeSelf) ShowTooltip(focused); // update it, but don't re-show a hidden one
    }

    void RefreshStar(StarView view)
    {
        StarNode node = view.node;
        Color branch = tree.BranchColor(node);
        bool lit = ShownLit(node);
        bool arriving = !lit && Constellation.IsLit(node);
        Constellation.LightCheck check = Constellation.Check(node);
        view.available = arriving || (!lit && (check == Constellation.LightCheck.Ok || check == Constellation.LightCheck.NotEnoughGold));
        view.affordable = arriving || check == Constellation.LightCheck.Ok;

        if (lit)
        {
            view.fill.color = Color.Lerp(branch, Color.black, 0.15f);
            view.ring.color = Color.Lerp(branch, Color.white, 0.55f);
            view.icon.color = Color.white;
            view.halo.enabled = true;
            view.halo.color = new Color(branch.r, branch.g, branch.b, 0.45f);
        }
        else if (check == Constellation.LightCheck.Excluded)
        {
            view.fill.color = ExcludedFill;
            view.ring.color = ExcludedRing;
            view.icon.color = new Color(0.6f, 0.45f, 0.45f, 0.35f);
            view.halo.enabled = false;
        }
        else if (view.available)
        {
            view.fill.color = Color.Lerp(branch, LockedFill, 0.6f);
            view.ring.color = branch;
            view.icon.color = view.affordable ? new Color(0.92f, 0.92f, 0.95f, 1f) : new Color(0.7f, 0.7f, 0.75f, 0.8f);
            view.halo.enabled = view.affordable;
            view.halo.color = new Color(branch.r, branch.g, branch.b, 0.15f);
        }
        else
        {
            view.fill.color = LockedFill;
            view.ring.color = LockedRing;
            view.icon.color = new Color(0.5f, 0.5f, 0.58f, 0.45f);
            view.halo.enabled = false;
        }

        if (view.label != null)
            view.label.color = lit ? Color.Lerp(branch, Color.white, 0.5f) : new Color(0.65f, 0.67f, 0.78f, view.available ? 0.95f : 0.55f);
    }

    /// <summary>
    /// Redraws every link into the pixel canvas: dotted when neither end is lit, solid when one is,
    /// thick and in the branch colour when both are. Brighter links are drawn last so they stay on top.
    /// </summary>
    void RedrawLines()
    {
        if (lineCanvas == null) return;
        lineCanvas.Clear();
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (LineView line in lines)
            {
                bool aLit = ShownLit(line.a), bLit = ShownLit(line.b);
                int state = aLit && bLit ? 2 : aLit || bLit ? 1 : 0;
                if (state != pass) continue;

                Color32 colour;
                if (state == 2)
                {
                    Color c = Color.Lerp(tree.BranchColor(line.a), tree.BranchColor(line.b), 0.5f);
                    colour = new Color(c.r, c.g, c.b, 1f);
                }
                else colour = state == 1 ? ReachableLine : DimLine;

                // Start and stop at the stars' edges so dotted links begin cleanly.
                Vector2 dir = (line.b.position - line.a.position).normalized;
                Vector2 from = line.a.position + dir * StarSize(line.a.kind) * 0.45f;
                Vector2 to = line.b.position - dir * StarSize(line.b.kind) * 0.45f;
                lineCanvas.Line(from, to, colour, dotted: state == 0, thick: state == 2);
            }
        }
        lineCanvas.Apply();
    }

    void AnimateStars()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        float follow = 1f - Mathf.Exp(-14f * dt);
        foreach (StarView view in stars)
        {
            // Grow when hovered/selected, pop when lit.
            float target = view.events.IsHighlighted ? 1.12f : 1f;
            view.scale = Mathf.Lerp(view.scale, target, follow);
            float punch = view.punch * view.punch;
            view.punch = Mathf.Max(0f, view.punch - dt / PUNCH_SECONDS);
            view.rect.localScale = Vector3.one * (view.scale + 0.45f * punch);
            view.halo.rectTransform.localScale = Vector3.one * (1f + 1.2f * punch);

            // Shake when a click is refused.
            Vector2 offset = Vector2.zero;
            if (view.shake > 0f)
            {
                view.shake = Mathf.Max(0f, view.shake - dt);
                // Whole art pixels only, flipping side to side.
                float px = ConstellationPixelArt.PIXEL;
                offset.x = Mathf.Round(Mathf.Sin(t * 70f) * 2.4f * (view.shake / SHAKE_SECONDS)) * px;
            }
            view.rect.anchoredPosition = view.node.position + offset;

            if (ShownLit(view.node))
            {
                // Lit stars breathe slowly, in a few visible steps like a sprite animation.
                Color halo = view.halo.color;
                halo.a = 0.32f + 0.14f * Stepped(Mathf.Sin(t * 1.3f + view.pulseOffset), 3);
                view.halo.color = halo;
            }
            else if (view.available)
            {
                float pulse = Stepped(0.5f + 0.5f * Mathf.Sin(t * 3f + view.pulseOffset), 3);
                Color ring = view.ring.color;
                ring.a = view.affordable ? Mathf.Lerp(0.45f, 1f, pulse) : 0.45f;
                view.ring.color = ring;
                if (view.affordable && view.halo.enabled)
                {
                    Color halo = view.halo.color;
                    halo.a = Mathf.Lerp(0.08f, 0.3f, pulse);
                    view.halo.color = halo;
                }
            }
        }
    }

    /// <summary>Rounds a value to <paramref name="steps"/> levels per unit, for choppy retro animation.</summary>
    static float Stepped(float value, int steps) => Mathf.Round(value * steps) / steps;

    void AnimateDust()
    {
        float t = Time.unscaledTime;
        foreach (DustDot dot in dust)
        {
            Color c = dot.image.color;
            c.a = dot.baseAlpha * Stepped(0.55f + 0.45f * Mathf.Sin(t * dot.speed + dot.phase), 2);
            dot.image.color = c;
        }
    }

    /// <summary>The gold counter rolls towards the real value and flashes red when a star is too expensive.</summary>
    void AnimateGold()
    {
        float dt = Time.unscaledDeltaTime;
        float target = CurrentGold;
        shownGold = Mathf.Abs(target - shownGold) < 1f ? target : Mathf.Lerp(shownGold, target, 1f - Mathf.Exp(-10f * dt));
        goldText.text = $"{Mathf.RoundToInt(shownGold):N0}";
        goldFlash = Mathf.Max(0f, goldFlash - dt / 0.6f);
        goldText.color = Color.Lerp(GoldColor, DeniedColor, goldFlash);
        float wobble = goldFlash > 0f ? Mathf.Sin(Time.unscaledTime * 60f) * 6f * goldFlash : 0f;
        goldText.rectTransform.anchoredPosition = new Vector2(-640f + wobble, 0f);
    }

    #endregion

    #region Tooltip & modal

    void ShowTooltip(StarNode node)
    {
        focused = node;
        tooltip.SetActive(true);
        Color branchColour = tree.BranchColor(node);
        var branch = tree.FindBranch(node.branch);

        tipTitle.text = node.displayName;
        tipTitle.color = Color.Lerp(branchColour, Color.white, 0.3f);
        string kind = node.kind == StarKind.Minor ? "Star" : node.kind.ToString();
        if (node.IsClassStar) tipSubtitle.text = $"{kind}  ·  <color=#FFD54A>{node.requiredClass} only</color>";
        else tipSubtitle.text = branch != null && node.kind != StarKind.Core ? $"{kind}  ·  {branch.displayName}" : kind;

        tipFlavor.gameObject.SetActive(!string.IsNullOrEmpty(node.flavor));
        tipFlavor.text = node.flavor;

        string effects = node.DescribeEffects();
        tipEffects.gameObject.SetActive(!string.IsNullOrEmpty(effects));
        tipEffects.text = effects;

        tipStatus.text = StatusText(node);
        PlaceTooltip();
    }

    /// <summary>
    /// Keeps the tooltip on the opposite side of the screen from the star it describes, so it never covers
    /// that star or its name. On the left it sits above the control hints.
    /// </summary>
    void PlaceTooltip()
    {
        if (focused == null || tooltip == null) return;
        var root = (RectTransform)transform;
        Vector2 local = root.InverseTransformPoint(content.TransformPoint(focused.position));
        const float hysteresis = 80f;
        if (local.x > hysteresis) tooltipOnLeft = true;
        else if (local.x < -hysteresis) tooltipOnLeft = false;

        var rt = (RectTransform)tooltip.transform;
        Vector2 anchor = tooltipOnLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        if (rt.anchorMin == anchor && rt.pivot == anchor) return;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = new Vector2(tooltipOnLeft ? 40f : -40f, HINT_BAR_HEIGHT + 20f); // just above the hint bar
    }

    string StatusText(StarNode node)
    {
        if (node.kind == StarKind.Core) return "<color=#9FB4FF>The heart of the constellation. Always lit.</color>";
        string action = gamepadMode ? "press A to light" : "click to light";
        switch (Constellation.Check(node))
        {
            case Constellation.LightCheck.AlreadyLit:
                return "<color=#7CFF9A>Lit</color>";
            case Constellation.LightCheck.NotConnected:
                return $"<color=#8A8FA8>Light a connected star first.   Cost: {node.cost:N0} gold</color>";
            case Constellation.LightCheck.Excluded:
                return $"<color=#FF6B6B>Locked: you chose {Constellation.BlockedBy(node).displayName}. Respec to switch.</color>";
            case Constellation.LightCheck.ClassLocked:
                return $"<color=#FFB36B>Unlock the {node.requiredClass} to light this.</color>\n<color=#8A8FA8>{Unlocks.ClassRequirementText(node.requiredClass).Replace("\n", "  ·  ")}</color>";
            case Constellation.LightCheck.NotEnoughGold:
                return $"<color=#FFB36B>Cost: {node.cost:N0} gold  (need {node.cost - CurrentGold:N0} more)</color>";
            default:
                string rivals = node.kind == StarKind.Keystone ? RivalNames(node) : "";
                string lockNote = string.IsNullOrEmpty(rivals) ? "" : $"\n<color=#FFB36B>Locks {rivals}</color>";
                return $"<color=#FFD54A>Cost: {node.cost:N0} gold</color>  ·  {action}{lockNote}";
        }
    }

    void OpenModal(string message, System.Action onConfirm)
    {
        modalText.text = message;
        modalConfirm = onConfirm;
        modal.SetActive(true);
        modal.transform.SetAsLastSibling();
        UIInputMode.Focus(modal.GetComponentInChildren<Button>().gameObject);
    }

    void CloseModal()
    {
        if (modal == null || !modal.activeSelf) return;
        modal.SetActive(false);
        modalConfirm = null;
        if (focused != null && starByNode.TryGetValue(focused, out StarView view)) UIInputMode.Focus(view.button.gameObject);
        else UIInputMode.Focus(null);
    }

    #endregion

    #region Build

    void Build()
    {
        tree = Constellation.Tree;
        if (tree == null) return;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var root = (RectTransform)transform;
        Stretch(root);
        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        // Sounds play from an object beside this screen so closing it doesn't cut them off.
        var audioGo = new GameObject("ConstellationAudio", typeof(AudioSource));
        audioGo.transform.SetParent(transform.parent, false);
        audioSource = audioGo.GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        // Backdrop and twinkling pixel stars: mostly single square pixels, a few bright plus-shaped ones.
        Stretch(NewImage("Backdrop", root, null, new Color(0.03f, 0.035f, 0.08f, 0.985f)).rectTransform);
        var dustLayer = NewRect("StarDust", root);
        Stretch(dustLayer);
        var rng = new System.Random(1234);
        for (int i = 0; i < 170; i++)
        {
            bool bright = rng.NextDouble() < 0.12;
            float a = bright ? 0.8f : (float)(0.2 + rng.NextDouble() * 0.45);
            Color tint = rng.NextDouble() < 0.25 ? new Color(1f, 0.92f, 0.75f, a) : new Color(0.78f, 0.84f, 1f, a);
            var dot = NewImage("Dot", dustLayer, bright ? ConstellationPixelArt.Plus() : null, tint);
            dot.raycastTarget = false;
            float size = bright ? 12f : (rng.NextDouble() < 0.3 ? 8f : 4f);
            var rt = dot.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            rt.sizeDelta = new Vector2(size, size);
            dust.Add(new DustDot { image = dot, baseAlpha = a, phase = (float)(rng.NextDouble() * 6.28), speed = (float)(0.6 + rng.NextDouble() * 1.8) });
        }

        // Pannable map.
        var viewportImage = NewImage("Viewport", root, null, new Color(0f, 0f, 0f, 0f));
        var viewport = viewportImage.rectTransform;
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = NewRect("Map", viewport);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.sizeDelta = Vector2.zero;
        panZoom = viewport.gameObject.AddComponent<ConstellationPanZoom>();
        panZoom.content = content;
        panZoom.mapExtent = 1650f;

        var nebulaLayer = NewRect("Nebulae", content);
        var labelLayer = NewRect("BranchLabels", content);
        var lineLayer = NewRect("Lines", content);
        var starLayer = NewRect("Stars", content);
        var nameLayer = NewRect("StarNames", content); // above every star, so no star can cover a name
        fxLayer = NewRect("Effects", content);
        var titleRects = new List<Rect>();

        foreach (ConstellationSO.Branch branch in tree.branches)
        {
            if (!branch.showTitle) continue;
            // Dithered pixel cloud (each art pixel is 10 units: chunkier than the stars, so it reads as background).
            var nebula = NewImage("Nebula_" + branch.id, nebulaLayer, ConstellationPixelArt.Glow(130, 3.2f), new Color(branch.color.r, branch.color.g, branch.color.b, 0.06f));
            nebula.raycastTarget = false;
            nebula.rectTransform.anchoredPosition = branch.labelPosition * 0.6f;
            nebula.rectTransform.sizeDelta = new Vector2(1300f, 1300f);

            var title = NewText("Title_" + branch.id, labelLayer, branch.displayName.ToUpperInvariant(), 64, TextAlignmentOptions.Center);
            title.color = new Color(branch.color.r, branch.color.g, branch.color.b, 0.55f);
            title.characterSpacing = 18f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.anchoredPosition = branch.labelPosition;
            title.rectTransform.sizeDelta = new Vector2(600f, 100f);
            Vector2 titleSize = title.GetPreferredValues(title.text);
            titleRects.Add(new Rect(branch.labelPosition - titleSize * 0.5f, titleSize));
        }

        var drawn = new HashSet<(StarNode, StarNode)>();
        foreach (StarNode node in tree.nodes)
        {
            foreach (StarNode other in tree.Neighbours(node))
            {
                if (drawn.Contains((other, node))) continue;
                drawn.Add((node, other));
                lines.Add(new LineView { a = node, b = other });
            }
        }

        // All links are drawn pixel by pixel into one point-filtered texture under the stars.
        float extent = 0f;
        foreach (StarNode node in tree.nodes) extent = Mathf.Max(extent, Mathf.Abs(node.position.x), Mathf.Abs(node.position.y));
        lineCanvas = new ConstellationPixelArt.PixelCanvas(extent + 200f);
        var lineImage = NewRect("LineCanvas", lineLayer).gameObject.AddComponent<RawImage>();
        lineImage.texture = lineCanvas.Texture;
        lineImage.raycastTarget = false;
        lineImage.rectTransform.sizeDelta = new Vector2(lineCanvas.UiSize, lineCanvas.UiSize);
        // The canvas's (0,0) texel starts at -Extent; offset so map units line up exactly.
        lineImage.rectTransform.pivot = Vector2.zero;
        lineImage.rectTransform.anchoredPosition = new Vector2(-lineCanvas.Extent, -lineCanvas.Extent);

        int index = 0;
        foreach (StarNode node in tree.nodes) BuildStar(starLayer, node, index++);
        BuildNameLabels(nameLayer, titleRects);
        BuildNavigation();

        screenFlash = NewImage("Flash", root, null, Color.clear);
        screenFlash.raycastTarget = false;
        Stretch(screenFlash.rectTransform);

        BuildTopBar(root);
        BuildTooltip(root);
        BuildHint(root);
        BuildModal(root);
        built = true;
    }

    /// <summary>
    /// Explicit gamepad/keyboard navigation: each direction goes to the best star in a 60° cone,
    /// preferring stars that are linked in the tree so the cursor follows the paths.
    /// </summary>
    void BuildNavigation()
    {
        Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        foreach (StarView view in stars)
        {
            var neighbours = tree.Neighbours(view.node);
            var picks = new Selectable[4];
            for (int d = 0; d < directions.Length; d++)
            {
                float bestScore = float.MaxValue;
                foreach (StarView other in stars)
                {
                    if (other == view) continue;
                    Vector2 delta = other.node.position - view.node.position;
                    float distance = delta.magnitude;
                    if (distance < 1f) continue;
                    float cos = Vector2.Dot(delta / distance, directions[d]);
                    if (cos < 0.5f) continue;
                    float score = distance * (1f + 2f * (1f - cos));
                    bool linked = false;
                    foreach (StarNode n in neighbours) if (n == other.node) { linked = true; break; }
                    if (linked) score *= 0.6f;
                    if (score < bestScore) { bestScore = score; picks[d] = other.button; }
                }
            }
            view.button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = picks[0], selectOnDown = picks[1], selectOnLeft = picks[2], selectOnRight = picks[3],
            };
        }
    }

    #region Name labels

    static readonly Color LabelPlateColor = new Color(0.07f, 0.08f, 0.16f, 0.82f);
    const float LABEL_GAP = 6f;

    /// <summary>
    /// Gives every named star (everything but minors) a label on a layer above all stars, on a small
    /// pixel plate. Each label tries 8 spots around its star, at two distances, and keeps the one that
    /// covers the fewest stars, other labels, branch titles and links. Big stars choose first.
    /// </summary>
    void BuildNameLabels(RectTransform layer, List<Rect> titleRects)
    {
        var named = stars.FindAll(s => s.node.kind != StarKind.Minor);
        named.Sort((a, b) => LabelPriority(a.node.kind).CompareTo(LabelPriority(b.node.kind)));
        var placed = new List<Rect>(titleRects);

        foreach (StarView view in named)
        {
            StarNode node = view.node;
            // Plate first so the text draws on top of it.
            view.labelPlate = NewImage("NamePlate_" + node.id, layer, null, LabelPlateColor);
            PixelFrame(view.labelPlate, rounded: true, unitsPerPixel: 2f);
            view.labelPlate.raycastTarget = false;

            var text = NewText("Name_" + node.id, layer, node.displayName, node.kind == StarKind.Core ? 30 : 26, TextAlignmentOptions.Center);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            view.label = text;

            Vector2 textSize = text.GetPreferredValues(node.displayName);
            Vector2 box = new Vector2(Mathf.Ceil(textSize.x) + 14f, Mathf.Ceil(textSize.y) + 2f);
            Rect best = BestLabelRect(node, box, placed);
            placed.Add(best);

            text.rectTransform.anchoredPosition = best.center;
            text.rectTransform.sizeDelta = best.size;
            view.labelPlate.rectTransform.anchoredPosition = best.center;
            view.labelPlate.rectTransform.sizeDelta = best.size;
        }
    }

    static int LabelPriority(StarKind kind)
    {
        switch (kind)
        {
            case StarKind.Core: return 0;
            case StarKind.Keystone: return 1;
            case StarKind.Mastery: return 2;
            case StarKind.Bridge: return 3;
            default: return 4;
        }
    }

    Rect BestLabelRect(StarNode node, Vector2 box, List<Rect> placed)
    {
        // (direction, preference cost): below reads best, then above, sides, diagonals.
        var options = new (Vector2 dir, float pref)[]
        {
            (new Vector2(0f, -1f), 0f), (new Vector2(0f, 1f), 3f),
            (new Vector2(1f, 0f), 5f), (new Vector2(-1f, 0f), 5f),
            (new Vector2(1f, -1f), 7f), (new Vector2(-1f, -1f), 7f),
            (new Vector2(1f, 1f), 8f), (new Vector2(-1f, 1f), 8f),
        };
        float radius = StarSize(node.kind) * 0.5f;
        Rect best = default;
        float bestCost = float.MaxValue;
        // Normal distance, further out, and (last resort, e.g. the boxed-in core) tucked over its own star's rim.
        foreach (float push in new[] { 0f, 26f, -radius * 0.45f })
        {
            foreach (var (dir, pref) in options)
            {
                Vector2 centre;
                if (dir.x == 0f) centre = node.position + new Vector2(0f, dir.y * (radius + LABEL_GAP + push + box.y * 0.5f));
                else if (dir.y == 0f) centre = node.position + new Vector2(dir.x * (radius + LABEL_GAP + push + box.x * 0.5f), 0f);
                else centre = node.position + dir * (radius * 0.72f + push * 0.7f) + new Vector2(dir.x * box.x * 0.5f, dir.y * box.y * 0.5f);

                var rect = new Rect(ConstellationPixelArt.Snap(centre) - box * 0.5f, box);
                float cost = pref + Mathf.Abs(push) * 0.4f + (push < 0f ? 40f : 0f) + LabelCost(rect, node, placed);
                if (cost < bestCost) { bestCost = cost; best = rect; }
            }
        }
        return best;
    }

    /// <summary>How much a label at <paramref name="rect"/> would cover: stars weigh most, then labels/titles, then links.</summary>
    float LabelCost(Rect rect, StarNode owner, List<Rect> placed)
    {
        float cost = 0f;
        foreach (StarView other in stars)
        {
            if (other.node == owner) continue; // its own star only matters via the rim penalty above
            float r = StarSize(other.node.kind) * 0.5f + 4f;
            Vector2 c = other.node.position;
            Vector2 nearest = new Vector2(Mathf.Clamp(c.x, rect.xMin, rect.xMax), Mathf.Clamp(c.y, rect.yMin, rect.yMax));
            float d = Vector2.Distance(nearest, c);
            if (d < r) cost += 120f + (r - d) * 2f;
        }
        foreach (Rect other in placed)
        {
            if (!other.Overlaps(rect)) continue;
            float w = Mathf.Min(rect.xMax, other.xMax) - Mathf.Max(rect.xMin, other.xMin);
            float h = Mathf.Min(rect.yMax, other.yMax) - Mathf.Max(rect.yMin, other.yMin);
            cost += 100f + w * h / 50f;
        }
        foreach (LineView line in lines)
        {
            if (!SegmentHitsRect(line.a.position, line.b.position, rect)) continue;
            bool own = line.a == owner || line.b == owner;
            cost += own ? 6f : 12f;
        }
        return cost;
    }

    /// <summary>True if the segment a-b passes through the rectangle (Liang–Barsky clipping).</summary>
    static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect rect)
    {
        float t0 = 0f, t1 = 1f;
        Vector2 d = b - a;
        float[] p = { -d.x, d.x, -d.y, d.y };
        float[] q = { a.x - rect.xMin, rect.xMax - a.x, a.y - rect.yMin, rect.yMax - a.y };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Approximately(p[i], 0f))
            {
                if (q[i] < 0f) return false;
                continue;
            }
            float t = q[i] / p[i];
            if (p[i] < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
        }
        return true;
    }

    #endregion

    void BuildStar(RectTransform parent, StarNode node, int index)
    {
        float size = StarSize(node.kind);
        var rect = NewRect("Star_" + node.id, parent);
        rect.anchoredPosition = node.position;
        rect.sizeDelta = new Vector2(size, size);

        var view = new StarView { node = node, rect = rect, pulseOffset = index * 0.7f };
        ConstellationPixelArt.Shape shape = StarShape(node.kind);
        int texels = ConstellationPixelArt.Texels(size);

        view.halo = NewImage("Halo", rect, ConstellationPixelArt.Glow(ConstellationPixelArt.Texels(size * 2.4f)), Color.clear);
        view.halo.raycastTarget = false;
        view.halo.rectTransform.sizeDelta = new Vector2(size * 2.4f, size * 2.4f);

        if (node.kind == StarKind.Keystone || node.kind == StarKind.Core || node.kind == StarKind.Mastery)
        {
            float outerSize = size * 1.25f;
            var outer = NewImage("OuterRing", rect, ConstellationPixelArt.Outline1(ConstellationPixelArt.Texels(outerSize), shape), new Color(1f, 1f, 1f, 0.3f));
            outer.raycastTarget = false;
            outer.rectTransform.sizeDelta = new Vector2(outerSize, outerSize);
        }

        view.fill = NewImage("Fill", rect, ConstellationPixelArt.Gem(texels, shape), LockedFill);
        Stretch(view.fill.rectTransform);

        view.ring = NewImage("Ring", rect, ConstellationPixelArt.Rim(texels, shape), LockedRing);
        view.ring.raycastTarget = false;
        Stretch(view.ring.rectTransform);

        // Icons are 16-pixel art: draw them at a whole multiple so their pixels stay even.
        view.icon = NewImage("Icon", rect, node.icon, Color.white);
        view.icon.raycastTarget = false;
        view.icon.preserveAspect = true;
        float iconSize = IconSize(node.kind);
        view.icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
        if (node.icon == null) view.icon.enabled = false;

        view.button = rect.gameObject.AddComponent<Button>();
        view.button.targetGraphic = view.fill;
        view.button.transition = Selectable.Transition.None;
        view.button.onClick.AddListener(() => OnStarClicked(node));


        // Selection marker for gamepad/keyboard: pixel corner brackets that show while selected.
        float markerSize = size * 1.4f;
        var marker = NewImage("SelectMarker", rect, ConstellationPixelArt.Brackets(ConstellationPixelArt.Texels(markerSize)), new Color(1f, 0.95f, 0.7f, 1f));
        marker.raycastTarget = false;
        marker.rectTransform.sizeDelta = new Vector2(markerSize, markerSize);
        marker.enabled = false;

        view.events = rect.gameObject.AddComponent<ConstellationStarButton>();
        view.events.Node = node;
        view.events.Focused = OnStarFocused;
        view.events.Unhovered = OnStarUnhovered;
        view.events.marker = marker;

        stars.Add(view);
        starByNode[node] = view;
    }

    // Sizes are multiples of the art pixel (4 units) so every star's pixels match.
    static float StarSize(StarKind kind)
    {
        switch (kind)
        {
            case StarKind.Core: return 140f;
            case StarKind.Keystone: return 128f;
            case StarKind.Mastery: return 104f;
            case StarKind.Notable:
            case StarKind.Bridge: return 96f;
            default: return 72f;
        }
    }

    /// <summary>16-pixel icons at 3x on small stars, 4x (matching the 4-unit art pixel) on big ones, 5x on the core.</summary>
    static float IconSize(StarKind kind)
    {
        switch (kind)
        {
            case StarKind.Core: return 80f;
            case StarKind.Minor: return 48f;
            default: return 64f;
        }
    }

    /// <summary>Keystones are diamonds and Masteries octagons, so the big choices stand out at a glance.</summary>
    static ConstellationPixelArt.Shape StarShape(StarKind kind)
    {
        switch (kind)
        {
            case StarKind.Keystone: return ConstellationPixelArt.Shape.Diamond;
            case StarKind.Mastery: return ConstellationPixelArt.Shape.Octagon;
            default: return ConstellationPixelArt.Shape.Circle;
        }
    }

    void BuildTopBar(RectTransform root)
    {
        var barImage = NewImage("TopBar", root, null, new Color(0.08f, 0.09f, 0.18f, 0.96f));
        PixelFrame(barImage, rounded: false, unitsPerPixel: 5f);
        var bar = barImage.rectTransform;
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        // Overhang the screen edges so only the bottom border shows.
        bar.offsetMin = new Vector2(-12f, -114f);
        bar.offsetMax = new Vector2(12f, 12f);

        var title = NewText("Title", bar, "THE CONSTELLATION", 50, TextAlignmentOptions.Left);
        title.characterSpacing = 8f;
        title.color = new Color(0.85f, 0.88f, 1f);
        Anchor(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 12f), new Vector2(800f, 70f), new Vector2(0f, 0.5f));

        progressText = NewText("Progress", bar, "", 24, TextAlignmentOptions.Left);
        progressText.color = new Color(0.6f, 0.64f, 0.8f);
        Anchor(progressText.rectTransform, new Vector2(0f, 0.5f), new Vector2(52f, -30f), new Vector2(600f, 36f), new Vector2(0f, 0.5f));

        backButton = NewButton("BackButton", bar, "Back", Close);
        Anchor((RectTransform)backButton.transform, new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(200f, 70f), new Vector2(1f, 0.5f));
        ApplySharedSkin(backButton);

        respecButton = NewButton("RespecButton", bar, "Respec", OnRespecClicked);
        respecLabel = respecButton.GetComponentInChildren<TextMeshProUGUI>();
        Anchor((RectTransform)respecButton.transform, new Vector2(1f, 0.5f), new Vector2(-260f, 0f), new Vector2(260f, 70f), new Vector2(1f, 0.5f));
        ApplySharedSkin(respecButton);

        goldText = NewText("Gold", bar, "0", 44, TextAlignmentOptions.Right);
        goldText.color = GoldColor;
        Anchor(goldText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-640f, 0f), new Vector2(320f, 70f), new Vector2(1f, 0.5f));

        if (tree.goldIcon != null)
        {
            var coin = NewImage("GoldIcon", bar, tree.goldIcon, Color.white);
            coin.preserveAspect = true;
            Anchor(coin.rectTransform, new Vector2(1f, 0.5f), new Vector2(-570f, 0f), new Vector2(56f, 56f), new Vector2(1f, 0.5f));
        }
    }

    void BuildTooltip(RectTransform root)
    {
        var panelImage = NewImage("Tooltip", root, null, PanelColor);
        PixelFrame(panelImage, rounded: false, unitsPerPixel: 5f);
        panelImage.raycastTarget = false;
        var panel = panelImage.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
        panel.anchoredPosition = new Vector2(-40f, HINT_BAR_HEIGHT + 20f);
        panel.sizeDelta = new Vector2(560f, 0f);

        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 22, 24);
        layout.spacing = 10f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        tipTitle = NewText("Name", panel, "", 36, TextAlignmentOptions.Left);
        tipSubtitle = NewText("Kind", panel, "", 20, TextAlignmentOptions.Left);
        tipSubtitle.color = new Color(0.6f, 0.63f, 0.78f);
        tipFlavor = NewText("Flavor", panel, "", 22, TextAlignmentOptions.Left);
        tipFlavor.color = new Color(0.72f, 0.74f, 0.85f);
        tipEffects = NewText("Effects", panel, "", 27, TextAlignmentOptions.Left);
        tipEffects.color = new Color(0.92f, 0.93f, 1f);
        tipStatus = NewText("Status", panel, "", 23, TextAlignmentOptions.Left);
        foreach (var text in new[] { tipTitle, tipSubtitle, tipFlavor, tipEffects, tipStatus }) text.raycastTarget = false;
        tooltip = panel.gameObject;
        tooltip.SetActive(false);
    }

    void BuildHint(RectTransform root)
    {
        // A bottom bar to match the top one, so the hints never sit on top of stars or their names.
        var barImage = NewImage("BottomBar", root, null, new Color(0.08f, 0.09f, 0.18f, 0.96f));
        PixelFrame(barImage, rounded: false, unitsPerPixel: 5f);
        barImage.raycastTarget = true; // clicks on the bar don't fall through to stars hidden under it
        var bar = barImage.rectTransform;
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        // Overhang the screen edges so only the top border shows.
        bar.offsetMin = new Vector2(-12f, -12f);
        bar.offsetMax = new Vector2(12f, HINT_BAR_HEIGHT);

        hintText = NewText("Hint", bar, MOUSE_HINT, 22, TextAlignmentOptions.MidlineLeft);
        hintText.color = new Color(0.6f, 0.63f, 0.78f, 1f);
        hintText.raycastTarget = false;
        hintText.rectTransform.anchorMin = Vector2.zero;
        hintText.rectTransform.anchorMax = Vector2.one;
        hintText.rectTransform.offsetMin = new Vector2(52f, 12f);
        hintText.rectTransform.offsetMax = new Vector2(-40f, -4f);
    }

    void BuildModal(RectTransform root)
    {
        var dim = NewImage("Modal", root, null, new Color(0f, 0f, 0.02f, 0.7f));
        Stretch(dim.rectTransform);
        modal = dim.gameObject;

        var panelImage = NewImage("Panel", dim.rectTransform, null, PanelColor);
        PixelFrame(panelImage, rounded: false, unitsPerPixel: 6f);
        var panel = panelImage.rectTransform;
        panel.sizeDelta = new Vector2(760f, 380f);

        modalText = NewText("Message", panel, "", 30, TextAlignmentOptions.Center);
        modalText.color = new Color(0.9f, 0.92f, 1f);
        Anchor(modalText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(680f, 220f), new Vector2(0.5f, 1f));

        var yes = NewButton("Confirm", panel, "Confirm", () =>
        {
            System.Action confirm = modalConfirm;
            CloseModal();
            confirm?.Invoke();
        });
        Anchor((RectTransform)yes.transform, new Vector2(0.5f, 0f), new Vector2(-140f, 40f), new Vector2(240f, 76f), new Vector2(0.5f, 0f));
        ApplySharedSkin(yes);
        var no = NewButton("Cancel", panel, "Cancel", CloseModal);
        Anchor((RectTransform)no.transform, new Vector2(0.5f, 0f), new Vector2(140f, 40f), new Vector2(240f, 76f), new Vector2(0.5f, 0f));
        ApplySharedSkin(no);
        // Keyboard/gamepad stay inside the dialog: the two buttons only lead to each other.
        yes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = no, selectOnLeft = no };
        no.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = yes, selectOnRight = yes };
        modal.SetActive(false);
    }

    #endregion

    #region UI helpers

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var rt = NewRect(name, parent);
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        return image;
    }

    TextMeshProUGUI NewText(string name, Transform parent, string text, float size, TextAlignmentOptions alignment)
    {
        var rt = NewRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size * fontScale;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.richText = true;
        return tmp;
    }

    Button NewButton(string name, Transform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        var image = NewImage(name, parent, null, ButtonColor);
        PixelFrame(image, rounded: true, unitsPerPixel: 5f);
        var button = image.gameObject.AddComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f);
        colors.selectedColor = new Color(1.3f, 1.25f, 1.15f);
        button.colors = colors;
        button.onClick.AddListener(onClick);
        var text = NewText("Text", image.rectTransform, label, 30, TextAlignmentOptions.Center);
        text.color = new Color(1f, 0.95f, 0.85f);
        Stretch(text.rectTransform);
        return button;
    }

    /// <summary>
    /// Switches a button to the game's shared pixel button (Resources/PixelUIStyle), matching the menu buttons.
    /// Call after sizing it. Keeps the tinted frame from <see cref="NewButton"/> if the style hasn't been built.
    /// </summary>
    static void ApplySharedSkin(Button button, PixelUI.Skin skin = PixelUI.Skin.Blue)
    {
        PixelUI.Style(button, skin, ((RectTransform)button.transform).sizeDelta.y);
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>Gives an Image the pixel 9-slice frame, with each art pixel <paramref name="unitsPerPixel"/> UI units wide.</summary>
    static void PixelFrame(Image image, bool rounded, float unitsPerPixel)
    {
        image.sprite = ConstellationPixelArt.Frame(rounded);
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        // Sprites are 100 pixels per unit, like the canvas, so 1 art pixel = 1 UI unit at multiplier 1.
        image.pixelsPerUnitMultiplier = 1f / unitsPerPixel;
    }

    #endregion
}
