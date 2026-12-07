using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The run's Reliquary HUD, built in code when a run starts: the burning candle and the brought item
/// with its charge pips (bottom-left), plus short announcements ("Blood Moon burns") at the top.
/// It also drives <see cref="RunSession.Tick"/>, and dies with the gameplay scene.
/// </summary>
public class RunHud : MonoBehaviour
{
    const float ANNOUNCE_SECONDS = 3.6f;
    const float SLIDE_SECONDS = 0.25f;

    public static RunHud Instance { get; private set; }

    static readonly Queue<(string title, string body)> pending = new Queue<(string, string)>();

    RectTransform announcePanel;
    TextMeshProUGUI announceText;
    float announceTimer = -1f;

    RectTransform itemPanel;
    Image itemIcon;
    TextMeshProUGUI itemName, itemHint;
    readonly List<Image> pips = new List<Image>();
    float itemFlash;
    bool itemPassive = true;
    Image candleGlow;
    AudioSource audioSource;

    public static void Create(CandleDef candle, ItemDef item)
    {
        if (Instance != null) Destroy(Instance.gameObject);
        pending.Clear();
        Canvas canvas = PixelUIKit.OverlayCanvas("RunHud", -5);
        Instance = canvas.gameObject.AddComponent<RunHud>();
        Instance.Build((RectTransform)canvas.transform, candle, item);
    }

    /// <summary>Queues a two-line banner at the top of the screen.</summary>
    public static void Announce(string title, string body)
    {
        pending.Enqueue((title, body));
    }

