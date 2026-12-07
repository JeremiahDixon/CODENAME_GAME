using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Soldier's Finisher projectile: a crescent of force that flies straight, hits each enemy it
/// passes through once, and fades out at the end of its range. Built in code (no prefab).
/// </summary>
public class SwordWave : MonoBehaviour
{
    const int TEXTURE_SIZE = 32;
    static Sprite crescent;

    IPlayer owner;
    Vector2 direction;
    int damage;
    float radius, range, speed, travelled;
    SpriteRenderer sprite;
    Color color;
    readonly HashSet<GameObject> hit = new HashSet<GameObject>();

    public static void Launch(IPlayer owner, Vector2 origin, Vector2 direction, int damage, float radius, float range, float speed, Color color)
    {
        SpriteRenderer renderer = FxUtil.CreateSprite("SwordWave", Crescent, origin, radius * 2.4f, color, FxUtil.OVERLAY_LAYER, 18);
        renderer.transform.right = direction;
        var wave = renderer.gameObject.AddComponent<SwordWave>();
        wave.owner = owner;
        wave.direction = direction.normalized;
        wave.damage = damage;
        wave.radius = radius;
        wave.range = range;
        wave.speed = speed;
        wave.sprite = renderer;
        wave.color = color;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        float step = speed * Time.deltaTime;
        transform.position += (Vector3)(direction * step);
        travelled += step;

        int before = hit.Count;
        CombatQuery.DamageAreaOnce(transform.position, radius, damage, owner, hit, 4f, 0.15f);
        if (hit.Count > before) Juice.Shards(transform.position, color, 3, 3f, 0.09f);

        // Fade over the last 40% of the flight.
        float t = Mathf.Clamp01(travelled / range);
        Color c = color;
        c.a *= t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
        sprite.color = c;

        if (travelled >= range) Destroy(gameObject);
    }

    /// <summary>A crescent facing +X: a disc minus an offset disc.</summary>
    static Sprite Crescent
    {
        get
        {
            if (crescent != null) return crescent;
            var texture = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "SwordWaveCrescent",
            };
            var pixels = new Color32[TEXTURE_SIZE * TEXTURE_SIZE];
            float c = (TEXTURE_SIZE - 1) / 2f, r = TEXTURE_SIZE / 2f;
            for (int y = 0; y < TEXTURE_SIZE; y++)
            {
                for (int x = 0; x < TEXTURE_SIZE; x++)
                {
                    float outer = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float inner = Mathf.Sqrt((x - (c - 7f)) * (x - (c - 7f)) + (y - c) * (y - c));
                    bool on = outer < r - 1f && inner > r - 2f;
                    // Brighter leading edge.
                    byte a = on ? (byte)(outer > r - 5f ? 255 : 170) : (byte)0;
                    pixels[y * TEXTURE_SIZE + x] = new Color32(255, 255, 255, a);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            crescent = Sprite.Create(texture, new Rect(0, 0, TEXTURE_SIZE, TEXTURE_SIZE), new Vector2(0.5f, 0.5f), TEXTURE_SIZE);
            return crescent;
        }
    }
}
