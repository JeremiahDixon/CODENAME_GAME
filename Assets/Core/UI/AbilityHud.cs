using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cooldown indicators for the player's abilities (class special / melee, dash), bottom-right of the
/// HUD. Each slot shows the icon, a dark sweep that clears as the cooldown runs out, the seconds left,
/// and the bound key; it pops when the ability is ready again. Created when the player spawns and
/// reads <see cref="VSPlayer.Cooldowns"/> every frame.
/// </summary>
public class AbilityHud : MonoBehaviour
{
    const float SLOT_SIZE = 92f;
    const float SLOT_GAP = 18f;
    const float MARGIN_RIGHT = 34f;
    const float MARGIN_BOTTOM = 64f;
    const float READY_POP_SECONDS = 0.25f;

    static readonly Color FrameColor = new Color(0.16f, 0.12f, 0.22f, 0.92f);
    static readonly Color SweepColor = new Color(0f, 0f, 0f, 0.68f);
    static readonly Color KeyColor = new Color(0.93f, 0.9f, 0.97f);
    static readonly Color SecondsColor = new Color(1f, 0.92f, 0.7f);

    static Sprite whiteSprite;

    class Slot
    {
        public AbilityCooldown cooldown;
        public RectTransform root;
        public Image icon, sweep, flash;
        public TextMeshProUGUI seconds, key, fallbackLabel;
        public bool wasReady = true;
        public float pop;
    }

