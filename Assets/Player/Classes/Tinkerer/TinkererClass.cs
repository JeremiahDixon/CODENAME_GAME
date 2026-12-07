using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tinkerer secondary ability: the melee/secondary button deploys an auto-firing sentry turret at the
/// Tinkerer's feet. Only a few can be out at once; deploying another retires the oldest.
/// The primary attack is the BombLobber weapon.
/// </summary>
public class TinkererClass : MonoBehaviour
{
    const string ACTION_MAP = "Player";
    const string SECONDARY_ACTION = "SwordAttack";

    [SerializeField] GameObject turretPrefab;
    [SerializeField] int maxTurrets = 2;
    [SerializeField] float turretLifetime = 12f;
    [SerializeField] float deployCooldown = 10f;

    IPlayer player;
    InputAction secondary;
    float cooldown;
    float cooldownLength = 1f;
    readonly List<Turret> deployed = new List<Turret>();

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
                Label = string.IsNullOrEmpty(vs.Class.specialName) ? "Turret" : vs.Class.specialName,
                Action = SECONDARY_ACTION,
                Icon = vs.Class.specialIcon,
                Color = new Color(1f, 0.85f, 0.4f),
                Order = AbilityCooldown.ORDER_SPECIAL,
                Remaining = () => cooldown,
                Duration = () => cooldownLength,
            });
        }
    }

    void Update()
    {
        if (!GameManager.IsPlaying || player == null || player.Health.IsDead) return;

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            if (cooldown <= 0f) FxUtil.Burst(transform.position, 0.6f, new Color(1f, 0.85f, 0.4f, 0.5f), 0.25f, ringOnly: true);
            return;
        }

        if (secondary != null && secondary.WasPressedThisFrame()) Deploy();
    }

    void Deploy()
    {
        if (turretPrefab == null) return;

        deployed.RemoveAll(t => t == null || !t.IsActive);
        int limit = Mathf.Max(1, maxTurrets + Mathf.RoundToInt(player.Stats.Get(StatType.ClassAbilityCount)));
        while (deployed.Count >= limit)
        {
            deployed[0].Shutdown();
            deployed.RemoveAt(0);
        }

        Turret turret = PrefabPool.Get<Turret>(turretPrefab, transform.position);
        turret.Deploy(player, turretLifetime * Mathf.Max(0.1f, player.Stats.Get(StatType.ClassAbilityDuration)));
        deployed.Add(turret);
        cooldown = cooldownLength = player.Stats.ScaleCooldown(deployCooldown) * Mathf.Max(0.1f, player.Stats.Get(StatType.ClassAbilityCooldown));
    }
}
