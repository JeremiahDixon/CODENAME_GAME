using UnityEngine;

/// <summary>The pulsing golden glow under an elite enemy (see Enemy.MakeElite).</summary>
public class EliteAura : MonoBehaviour
{
    static Sprite glow;
    static Material unlit;

    SpriteRenderer sr;

    public static EliteAura Attach(Enemy enemy, SpriteRenderer body)
    {
        var go = new GameObject("Elite aura");
        go.transform.SetParent(enemy.transform, false);
        var aura = go.AddComponent<EliteAura>();
        aura.sr = go.AddComponent<SpriteRenderer>();
        aura.sr.sprite = Glow();
        // Unlit, so the glow reads even in the dark levels' 2D lighting.
        if (unlit == null) { Shader shader = Shader.Find("Sprites/Default"); if (shader != null) unlit = new Material(shader); }
        if (unlit != null) aura.sr.sharedMaterial = unlit;
        if (body != null)
        {
            aura.sr.sortingLayerID = body.sortingLayerID;
            aura.sr.sortingOrder = body.sortingOrder - 1;
            // Sized to the body's sprite, in the enemy's local space (its scale already applies).
            Vector2 size = body.sprite != null ? (Vector2)body.sprite.bounds.size : Vector2.one;
            float diameter = Mathf.Max(size.x, size.y) * 1.8f;
            go.transform.localPosition = body.sprite != null ? body.sprite.bounds.center : Vector3.zero;
            go.transform.localScale = Vector3.one * diameter;
        }
        return aura;
    }

    void Update()
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
        sr.color = new Color(1f, 0.78f, 0.2f, pulse);
    }

    /// <summary>A 1-unit soft radial glow, made once.</summary>
    static Sprite Glow()
    {
        if (glow != null) return glow;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f - 0.5f, size / 2f - 0.5f)) / (size / 2f);
                // A bright rim near the edge over a soft fill, so it reads as a halo, not a smudge.
                float fill = Mathf.Clamp01(1f - d) * 0.55f;
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.14f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(fill + rim)));
            }
        tex.Apply();
        glow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return glow;
    }
}
