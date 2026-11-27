using UnityEngine;

/// <summary>
/// Thorn Mail: whenever the player loses health, a ring of thorns bursts out, damaging and knocking
/// back everything nearby. Added to the player by the Thorns powerup effect.
/// </summary>
public class ThornsAbility : MonoBehaviour
{
    const float RETALIATE_COOLDOWN = 0.35f; // so a swarm of hits in one frame doesn't stack bursts
    static readonly Color ThornColor = new Color(0.55f, 0.85f, 0.35f, 0.55f);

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

    void Update()
    {
        if (cooldown > 0f) cooldown -= Time.deltaTime;
    }

    /// <summary>Burst damage plus the Armor bonus from the Spite keystone (ThornsArmorBonus per 1.0 armor).</summary>
    int ScaledDamage()
    {
        float perArmor = owner.Stats.Get(StatType.ThornsArmorBonus);
        if (perArmor <= 0f) return damage;
        float armor = Mathf.Clamp01(owner.Stats.Get(StatType.Armor));
        return Mathf.RoundToInt(damage * (1f + perArmor * armor));
    }

    void OnHealthChanged(int current, int max)
    {
        bool tookDamage = current < lastHealth;
        lastHealth = current;
        if (!tookDamage || cooldown > 0f || owner.Health.IsDead) return;

        cooldown = RETALIATE_COOLDOWN;
        Vector2 center = owner.transform.position;
        CombatQuery.DamageArea(center, radius, ScaledDamage(), owner, knockback, 0.25f);
        FxUtil.Burst(center, radius, ThornColor, 0.3f, ringOnly: true);
        FxUtil.Burst(center, radius * 0.6f, new Color(ThornColor.r, ThornColor.g, ThornColor.b, 0.25f), 0.2f);
    }
}
