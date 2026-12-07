using UnityEngine;

/// <summary>
/// Thorn Mail: whenever the player loses health, a ring of thorns bursts out, damaging and knocking
/// back everything nearby. Added to the player by the Thorns powerup effect. The burst follows the
/// Area stat. Evolved (Bramble Bastion): bursts add half your max HP as damage and also go off on
/// their own every few seconds.
/// </summary>
public class ThornsAbility : MonoBehaviour
{
    const float RETALIATE_COOLDOWN = 0.35f; // so a swarm of hits in one frame doesn't stack bursts
    static readonly Color ThornColor = new Color(0.55f, 0.85f, 0.35f, 0.55f);
    const float BRAMBLE_HP_FRACTION = 0.5f;
    const float BRAMBLE_PULSE_SECONDS = 3f;
    bool evolved;
    float pulseTimer;

    IPlayer owner;
    int damage;
    float radius;
    float knockback;
    int lastHealth;
    float cooldown;

    public void Configure(IPlayer player, int burstDamage, float burstRadius, float knockbackForce)
    {
        if (owner == null)
        {
            owner = player;
            lastHealth = player.Health.Current;
            player.Health.Changed += OnHealthChanged;
        }
        damage = burstDamage;
        radius = burstRadius;
        knockback = knockbackForce;
    }

    void OnDestroy()
    {
        if (owner != null && owner.Health != null) owner.Health.Changed -= OnHealthChanged;
    }

    public void Evolve()
    {
        evolved = true;
        pulseTimer = 1f;
    }

    void Update()
    {
        if (cooldown > 0f) cooldown -= Time.deltaTime;
        if (!evolved || owner == null || !GameManager.IsPlaying || owner.Health.IsDead) return;

        pulseTimer -= Time.deltaTime;
        if (pulseTimer > 0f) return;
        pulseTimer = WeaponTuning.Interval(owner, BRAMBLE_PULSE_SECONDS);
        Burst();
    }

    /// <summary>Burst damage plus the Armor bonus from the Spite keystone (ThornsArmorBonus per 1.0 armor).</summary>
    int ScaledDamage()
    {
        float perArmor = owner.Stats.Get(StatType.ThornsArmorBonus);
        int baseDamage = damage + (evolved ? Mathf.RoundToInt(owner.Health.Max * BRAMBLE_HP_FRACTION) : 0);
        if (perArmor <= 0f) return baseDamage;
        float armor = Mathf.Clamp01(owner.Stats.Get(StatType.Armor));
        return Mathf.RoundToInt(baseDamage * (1f + perArmor * armor));
    }

    void OnHealthChanged(int current, int max)
    {
        bool tookDamage = current < lastHealth;
        lastHealth = current;
        if (!tookDamage || cooldown > 0f || owner.Health.IsDead) return;

        cooldown = RETALIATE_COOLDOWN;
        Burst();
    }

    void Burst()
    {
        float radius = WeaponTuning.Area(owner, this.radius);
        Vector2 center = owner.transform.position;
        CombatQuery.DamageArea(center, radius, ScaledDamage(), owner, knockback, 0.25f);
        FxUtil.Burst(center, radius, ThornColor, 0.3f, ringOnly: true);
        FxUtil.Burst(center, radius * 0.6f, new Color(ThornColor.r, ThornColor.g, ThornColor.b, 0.25f), 0.2f);
    }
}
