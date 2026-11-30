using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The item brought into a run (one per run, up to two add-ons). Added to the player by
/// <see cref="RunSession.Begin"/>. Active items spend a charge on the Interact action (E / gamepad Y);
/// the Lucky Coin is passive.
/// </summary>
public class RunItemController : MonoBehaviour
{
    const string ACTION_MAP = "Player";
    const string USE_ACTION = "Interact";

    IPlayer player;
    ItemDef item;
    readonly List<AddonDef> addons = new List<AddonDef>();
    InputAction use;
    int charges;
    int maxCharges;
    readonly object buffSource = new object();

    public ItemDef Item => item;
    public int Charges => charges;

    public void Setup(IPlayer owner, ItemDef itemDef, IEnumerable<AddonDef> itemAddons)
    {
        player = owner;
        item = itemDef;
        addons.AddRange(itemAddons);
        maxCharges = item.charges + Mathf.RoundToInt(Total(AddonEffect.ExtraCharge));
        charges = maxCharges;

        var input = GetComponent<PlayerInput>();
        if (input != null && input.actions != null) use = input.actions.FindActionMap(ACTION_MAP)?.FindAction(USE_ACTION);
        if (use != null) use.Enable();

        if (item.kind == ItemKind.LuckyCoin) ApplyLuckyCoin();
    }

    void Start()
    {
        // The HUD is made in the same frame as this; give it the charges once both exist.
        if (RunHud.Instance != null) RunHud.Instance.SetCharges(charges, maxCharges, item.kind == ItemKind.LuckyCoin);
    }

    float Total(AddonEffect effect)
    {
        float total = 0f;
        foreach (AddonDef addon in addons) if (addon.effect == effect) total += addon.amount;
        return total;
    }

    bool Has(AddonEffect effect) => addons.Exists(a => a.effect == effect);

    void Update()
    {
        if (use == null || item == null || item.kind == ItemKind.LuckyCoin) return;
        if (!GameManager.IsPlaying || player == null || player.Health.IsDead) return;
        if (!use.WasPressedThisFrame()) return;

        if (charges <= 0)
        {
            if (RunHud.Instance != null) RunHud.Instance.Denied();
            return;
        }
        charges--;
        Use();
        if (RunHud.Instance != null) RunHud.Instance.SetCharges(charges, maxCharges, false);
    }

    void Use()
    {
        Vector3 position = transform.position;
        switch (item.kind)
        {
            case ItemKind.Hourglass: UseHourglass(position); break;
            case ItemKind.GraveBell: UseGraveBell(position); break;
            case ItemKind.Lantern: UseLantern(position); break;
            case ItemKind.BoneFlask: UseBoneFlask(position); break;
            case ItemKind.WarHorn:
                Buff(8f, (StatType.DamageMultiplier, 0.4f), (StatType.AttackSpeed, 0.4f));
                FxUtil.Burst(position, 3f, new Color(0.75f, 0.8f, 1f, 0.6f), 0.4f, ringOnly: true);
                break;
            case ItemKind.BloodTotem:
                HealFraction(0.25f);
                Buff(6f, (StatType.DamageMultiplier, 0.3f));
                FxUtil.Burst(position, 2.5f, new Color(0.9f, 0.2f, 0.25f, 0.55f), 0.4f);
                break;
            case ItemKind.SoulJar:
                int damage = Mathf.Max(1, Mathf.RoundToInt(player.Stats.Get(StatType.AttackStrength) * 4f));
                CombatQuery.DamageArea(position, 6f, damage, player, 12f, 0.3f);
                FxUtil.Burst(position, 6f, new Color(0.7f, 0.6f, 1f, 0.55f), 0.5f, ringOnly: true);
                FxUtil.Burst(position, 3.5f, new Color(0.7f, 0.6f, 1f, 0.3f), 0.4f);
                Juice.Shake(0.5f);
                break;
            case ItemKind.Overcharger:
                Buff(10f, (StatType.ClassAbilityCooldown, -0.6f), (StatType.ClassAbilityDuration, 0.5f));
                FxUtil.Burst(position, 2.5f, new Color(0.4f, 1f, 0.8f, 0.6f), 0.35f, ringOnly: true);
                break;
        }
    }

    void UseHourglass(Vector3 position)
    {
        float seconds = 3f + Total(AddonEffect.StillSand);
        float vulnerable = Total(AddonEffect.ShatteredMoment);
        foreach (Enemy enemy in ActiveEnemies())
        {
            if (!enemy.IsFreezable) continue;
            enemy.Freeze(seconds);
            if (vulnerable > 0f) enemy.MakeVulnerable(1f + vulnerable, seconds);
        }
        FxUtil.Burst(position, 14f, new Color(0.6f, 0.85f, 1f, 0.35f), 0.6f, ringOnly: true);
        FxUtil.Burst(position, 3f, new Color(0.95f, 0.85f, 0.5f, 0.45f), 0.4f);
    }

