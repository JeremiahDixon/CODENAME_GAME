using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates the constellation screen's graphics as low-resolution, point-filtered pixel art so the
/// screen matches the game's pixel asset packs: bevelled star gems, 1-pixel rims, Bayer-dithered glows,
/// corner-bracket selection markers, 9-slice frames, and a pixel canvas for drawing the links.
/// Everything is greyscale where it gets tinted (Image.color multiplies), with black outlines that tinting can't touch.
/// </summary>
public static class ConstellationPixelArt
{
    /// <summary>UI units per art pixel on the star map (at zoom 1), shared by everything drawn on it.</summary>
    public const float PIXEL = 4f;

    public enum Shape { Circle, Diamond, Octagon }

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    static readonly Color32 Outline = new Color32(12, 12, 22, 255);
    static readonly int[,] Bayer4 = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    /// <summary>Art pixels across for something <paramref name="uiSize"/> units wide on the map.</summary>
    public static int Texels(float uiSize) => Mathf.Max(3, Mathf.RoundToInt(uiSize / PIXEL));

    /// <summary>Rounds a map position to the art-pixel grid so effects don't sit between pixels.</summary>
    public static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x / PIXEL) * PIXEL, Mathf.Round(p.y / PIXEL) * PIXEL);

    static float Bayer(int x, int y) => (Bayer4[y & 3, x & 3] + 0.5f) / 16f;

    /// <summary>0 at the centre, 1 at the shape's edge.</summary>
    static float Metric(Shape shape, float dx, float dy, float half)
    {
        float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
        switch (shape)
        {
            case Shape.Diamond: return (ax + ay) / half;
            case Shape.Octagon: return Mathf.Max(Mathf.Max(ax, ay), (ax + ay) * 0.72f) / half;
            default: return Mathf.Sqrt(ax * ax + ay * ay) / half;
        }
    }

    /// <summary>Inside-the-shape mask for an n×n grid.</summary>
    static bool[,] Mask(int n, Shape shape, float scale = 1f)
    {
        var inside = new bool[n, n];
        float half = n * 0.5f * scale;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                inside[x, y] = Metric(shape, x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f, half) <= 1f;
        return inside;
    }

    static bool In(bool[,] mask, int x, int y, int n) => x >= 0 && y >= 0 && x < n && y < n && mask[x, y];

    static bool IsEdge(bool[,] mask, int x, int y, int n) =>
        mask[x, y] && (!In(mask, x - 1, y, n) || !In(mask, x + 1, y, n) || !In(mask, x, y - 1, n) || !In(mask, x, y + 1, n));

    /// <summary>
    /// A bevelled gem: black outline, light top-left, shaded bottom-right. Greyscale, so Image.color tints the face.
    /// </summary>
    public static Sprite Gem(int n, Shape shape)
    {
        return Cached($"gem_{shape}_{n}", () =>
        {
            bool[,] mask = Mask(n, shape);
            var px = new Color32[n * n];
            float half = n * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    if (!mask[x, y]) { px[y * n + x] = Clear; continue; }
                    if (IsEdge(mask, x, y, n)) { px[y * n + x] = Outline; continue; }
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float light = (-dx + dy) / half; // towards the top-left
                    float r = Metric(shape, dx, dy, half);
                    byte v = 205;
                    if (light > 0.55f && r > 0.45f) v = 255;      // highlight crescent
                    else if (light < -0.45f && r > 0.5f) v = 140; // shadow crescent
                    px[y * n + x] = new Color32(v, v, v, 255);
                }
            }
            return Make(px, n, n, Vector4.zero);
        });
    }

    /// <summary>The 1-pixel band just inside a gem's outline: tint it to show a star's state.</summary>
    public static Sprite Rim(int n, Shape shape)
    {
        return Cached($"rim_{shape}_{n}", () =>
        {
            bool[,] mask = Mask(n, shape);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool rim = mask[x, y] && !IsEdge(mask, x, y, n) &&
                        (IsEdgeAt(mask, x - 1, y, n) || IsEdgeAt(mask, x + 1, y, n) || IsEdgeAt(mask, x, y - 1, n) || IsEdgeAt(mask, x, y + 1, n));
                    px[y * n + x] = rim ? new Color32(255, 255, 255, 255) : Clear;
                }
            }
            return Make(px, n, n, Vector4.zero);
        });
    }

    static bool IsEdgeAt(bool[,] mask, int x, int y, int n) => In(mask, x, y, n) && IsEdge(mask, x, y, n);

    /// <summary>A hollow 1-pixel outline of the shape (outer ring on big stars, burst rings).</summary>
    public static Sprite Outline1(int n, Shape shape)
    {
        return Cached($"outline_{shape}_{n}", () =>
        {
            bool[,] mask = Mask(n, shape);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = IsEdge(mask, x, y, n) ? new Color32(255, 255, 255, 255) : Clear;
            return Make(px, n, n, Vector4.zero);
        });
    }

    /// <summary>A round glow, Bayer-dithered instead of smoothly faded.</summary>
    public static Sprite Glow(int n, float falloff = 1.6f)
    {
        return Cached($"glow_{n}_{falloff}", () =>
        {
            var px = new Color32[n * n];
            float half = n * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float r = Metric(Shape.Circle, x + 0.5f - half, y + 0.5f - half, half);
                    float v = r >= 1f ? 0f : Mathf.Pow(1f - r, falloff);
                    px[y * n + x] = v > Bayer(x, y) ? new Color32(255, 255, 255, 255) : Clear;
                }
            }
            return Make(px, n, n, Vector4.zero);
        });
    }

    /// <summary>Four corner brackets: the keyboard/gamepad cursor.</summary>
    public static Sprite Brackets(int n)
    {
        return Cached($"brackets_{n}", () =>
        {
            var px = new Color32[n * n];
            int arm = Mathf.Max(2, n / 4);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool nearX = x < 2 || x >= n - 2, nearY = y < 2 || y >= n - 2;
                    bool inArmX = x < arm || x >= n - arm, inArmY = y < arm || y >= n - arm;
                    bool on = (nearX && inArmY) || (nearY && inArmX);
                    px[y * n + x] = on ? new Color32(255, 255, 255, 255) : Clear;
                }
            }
            return Make(px, n, n, Vector4.zero);
        });
    }

    /// <summary>A 3×3 plus sign: a bright twinkling background star.</summary>
    public static Sprite Plus()
    {
        return Cached("plus", () =>
        {
            var px = new Color32[9];
            for (int i = 0; i < 9; i++) px[i] = (i == 1 || i == 3 || i == 4 || i == 5 || i == 7) ? new Color32(255, 255, 255, 255) : Clear;
            return Make(px, 3, 3, Vector4.zero);
        });
    }

    /// <summary>
    /// Greyscale 9-slice panel/button: black outline, light top-left bevel, dark bottom-right bevel.
    /// Rounded buttons cut the outline's corner pixels. Use Image.Type.Sliced with pixelsPerUnitMultiplier
    /// = 1 / (units per art pixel) to choose how chunky the border is.
    /// </summary>
    public static Sprite Frame(bool rounded)
    {
        return Cached($"frame_{rounded}", () =>
        {
            const int n = 8;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool corner = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                    Color32 c;
                    if (rounded && corner) c = Clear;
                    else if (x == 0 || y == 0 || x == n - 1 || y == n - 1) c = Outline;
                    else if (y == n - 2 || x == 1) c = new Color32(255, 255, 255, 255); // light top/left
                    else if (y == 1 || x == n - 2) c = new Color32(130, 130, 130, 255); // dark bottom/right
                    else c = new Color32(200, 200, 200, 255);
                    px[y * n + x] = c;
                }
            }
            return Make(px, n, n, new Vector4(2, 2, 2, 2));
        });
    }

    static Sprite Cached(string key, System.Func<Sprite> create)
    {
        if (cache.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;
        sprite = create();
        sprite.name = "pixel_" + key;
        cache[key] = sprite;
        return sprite;
    }

    static Sprite Make(Color32[] pixels, int width, int height, Vector4 border)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    /// <summary>
    /// A point-filtered texture covering the map that lines are drawn into pixel by pixel (Bresenham),
    /// so links look hand-drawn instead of like rotated smooth bars.
    /// </summary>
    public class PixelCanvas
    {
        public readonly Texture2D Texture;
        public readonly float Extent;
        readonly int size;
        readonly Color32[] pixels;

        public PixelCanvas(float extent)
        {
            Extent = extent;
            size = Mathf.CeilToInt(extent * 2f / PIXEL);
            pixels = new Color32[size * size];
            Texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }

        public float UiSize => size * PIXEL;

        public void Clear()
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = ConstellationPixelArt.Clear;
        }

        Vector2Int ToTexel(Vector2 p) => new Vector2Int(Mathf.FloorToInt((p.x + Extent) / PIXEL), Mathf.FloorToInt((p.y + Extent) / PIXEL));

        /// <summary>Draws a line; <paramref name="dotted"/> skips every other pair of pixels, <paramref name="thick"/> doubles it.</summary>
        public void Line(Vector2 from, Vector2 to, Color32 colour, bool dotted, bool thick)
        {
            Vector2Int a = ToTexel(from), b = ToTexel(to);
            int dx = Mathf.Abs(b.x - a.x), dy = -Mathf.Abs(b.y - a.y);
            int sx = a.x < b.x ? 1 : -1, sy = a.y < b.y ? 1 : -1;
            int err = dx + dy, step = 0;
            bool steep = -dy > dx;
            int x = a.x, y = a.y;
            while (true)
            {
                if (!dotted || (step / 2) % 2 == 0)
                {
                    Set(x, y, colour);
                    if (thick)
                    {
                        if (steep) Set(x + 1, y, colour);
                        else Set(x, y + 1, colour);
                    }
                }
                step++;
                if (x == b.x && y == b.y) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x += sx; }
                if (e2 <= dx) { err += dx; y += sy; }
            }
        }

        void Set(int x, int y, Color32 colour)
        {
            if (x < 0 || y < 0 || x >= size || y >= size) return;
            pixels[y * size + x] = colour;
        }

        public void Apply()
        {
            Texture.SetPixels32(pixels);
            Texture.Apply();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => cache.Clear();
}