    void Build(RectTransform root, CandleDef candle, ItemDef item)
    {
        audioSource = PixelUIKit.AudioOn(gameObject);

        // Banners draw above every other HUD and menu.
        var bannerLayer = PixelUIKit.Rect("Banners", root);
        PixelUIKit.Stretch(bannerLayer);
        var bannerCanvas = bannerLayer.gameObject.AddComponent<Canvas>();
        bannerCanvas.overrideSorting = true;
        bannerCanvas.sortingOrder = 400;
        Image panel = PixelUIKit.Panel("Announcement", bannerLayer, new Color(0.12f, 0.08f, 0.16f, 0.94f), 5f, raycast: false);
        announcePanel = panel.rectTransform;
        PixelUIKit.Place(announcePanel, new Vector2(0.5f, 1f), new Vector2(0f, 200f), new Vector2(980f, 110f), new Vector2(0.5f, 1f));
        announceText = PixelUIKit.Text("Text", announcePanel, "", 30f, TextAlignmentOptions.Center);
        PixelUIKit.Stretch(announceText.rectTransform);
        announceText.margin = new Vector4(24f, 8f, 24f, 10f);
        announcePanel.gameObject.SetActive(false);

        float y = 150f;
        if (item != null)
        {
            Image frame = PixelUIKit.Panel("Item", root, new Color(0.1f, 0.07f, 0.14f, 0.86f), 4f, raycast: false);
            itemPanel = frame.rectTransform;
            PixelUIKit.Place(itemPanel, Vector2.zero, new Vector2(28f, y), new Vector2(330f, 96f));
            itemIcon = PixelUIKit.Icon("Icon", itemPanel, ReliquaryArt.Item(item), 64f);
            PixelUIKit.Place(itemIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
            itemName = PixelUIKit.Text("Name", itemPanel, item.displayName, 24f, TextAlignmentOptions.TopLeft);
            PixelUIKit.Place(itemName.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -10f), new Vector2(226f, 30f), new Vector2(0f, 1f));
            // Long names ("Lantern of Gathering") shrink to one line instead of wrapping onto the pips.
            itemName.textWrappingMode = TextWrappingModes.NoWrap;
            itemName.enableAutoSizing = true;
            itemName.fontSizeMin = 14f;
            itemName.fontSizeMax = 24f;
            itemName.overflowMode = TextOverflowModes.Ellipsis;
            itemHint = PixelUIKit.Text("Hint", itemPanel, "", 18f, TextAlignmentOptions.BottomRight, PixelUIKit.QuietText);
            PixelUIKit.Place(itemHint.rectTransform, new Vector2(1f, 0f), new Vector2(-12f, 10f), new Vector2(120f, 26f), new Vector2(1f, 0f));
            y += 108f;
        }

        if (candle != null)
        {
            Image frame = PixelUIKit.Panel("Candle", root, new Color(0.1f, 0.07f, 0.14f, 0.86f), 4f, raycast: false);
            var rt = frame.rectTransform;
            PixelUIKit.Place(rt, Vector2.zero, new Vector2(28f, y), new Vector2(330f, 64f));
            candleGlow = PixelUIKit.Image("Glow", rt, ConstellationPixelArt.Glow(16, 1.4f), new Color(candle.color.r, candle.color.g, candle.color.b, 0.35f));
            PixelUIKit.Place(candleGlow.rectTransform, new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
            Image icon = PixelUIKit.Icon("Icon", rt, ReliquaryArt.Candle(candle.color), 48f);
            PixelUIKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(48f, 48f), new Vector2(0f, 0.5f));
            var name = PixelUIKit.Text("Name", rt, candle.displayName, 24f, TextAlignmentOptions.MidlineLeft, Color.Lerp(candle.color, Color.white, 0.4f));
            PixelUIKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(250f, 50f), new Vector2(0f, 0.5f));
            PixelUIKit.Play(audioSource, ConstellationSfx.Light(StarKind.Notable), 0.6f);
        }
    }

    /// <summary>Called by the item controller whenever its charges change.</summary>
    public void SetCharges(int left, int max, bool passive)
    {
        if (itemPanel == null) return;
        foreach (Image pip in pips) if (pip != null) Destroy(pip.gameObject);
        pips.Clear();
        itemPassive = passive;
        RefreshItemHint();
        if (passive) return;
        // Pips get their own row between the name (top) and the hint (bottom-right), and squeeze
        // together when an item has many charges so they never run into either.
        const float rowLeft = 96f, rowWidth = 220f, pipSize = 14f, rowY = 42f;
        float step = max > 1 ? Mathf.Min(22f, (rowWidth - pipSize) / (max - 1)) : 0f;
        float size = Mathf.Min(pipSize, Mathf.Max(6f, step - 3f));
        if (max <= 1) size = pipSize;
        for (int i = 0; i < max; i++)
        {
            Image pip = PixelUIKit.Image("Pip", itemPanel, null, i < left ? new Color(1f, 0.82f, 0.35f) : new Color(0.3f, 0.26f, 0.34f));
            PixelUIKit.Place(pip.rectTransform, new Vector2(0f, 0f), new Vector2(rowLeft + i * step, rowY), new Vector2(size, size));
            pips.Add(pip);
        }
        itemFlash = 1f;
    }

    /// <summary>Shows the current Use Item key, for the device in use (and after a rebind).</summary>
    void RefreshItemHint()
    {
        if (itemHint == null) return;
        itemHint.text = itemPassive ? "Passive" : InputBindings.Prompt("Interact");
    }

    void RefreshItemHint(UIInputMode.Device _) => RefreshItemHint();

    void OnEnable()
    {
        UIInputMode.Changed += RefreshItemHint;
        InputBindings.Changed += RefreshItemHint;
    }

    void OnDisable()
    {
        UIInputMode.Changed -= RefreshItemHint;
        InputBindings.Changed -= RefreshItemHint;
    }

    /// <summary>Feedback when the use button is pressed with no charges left.</summary>
    public void Denied()
    {
        if (itemPanel == null) return;
        itemFlash = -1f;
        PixelUIKit.Play(audioSource, ConstellationSfx.Denied, 0.5f);
    }

    void Update()
    {
        if (GameManager.IsPlaying) RunSession.Tick(Time.deltaTime);
        UpdateAnnouncements();

        if (itemPanel != null)
        {
            // A brief pop when charges change, a red shake when empty.
            float dt = Time.unscaledDeltaTime;
            float scale = 1f;
            Vector2 offset = Vector2.zero;
            if (itemFlash > 0f) { scale = 1f + 0.08f * itemFlash; itemFlash = Mathf.Max(0f, itemFlash - dt * 4f); }
            else if (itemFlash < 0f) { offset.x = Mathf.Sin(Time.unscaledTime * 70f) * 6f * -itemFlash; itemFlash = Mathf.Min(0f, itemFlash + dt * 3f); }
            itemPanel.localScale = Vector3.one * scale;
            itemPanel.anchoredPosition = new Vector2(28f, 150f) + offset;
        }
        if (candleGlow != null)
        {
            Color c = candleGlow.color;
            c.a = 0.25f + 0.15f * Mathf.Round((0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f)) * 3f) / 3f;
            candleGlow.color = c;
        }
    }

    void UpdateAnnouncements()
    {
        if (announceTimer < 0f)
        {
            if (pending.Count == 0) return;
            var (title, body) = pending.Dequeue();
            announceText.text = $"<size=120%>{title}</size>\n<color=#C9BEDB><size=80%>{body}</size></color>";
            announcePanel.gameObject.SetActive(true);
            announceTimer = 0f;
        }

        announceTimer += Time.unscaledDeltaTime;
        float t = Mathf.Min(announceTimer / SLIDE_SECONDS, 1f, (ANNOUNCE_SECONDS - announceTimer) / SLIDE_SECONDS);
        float shown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        announcePanel.anchoredPosition = new Vector2(0f, Mathf.Lerp(130f, -150f, shown));
        if (announceTimer >= ANNOUNCE_SECONDS)
        {
            announceTimer = -1f;
            announcePanel.gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        pending.Clear();
    }
}
