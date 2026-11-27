using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game's shared pixel-art button look (Resources/PixelUIStyle): 9-slice button sprites for each state,
/// in a blue (default) and a red (primary action, e.g. Start) skin, plus the pixel font. Built by
/// Tools/CODENAME/Build Pixel UI. Apply it with <see cref="PixelUI.Style"/>.
/// </summary>
[CreateAssetMenu(fileName = "PixelUIStyle", menuName = "Scriptable Objects/Pixel UI Style")]
public class PixelUIStyle : ScriptableObject
{
    [Serializable]
    public class ButtonSkin
    {
        public Sprite normal, highlighted, pressed, disabled;
    }

    public ButtonSkin blue = new ButtonSkin();
    public ButtonSkin red = new ButtonSkin();
    public TMP_FontAsset font;
    public Color textColor = new Color(0.97f, 0.98f, 1f);
    [Tooltip("UI units per art pixel on big buttons (small buttons use fewer so their borders aren't too thick).")]
    public float unitsPerPixel = 6f;

    static PixelUIStyle instance;
    static bool searched;

    /// <summary>The style asset, or null if it hasn't been built.</summary>
    public static PixelUIStyle Instance
    {
        get
        {
            if (instance == null && !searched)
            {
                instance = Resources.Load<PixelUIStyle>("PixelUIStyle");
                searched = true;
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        searched = false;
    }
}

/// <summary>Applies <see cref="PixelUIStyle"/> to buttons, in scenes (via the builder) or built at runtime.</summary>
public static class PixelUI
{
    public enum Skin { Blue, Red }

    /// <summary>
    /// Gives <paramref name="button"/> the pixel sprite for its skin, with sprite-swap states for hover,
    /// press, selection and disabled, and restyles its label (pixel font, auto-sized to fit).
    /// <paramref name="height"/> is the button's height when its RectTransform doesn't know yet
    /// (e.g. sized by a layout group). Returns false if the style asset hasn't been built.
    /// </summary>
    public static bool Style(Button button, Skin skin = Skin.Blue, float height = 0f, float maxFontSize = 0f)
    {
        PixelUIStyle style = PixelUIStyle.Instance;
        if (style == null || button == null) return false;
        PixelUIStyle.ButtonSkin sprites = skin == Skin.Red ? style.red : style.blue;
        if (sprites.normal == null) return false;

        var image = button.targetGraphic as Image ?? button.GetComponent<Image>();
        if (height <= 0f) height = ((RectTransform)button.transform).rect.height;
        if (height <= 0f) height = ((RectTransform)button.transform).sizeDelta.y;
        if (image != null)
        {
            image.sprite = sprites.normal;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.color = Color.white;
            // Smaller buttons get finer pixels so the 4-pixel border doesn't swallow them.
            float unitsPerPixel = height > 0f && height < 80f ? Mathf.Max(3f, height / 16f) : style.unitsPerPixel;
            image.pixelsPerUnitMultiplier = 1f / unitsPerPixel;
            button.targetGraphic = image;
        }

        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = sprites.highlighted,
            selectedSprite = sprites.highlighted,
            pressedSprite = sprites.pressed,
            disabledSprite = sprites.disabled,
        };

        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            if (style.font != null) label.font = style.font;
            label.fontStyle = FontStyles.Normal; // faux bold smears pixel glyphs
            label.color = style.textColor;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = maxFontSize > 0f ? maxFontSize : Mathf.Clamp(height * 0.42f, 14f, 44f);
            // Keep the text inside the border and a little above the shaded bottom edge.
            label.margin = new Vector4(14f, 2f, 14f, Mathf.Clamp(height * 0.08f, 2f, 8f));
            var rt = label.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }
        return true;
    }
}