    void UseGraveBell(Vector3 position)
    {
        float radius = 4f * (1f + Total(AddonEffect.IronClapper));
        float toll = Total(AddonEffect.FuneralToll);
        int tithe = Mathf.RoundToInt(Total(AddonEffect.Tithe));
        foreach (Enemy enemy in ActiveEnemies())
        {
            Vector2 offset = enemy.transform.position - position;
            if (offset.sqrMagnitude > radius * radius) continue;
            if (enemy.CanBeKnockedBack) enemy.ApplyKnockback(offset.sqrMagnitude > 0.001f ? offset : Random.insideUnitCircle, 14f, 0.25f);
            if (enemy.IsFreezable) enemy.Freeze(1f);
            if (toll > 0f && !(enemy is Boss))
            {
                enemy.TakeDamage(Mathf.Max(1, Mathf.CeilToInt(enemy.MaxHp * toll)));
                if (tithe > 0 && !enemy.IsAlive && GameManager.Instance != null)
                {
                    GameManager.Instance.GainRunGold(tithe);
                    Juice.GoldPicked(enemy.transform.position);
                }
            }
        }
        FxUtil.Burst(position, radius, new Color(0.85f, 0.6f, 0.3f, 0.6f), 0.4f, ringOnly: true);
        FxUtil.Burst(position, radius * 0.6f, new Color(0.85f, 0.6f, 0.3f, 0.25f), 0.3f);
        Juice.Shake(0.35f);
    }

    void UseLantern(Vector3 position)
    {
        int orbs = 0, experience = 0;
        foreach (ItemCollectScript pickup in FindObjectsByType<ItemCollectScript>(FindObjectsSortMode.None))
        {
            if (!pickup.isActiveAndEnabled) continue;
            var orb = pickup.GetComponent<ExperienceOrb>();
            bool coin = pickup.GetComponent<Gold>() != null;
            if (orb == null && !coin) continue;
            if (orb != null && orb.Value <= 0) continue;
            pickup.Attract(4f);
            if (orb != null)
            {
                orbs++;
                experience += orb.Value;
            }
        }

        float richOil = Total(AddonEffect.RichOil);
        var playSystem = GameplayContext.Current != null ? GameplayContext.Current.PlaySystem : null;
        if (richOil > 0f && experience > 0 && playSystem != null) playSystem.GainExperience(Mathf.RoundToInt(experience * richOil));

        float moth = Total(AddonEffect.MothGlass);
        if (moth > 0f && orbs > 0)
        {
            int heal = Mathf.Min(Mathf.RoundToInt(orbs * moth), Mathf.RoundToInt(player.Health.Max * 0.25f));
            int before = player.Health.Current;
            player.Heal(heal);
            Juice.Healed(position, player.Health.Current - before);
        }
        FxUtil.Burst(position, 10f, new Color(1f, 0.75f, 0.35f, 0.3f), 0.6f, ringOnly: true);
    }

    void UseBoneFlask(Vector3 position)
    {
        bool bitter = Has(AddonEffect.BitterDregs);
        if (bitter) player.Health.DecreaseMax(Mathf.RoundToInt(player.Health.Max * Total(AddonEffect.BitterDregs)));
        HealFraction(bitter ? 0.6f : 0.4f);
        float shield = Total(AddonEffect.HardenedDraught);
        if (shield > 0f && player is VSPlayer vsPlayer) vsPlayer.GrantInvulnerability(shield);
        FxUtil.Burst(position, 2f, new Color(0.6f, 1f, 0.6f, 0.5f), 0.4f);
    }

    void ApplyLuckyCoin()
    {
        float extra = Total(AddonEffect.TwoFaced);
        player.Stats.AddModifier(StatType.Rerolls, new StatModifier(ModifierKind.Flat, 1f + extra, buffSource));
        player.Stats.AddModifier(StatType.Banishes, new StatModifier(ModifierKind.Flat, 1f + extra, buffSource));
        float choices = Total(AddonEffect.Gilded);
        if (choices > 0f) player.Stats.AddModifier(StatType.PowerupChoices, new StatModifier(ModifierKind.Flat, choices, buffSource));
    }

    void HealFraction(float fraction)
    {
        int before = player.Health.Current;
        player.Heal(Mathf.Max(1, Mathf.RoundToInt(player.Health.Max * fraction)));
        Juice.Healed(transform.position, player.Health.Current - before);
    }

    /// <summary>Temporary PercentAdd bonuses, removed after <paramref name="seconds"/> of play time.</summary>
    void Buff(float seconds, params (StatType stat, float amount)[] bonuses)
    {
        var source = new object();
        foreach (var (stat, amount) in bonuses) player.Stats.AddModifier(stat, new StatModifier(ModifierKind.PercentAdd, amount, source));
        StartCoroutine(RemoveLater(source, seconds, bonuses));
    }

    IEnumerator RemoveLater(object source, float seconds, (StatType stat, float amount)[] bonuses)
    {
        yield return new WaitForSeconds(seconds);
        if (player == null) yield break;
        foreach (var (stat, _) in bonuses) player.Stats.RemoveModifiersFromSource(stat, source);
    }

    static List<Enemy> ActiveEnemies()
    {
        var list = new List<Enemy>();
        foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
            if (enemy.IsAlive) list.Add(enemy);
        return list;
    }
}
