using UnityEngine;

/// <summary>
/// Sacred Lantern: a warm aura around the player that scorches every enemy inside it on a steady
/// pulse. Added to the player by the Aura powerup effect.
/// </summary>
public class LanternAura : MonoBehaviour
{
    static readonly Color AuraColor = new Color(1f, 0.75f, 0.3f, 0.12f);
    static readonly Color PulseColor = new Color(1f, 0.85f, 0.45f, 0.35f);

    IPlayer owner;
    int damage;
    float radius;
    float interval;
    float timer;

    SpriteRenderer glow;
    SpriteRenderer edge;
    float pulseFlash;

    public void Configure(IPlayer player, int pulseDamage, float auraRadius, float secondsBetweenPulses)
    {
        owner = player;
        damage = pulseDamage;
        radius = auraRadius;
        interval = Mathf.Max(0.1f, secondsBetweenPulses);
        timer = Mathf.Min(timer, interval);

        if (glow == null) CreateVisuals();
        FxUtil.SetWorldScale(glow.transform, radius * 2f);
        FxUtil.SetWorldScale(edge.transform, radius * 2f);
    }

    void CreateVisuals()
    {
        glow = CreateChild("AuraGlow", FxUtil.Circle, AuraColor, -12);
        edge = CreateChild("AuraEdge", FxUtil.Ring, new Color(AuraColor.r, AuraColor.g, AuraColor.b, 0.3f), -11);
    }

    SpriteRenderer CreateChild(string childName, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingLayerName = FxUtil.GROUND_LAYER;
        renderer.sortingOrder = order;
        return renderer;
    }

    void Update()
    {
        if (owner == null) return;

        if (pulseFlash > 0f)
        {
            pulseFlash -= Time.deltaTime * 3f;
            glow.color = Color.Lerp(AuraColor, PulseColor, Mathf.Clamp01(pulseFlash));
        }

        if (!GameManager.IsPlaying) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        timer = interval;
        if (CombatQuery.DamageArea(owner.transform.position, radius, damage, owner) > 0) pulseFlash = 1f;
    }
}
