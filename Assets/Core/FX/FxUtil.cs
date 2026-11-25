using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Lightweight effects that need no art assets: pixel circles/rings/squares generated at runtime,
/// fading blasts and telegraph markers, plus loading animation frames from the PixelMobs sheets
/// (they live in Resources/Mob, so any mob can be loaded by name).
/// </summary>
public static class FxUtil
{
    public const string GROUND_LAYER = "Enemy";   // negative order: under enemies, above terrain
    public const string OVERLAY_LAYER = "Player"; // drawn over characters
    const int TEXTURE_SIZE = 32;

    static Sprite circle, ring, square;
    static readonly Dictionary<string, Sprite[]> frameCache = new Dictionary<string, Sprite[]>();

    /// <summary>Filled circle, 1 world unit across at scale 1.</summary>
    public static Sprite Circle => circle != null ? circle : circle = MakeSprite(Shape.Circle);
    /// <summary>Ring outline, 1 world unit across at scale 1.</summary>
    public static Sprite Ring => ring != null ? ring : ring = MakeSprite(Shape.Ring);
    /// <summary>Solid square, 1 world unit across at scale 1.</summary>
    public static Sprite Square => square != null ? square : square = MakeSprite(Shape.Square);

    enum Shape { Circle, Ring, Square }

    static Sprite MakeSprite(Shape shape)
    {
        var texture = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Fx" + shape,
        };
        float center = (TEXTURE_SIZE - 1) / 2f;
        float outer = TEXTURE_SIZE / 2f;
        var pixels = new Color32[TEXTURE_SIZE * TEXTURE_SIZE];
        for (int y = 0; y < TEXTURE_SIZE; y++)
        {
            for (int x = 0; x < TEXTURE_SIZE; x++)
            {
                float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                bool on = shape == Shape.Square
                    || (shape == Shape.Circle && d < outer)
                    || (shape == Shape.Ring && d < outer && d > outer - 3f);
                pixels[y * TEXTURE_SIZE + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, TEXTURE_SIZE, TEXTURE_SIZE), new Vector2(0.5f, 0.5f), TEXTURE_SIZE);
    }

    /// <summary>
    /// Loads a PixelMobs sheet (e.g. "BatA") from Resources/Mob, sorted by frame number.
    /// Optionally returns only frames [first, first + count).
    /// </summary>
    public static Sprite[] LoadMobFrames(string sheet, int first = 0, int count = -1)
    {
        string key = sheet + ":" + first + ":" + count;
        if (frameCache.TryGetValue(key, out Sprite[] cached)) return cached;

        var all = new List<Sprite>(Resources.LoadAll<Sprite>("Mob/" + sheet));
        all.Sort((a, b) => FrameIndex(a.name).CompareTo(FrameIndex(b.name)));
        first = Mathf.Clamp(first, 0, all.Count);
        if (count < 0) count = all.Count - first;
        count = Mathf.Clamp(count, 0, all.Count - first);
        Sprite[] frames = all.GetRange(first, count).ToArray();
        if (frames.Length == 0) Debug.LogWarning("FxUtil: no frames found for mob sheet '" + sheet + "'.");
        frameCache[key] = frames;
        return frames;
    }

    static int FrameIndex(string spriteName)
    {
        Match match = Regex.Match(spriteName, @"(\d+)$");
        return match.Success ? int.Parse(match.Value) : 0;
    }

    /// <summary>Creates a sprite object in the world (not parented).</summary>
    public static SpriteRenderer CreateSprite(string name, Sprite sprite, Vector3 position, float worldSize, Color color,
        string sortingLayer = GROUND_LAYER, int sortingOrder = -10)
    {
        var go = new GameObject(name);
        position.z = 0f;
        go.transform.position = position;
        go.transform.localScale = Vector3.one * worldSize;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    /// <summary>A ground marker showing where an attack will land. Destroy it (or pass a lifetime) when the attack resolves.</summary>
    public static SpriteRenderer Telegraph(Vector3 position, float radius, Color color, float lifetime = -1f)
    {
        SpriteRenderer marker = CreateSprite("Telegraph", Circle, position, radius * 2f, color);
        Color outlineColor = new Color(color.r, color.g, color.b, Mathf.Min(1f, color.a * 3f));
        SpriteRenderer outline = CreateSprite("Outline", Ring, position, radius * 2f, outlineColor, GROUND_LAYER, marker.sortingOrder + 1);
        outline.transform.SetParent(marker.transform, true);
        if (lifetime > 0f) Object.Destroy(marker.gameObject, lifetime);
        return marker;
    }

    /// <summary>An expanding, fading blast (explosions, impacts, pulses).</summary>
    public static void Burst(Vector3 position, float radius, Color color, float duration = 0.3f, bool ringOnly = false)
    {
        SpriteRenderer renderer = CreateSprite("Burst", ringOnly ? Ring : Circle, position, radius * 1.2f, color, OVERLAY_LAYER, 20);
        renderer.gameObject.AddComponent<TimedFade>().Begin(duration, radius * 2f);
    }

    /// <summary>Sets a transform's local scale so its world (lossy) scale is <paramref name="worldScale"/>.</summary>
    public static void SetWorldScale(Transform transform, float worldScale)
    {
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(
            worldScale / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
            worldScale / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)),
            1f);
    }
}
