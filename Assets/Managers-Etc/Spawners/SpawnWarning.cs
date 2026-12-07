using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The short heads-up before a swarm or ring: a banner near the top of the screen, the threatened
/// screen edge (or all four, for a ring) pulsing red, and a warning tone. Runs on game time, so it
/// pauses with the level-up menu just like the spawn timeline.
/// </summary>
public class SpawnWarning : MonoBehaviour
{
    const float EDGE_THICKNESS = 70f;
    const float PULSE_SPEED = 9f;
    static readonly Color EdgeColor = new Color(0.95f, 0.15f, 0.12f, 1f);
    static readonly Color TextColor = new Color(1f, 0.82f, 0.3f);

    static SpawnWarning instance;

    TextMeshProUGUI label;
    readonly Image[] edges = new Image[4]; // left, right, top, bottom (SpawnSide 1..4)
    SpawnSide side;
    float duration;
    float timeLeft;

    /// <summary>Shows <paramref name="text"/> for <paramref name="seconds"/>, pulsing <paramref name="side"/>
    /// (Random = every edge).</summary>
    public static void Show(string text, SpawnSide side, float seconds)
    {
        if (instance == null) instance = Create();
        instance.Begin(text, side, seconds);
    }

    static SpawnWarning Create()
    {
        Canvas canvas = PixelUIKit.OverlayCanvas("Spawn warning", sortingOrder: 5);
        var warning = canvas.gameObject.AddComponent<SpawnWarning>();
        Transform root = canvas.transform;

        for (int i = 0; i < 4; i++)
        {
            Image edge = PixelUIKit.Image("Edge " + (SpawnSide)(i + 1), root, null, Color.clear);
            RectTransform rt = edge.rectTransform;
            switch ((SpawnSide)(i + 1))
            {
                case SpawnSide.Left: rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 0.5f); rt.sizeDelta = new Vector2(EDGE_THICKNESS, 0f); break;
                case SpawnSide.Right: rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 0.5f); rt.sizeDelta = new Vector2(EDGE_THICKNESS, 0f); break;
                case SpawnSide.Top: rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f); rt.sizeDelta = new Vector2(0f, EDGE_THICKNESS); break;
                default: rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(0f, EDGE_THICKNESS); break;
            }
            rt.anchoredPosition = Vector2.zero;
            edge.sprite = EdgeGradient((SpawnSide)(i + 1));
            warning.edges[i] = edge;
        }

        warning.label = PixelUIKit.Text("Banner", root, "", 64f, TextAlignmentOptions.Center, TextColor);
        PixelUIKit.Place(warning.label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1200f, 90f));
        warning.label.outlineWidth = 0.25f;
        warning.label.outlineColor = new Color32(40, 8, 8, 255);

        canvas.gameObject.SetActive(false);
        return warning;
    }

    void Begin(string text, SpawnSide threatened, float seconds)
    {
        label.text = text;
        side = threatened;
        duration = Mathf.Max(0.1f, seconds);
        timeLeft = duration;
        gameObject.SetActive(true);
        Refresh();
        if (SoundManager.Instance != null && Camera.main != null)
            SoundManager.Instance.PlaySoundEffect(JuiceSfx.Warning, Camera.main.transform.position, 0.5f, 1f);
    }

    void Update()
    {
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f || !GameManager.IsPlaying && Time.timeScale > 0f)
        {
            gameObject.SetActive(false);
            return;
        }
        Refresh();
    }

    void Refresh()
    {
        float elapsed = duration - timeLeft;
        float fadeOut = Mathf.Clamp01(timeLeft / 0.3f);
        float pulse = 0.35f + 0.35f * (0.5f + 0.5f * Mathf.Sin(elapsed * PULSE_SPEED));
        for (int i = 0; i < 4; i++)
        {
            bool lit = side == SpawnSide.Random || (int)side == i + 1;
            Color c = EdgeColor;
            c.a = lit ? pulse * fadeOut : 0f;
            edges[i].color = c;
        }
        float blink = Mathf.Repeat(elapsed, 0.5f) < 0.38f ? 1f : 0.55f;
        label.alpha = blink * fadeOut;
    }

    /// <summary>A white strip that fades from opaque at the screen edge to clear toward the middle.</summary>
    static Sprite EdgeGradient(SpawnSide edge)
    {
        const int size = 32;
        bool horizontal = edge == SpawnSide.Left || edge == SpawnSide.Right;
        var tex = new Texture2D(horizontal ? size : 1, horizontal ? 1 : size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        for (int i = 0; i < size; i++)
        {
            float fromEdge = edge == SpawnSide.Left || edge == SpawnSide.Bottom ? i / (size - 1f) : 1f - i / (size - 1f);
            var color = new Color(1f, 1f, 1f, Mathf.Pow(1f - fromEdge, 1.6f));
            if (horizontal) tex.SetPixel(i, 0, color); else tex.SetPixel(0, i, color);
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
