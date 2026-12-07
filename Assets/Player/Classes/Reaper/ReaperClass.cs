using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reaper passives and secondary ability.
///  - Soul Harvest (passive): each kill has a chance to free a soul that hunts and bursts on enemies.
///  - Soul Storm (melee/secondary button): unleash a ring of souls at once, on a cooldown.
/// The primary attack is the ScytheThrow weapon.
/// </summary>
public class ReaperClass : MonoBehaviour
{
    const string ACTION_MAP = "Player";
    const string SECONDARY_ACTION = "SwordAttack";

    [SerializeField] GameObject soulPrefab;
    [Range(0f, 1f)]
    [SerializeField] float soulChanceOnKill = 0.25f;
    [SerializeField] int soulDamage = 30;
    [Header("Soul Storm")]
    [SerializeField] int stormSouls = 6;
    [SerializeField] float stormCooldown = 12f;
    [SerializeField] Color readyFlash = new Color(0.6f, 0.95f, 1f, 0.5f);
    [Header("Grim Harvest (ascension)")]
    [SerializeField] float ascendedChanceMultiplier = 2f;
    [SerializeField] float ascendedDamageMultiplier = 1.5f;
    [SerializeField] float ascendedSeekMultiplier = 2f;

    IPlayer player;
    InputAction secondary;
    float cooldown;
    float cooldownLength = 1f;
    bool wasReady = true;

    void Awake()
    {
        player = GetComponent<IPlayer>();
        var input = GetComponent<PlayerInput>();
        if (input != null) secondary = input.actions.FindActionMap(ACTION_MAP).FindAction(SECONDARY_ACTION);
    }

    void Start()
    {
        if (TryGetComponent(out VSPlayer vs))
        {
            vs.AddCooldown(new AbilityCooldown
            {
                Label = string.IsNullOrEmpty(vs.Class.specialName) ? "Soul Storm" : vs.Class.specialName,
                Action = SECONDARY_ACTION,
                Icon = vs.Class.specialIcon,
                Color = readyFlash,
                Order = AbilityCooldown.ORDER_SPECIAL,
                Remaining = () => cooldown,
                Duration = () => cooldownLength,
            });
        }
    }

    void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;

    void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;

    void OnEnemyKilled(Enemy enemy)
    {
        float chance = soulChanceOnKill + (player != null ? player.Stats.Get(StatType.ClassProcChance) : 0f);
        if (player != null && player.Stats.IsAscended) chance *= ascendedChanceMultiplier;
        if (Random.value < chance) SpawnSoul(enemy.transform.position);
    }

    void Update()
    {
        if (!GameManager.IsPlaying || player == null || player.Health.IsDead) return;

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            wasReady = false;
            return;
        }

        if (!wasReady)
        {
            wasReady = true;
            FxUtil.Burst(transform.position, 0.6f, readyFlash, 0.25f, ringOnly: true); // "ready" cue
        }

        if (secondary != null && secondary.WasPressedThisFrame())
        {
            cooldown = cooldownLength = player.Stats.ScaleCooldown(stormCooldown) * Mathf.Max(0.1f, player.Stats.Get(StatType.ClassAbilityCooldown));
            int souls = stormSouls + Mathf.RoundToInt(player.Stats.Get(StatType.ClassAbilityCount));
            for (int i = 0; i < souls; i++)
            {
                float angle = i * Mathf.PI * 2f / souls;
                SpawnSoul(transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.5f);
            }
            FxUtil.Burst(transform.position, 1.2f, readyFlash, 0.35f);
        }
    }

    void SpawnSoul(Vector3 position)
    {
        if (soulPrefab == null) return;
        bool ascended = player.Stats.IsAscended;
        float multiplier = player.Stats.Get(StatType.ClassAbilityDamage) * (ascended ? ascendedDamageMultiplier : 1f);
        int damage = Mathf.Max(1, Mathf.RoundToInt(soulDamage * multiplier));
        PrefabPool.Get<WanderingSoul>(soulPrefab, position).Launch(player, damage, player.Stats.Get(StatType.ClassAbilityArea),
            ascended ? ascendedSeekMultiplier : 1f);
    }
}
