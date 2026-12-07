using UnityEngine;

/// <summary>
/// Sacred Lantern: a warm aura around the player that scorches every enemy inside it on a steady
/// pulse. Added to the player by the Aura powerup effect. Its radius follows the Area stat and its
/// pulse rate Attack Speed. Evolved (Sanguine Lantern): a blood-red aura; enemies that die inside it
/// heal the player.
/// </summary>
public class LanternAura : MonoBehaviour
{
    static readonly Color AuraColor = new Color(1f, 0.75f, 0.3f, 0.12f);
    static readonly Color PulseColor = new Color(1f, 0.85f, 0.45f, 0.35f);
    static readonly Color SanguineColor = new Color(0.9f, 0.12f, 0.18f, 0.16f);
    static readonly Color SanguinePulse = new Color(1f, 0.3f, 0.3f, 0.4f);
    const int HEAL_PER_KILL = 1;
    const float HEAL_COOLDOWN = 0.25f; // at most 4 HP a second

    IPlayer owner;
    int damage;
    float radius;
    float interval;
    float timer;
    bool evolved;
    float nextHeal;
    float shownRadius;

    SpriteRenderer glow;
    SpriteRenderer edge;
    float pulseFlash;

    Color Base => evolved ? SanguineColor : AuraColor;
    Color Pulse => evolved ? SanguinePulse : PulseColor;
    float Radius => WeaponTuning.Area(owner, radius);

    public void Configure(IPlayer player, int pulseDamage, float auraRadius, float secondsBetweenPulses)
    {
        owner = player;
        damage = pulseDamage;
        radius = auraRadius;
        interval = Mathf.Max(0.1f, secondsBetweenPulses);
        timer = Mathf.Min(timer, interval);

        if (glow == null) CreateVisuals();
        RefreshVisuals();
    }

    public void Evolve()
    {
        evolved = true;
        RefreshVisuals();
    }

    void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;
    void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;

    void OnEnemyKilled(Enemy enemy)
    {
        if (!evolved || owner == null || enemy == null || Time.time < nextHeal || owner.Health.IsDead) return;
        float r = Radius;
        if (((Vector2)enemy.transform.position - (Vector2)owner.transform.position).sqrMagnitude > r * r) return;
        nextHeal = Time.time + HEAL_COOLDOWN;
        owner.Heal(HEAL_PER_KILL);
    }

    void CreateVisuals()
    {
        glow = CreateChild("AuraGlow", FxUtil.Circle, AuraColor, -12);
        edge = CreateChild("AuraEdge", FxUtil.Ring, new Color(AuraColor.r, AuraColor.g, AuraColor.b, 0.3f), -11);
    }

    void RefreshVisuals()
    {
        if (glow == null) return;
        shownRadius = Radius;
        FxUtil.SetWorldScale(glow.transform, shownRadius * 2f);
        FxUtil.SetWorldScale(edge.transform, shownRadius * 2f);
        glow.color = Base;
        edge.color = new Color(Base.r, Base.g, Base.b, 0.3f);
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
        if (!Mathf.Approximately(shownRadius, Radius)) RefreshVisuals();

        if (pulseFlash > 0f)
        {
            pulseFlash -= Time.deltaTime * 3f;
            glow.color = Color.Lerp(Base, Pulse, Mathf.Clamp01(pulseFlash));
        }

        if (!GameManager.IsPlaying) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        timer = WeaponTuning.Interval(owner, interval);
        if (CombatQuery.DamageArea(owner.transform.position, Radius, damage, owner) > 0) pulseFlash = 1f;
    }
}
