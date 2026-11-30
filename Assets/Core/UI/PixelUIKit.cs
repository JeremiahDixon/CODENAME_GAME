using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small helpers for building pixel-styled UI in code (the Reliquary screens, run HUD, end screen panel):
/// rects, images, Jersey 10 text, pixel-frame panels and buttons in the shared PixelUIStyle skin.
/// The same look as ConstellationScreen's own helpers.
/// </summary>
public static class PixelUIKit
{
    public static readonly Color PanelColor = new Color(0.16f, 0.12f, 0.22f, 1f);
    public static readonly Color BarColor = new Color(0.1f, 0.07f, 0.14f, 1f);
    public static readonly Color TextColor = new Color(0.93f, 0.9f, 0.97f);
    public static readonly Color QuietText = new Color(0.66f, 0.6f, 0.74f);
    public static readonly Color FallbackButton = new Color(0.45f, 0.3f, 0.55f, 1f);

    public static TMP_FontAsset Font
    {
        get
        {
            PixelUIStyle style = PixelUIStyle.Instance;
            if (style != null && style.font != null) return style.font;
            return TMP_Settings.defaultFontAsset;
        }
    }

    /// <summary>A screen-space overlay canvas scaled like the game's menus (1920×1080 reference).</summary>
    public static Canvas OverlayCanvas(string name, int sortingOrder, bool persistent = false)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (persistent) Object.DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
        return canvas;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
    {
        var image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    /// <summary>A pixel-art icon at a whole multiple of its 16 art pixels.</summary>
    public static Image Icon(string name, Transform parent, Sprite sprite, float size)
    {
        Image image = Image(name, parent, sprite, Color.white);
        image.preserveAspect = true;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        image.enabled = sprite != null;
        return image;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, TextAlignmentOptions alignment, Color? color = null)
    {
        var tmp = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = Font;
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.richText = true;
        tmp.color = color ?? TextColor;
        tmp.raycastTarget = false;
        return tmp;
    }

    /// <summary>A panel with the pixel 9-slice frame.</summary>
    public static Image Panel(string name, Transform parent, Color color, float unitsPerPixel = 5f, bool raycast = true)
    {
        Image image = Image(name, parent, null, color, raycast);
        Frame(image, false, unitsPerPixel);
        return image;
    }

    public static void Frame(Image image, bool rounded, float unitsPerPixel)
    {
        image.sprite = ConstellationPixelArt.Frame(rounded);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.fillCenter = true;
        image.pixelsPerUnitMultiplier = 1f / unitsPerPixel;
    }

    /// <summary>A button in the shared pixel skin (or a tinted frame if the skin hasn't been built).</summary>
    public static Button Button(string name, Transform parent, string label, UnityEngine.Events.UnityAction onClick, Vector2 size, float maxFontSize = 0f)
    {
        Image image = Image(name, parent, null, FallbackButton, raycast: true);
        Frame(image, true, 5f);
        image.rectTransform.sizeDelta = size;
        var button = image.gameObject.AddComponent<Button>();
        if (onClick != null) button.onClick.AddListener(onClick);
        var text = Text("Text", image.rectTransform, label, Mathf.Min(30f, size.y * 0.42f), TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        PixelUI.Style(button, PixelUI.Skin.Blue, size.y, maxFontSize);
        return button;
    }

    /// <summary>
    /// Draws <paramref name="overlay"/> (a modal, picker, popup) in its own sorting layer above the rest of its
    /// canvas. Without it, text from underneath can be batched together with the overlay's own text and show
    /// through it.
    /// </summary>
    public static void OwnLayer(GameObject overlay, int above = 10)
    {
        var canvas = overlay.GetComponent<Canvas>();
        if (canvas == null) canvas = overlay.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        Canvas parent = overlay.transform.parent != null ? overlay.transform.parent.GetComponentInParent<Canvas>() : null;
        canvas.sortingOrder = (parent != null ? parent.sortingOrder : 0) + above;
        if (overlay.GetComponent<GraphicRaycaster>() == null) overlay.AddComponent<GraphicRaycaster>();
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>Plays a UI clip at the player's chosen SFX volume through <paramref name="source"/>.</summary>
    public static void Play(AudioSource source, AudioClip clip, float volume)
    {
        if (source != null && clip != null) source.PlayOneShot(clip, volume * GameSettings.SfxVolume);
    }

    /// <summary>An AudioSource for UI sounds that lives as long as <paramref name="owner"/>.</summary>
    public static AudioSource AudioOn(GameObject owner)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        return source;
    }
}