    VSPlayer player;
    RectTransform container;
    readonly List<Slot> slots = new List<Slot>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        GameEvents.PlayerSpawned -= OnPlayerSpawned;
        GameEvents.PlayerSpawned += OnPlayerSpawned;
    }

    static void OnPlayerSpawned(IPlayer spawned)
    {
        if (!(spawned is VSPlayer vs)) return;
        Canvas canvas = PixelUIKit.OverlayCanvas("AbilityHud", -4);
        canvas.gameObject.AddComponent<AbilityHud>().Bind(vs, (RectTransform)canvas.transform);
    }

    void Bind(VSPlayer target, RectTransform root)
    {
        player = target;
        container = PixelUIKit.Rect("Slots", root);
        PixelUIKit.Place(container, new Vector2(1f, 0f), new Vector2(-MARGIN_RIGHT, MARGIN_BOTTOM), new Vector2(400f, SLOT_SIZE + 40f), new Vector2(1f, 0f));
        player.CooldownsChanged += Rebuild;
        InputBindings.Changed += RefreshKeys;
        UIInputMode.Changed += OnDeviceChanged;
        Rebuild();
    }

    void OnDestroy()
    {
        if (player != null) player.CooldownsChanged -= Rebuild;
        InputBindings.Changed -= RefreshKeys;
        UIInputMode.Changed -= OnDeviceChanged;
    }

    void OnDeviceChanged(UIInputMode.Device _) => RefreshKeys();

    void Rebuild()
    {
        foreach (Slot s in slots) Destroy(s.root.gameObject);
        slots.Clear();
        if (player == null) return;

        var ordered = new List<AbilityCooldown>(player.Cooldowns);
        ordered.Sort((a, b) => a.Order.CompareTo(b.Order));

        // Right-aligned: the last ability sits at the right edge.
        for (int i = 0; i < ordered.Count; i++)
        {
            float x = -(ordered.Count - 1 - i) * (SLOT_SIZE + SLOT_GAP);
            slots.Add(BuildSlot(ordered[i], x));
        }
        RefreshKeys();
    }

    Slot BuildSlot(AbilityCooldown cooldown, float x)
    {
        var slot = new Slot { cooldown = cooldown };

        Image frame = PixelUIKit.Panel(cooldown.Label, container, FrameColor, 4f, raycast: false);
        slot.root = frame.rectTransform;
        PixelUIKit.Place(slot.root, new Vector2(1f, 0f), new Vector2(x, 34f), new Vector2(SLOT_SIZE, SLOT_SIZE), new Vector2(1f, 0f));

        slot.icon = PixelUIKit.Icon("Icon", slot.root, cooldown.Icon, 64f);
        PixelUIKit.Place(slot.icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
        if (cooldown.Icon == null)
        {
            // No art: show the ability's initials instead.
            slot.fallbackLabel = PixelUIKit.Text("Initials", slot.root, Initials(cooldown.Label), 34f, TextAlignmentOptions.Center, cooldown.Color);
            PixelUIKit.Stretch(slot.fallbackLabel.rectTransform);
        }

        slot.sweep = PixelUIKit.Image("Sweep", slot.root, WhiteSprite, SweepColor);
        PixelUIKit.Stretch(slot.sweep.rectTransform);
        slot.sweep.rectTransform.offsetMin = new Vector2(6f, 6f);
        slot.sweep.rectTransform.offsetMax = new Vector2(-6f, -6f);
        slot.sweep.type = Image.Type.Filled;
        slot.sweep.fillMethod = Image.FillMethod.Radial360;
        slot.sweep.fillOrigin = (int)Image.Origin360.Top;
        slot.sweep.fillClockwise = false;
        slot.sweep.fillAmount = 0f;

        slot.flash = PixelUIKit.Image("Flash", slot.root, WhiteSprite, new Color(1f, 1f, 1f, 0f));
        PixelUIKit.Stretch(slot.flash.rectTransform);

        slot.seconds = PixelUIKit.Text("Seconds", slot.root, "", 36f, TextAlignmentOptions.Center, SecondsColor);
        PixelUIKit.Stretch(slot.seconds.rectTransform);
        slot.seconds.fontStyle = FontStyles.Bold;
        slot.seconds.outlineWidth = 0.25f;
        slot.seconds.outlineColor = Color.black;

        slot.key = PixelUIKit.Text("Key", slot.root, "", 22f, TextAlignmentOptions.Center, KeyColor);
        slot.key.textWrappingMode = TextWrappingModes.NoWrap;
        slot.key.overflowMode = TextOverflowModes.Overflow;
        PixelUIKit.Place(slot.key.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(SLOT_SIZE + 30f, 28f), new Vector2(0.5f, 1f));
        return slot;
    }

    void RefreshKeys()
    {
        foreach (Slot s in slots)
        {
            string label = InputBindings.ShortLabel(s.cooldown.Action,
                UIInputMode.UsingGamepad ? InputBindings.Scheme.Gamepad : InputBindings.Scheme.KeyboardMouse);
            s.key.text = string.IsNullOrEmpty(label) ? "" : label;
        }
    }

    void Update()
    {
        if (player == null) { Destroy(gameObject); return; }

        foreach (Slot s in slots)
        {
            float remaining = s.cooldown.RemainingSeconds;
            bool ready = remaining <= 0f;

            s.sweep.fillAmount = ready ? 0f : s.cooldown.Fraction;
            s.seconds.text = !ready && remaining >= 1f ? Mathf.CeilToInt(remaining).ToString()
                           : !ready ? remaining.ToString("0.0") : "";
            Color iconTint = ready ? Color.white : new Color(0.65f, 0.65f, 0.7f);
            s.icon.color = iconTint;
            if (s.fallbackLabel != null) s.fallbackLabel.alpha = ready ? 1f : 0.5f;

            if (ready && !s.wasReady) s.pop = READY_POP_SECONDS;
            s.wasReady = ready;

            if (s.pop > 0f) s.pop -= Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(s.pop / READY_POP_SECONDS);
            s.root.localScale = Vector3.one * (1f + 0.14f * p);
            s.flash.color = new Color(1f, 1f, 1f, 0.45f * p);
        }
    }

    static string Initials(string label)
    {
        if (string.IsNullOrEmpty(label)) return "?";
        string[] words = label.Split(' ');
        return words.Length > 1 ? $"{words[0][0]}{words[1][0]}".ToUpperInvariant() : label.Substring(0, Mathf.Min(2, label.Length)).ToUpperInvariant();
    }

    static Sprite WhiteSprite
    {
        get
        {
            if (whiteSprite != null) return whiteSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "AbilityHudWhite" };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return whiteSprite;
        }
    }
}
