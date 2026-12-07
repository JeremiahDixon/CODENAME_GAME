using UnityEngine;

/// <summary>
/// Soldier passive (Finisher): the third hit of the sword combo deals double damage and sends a
/// piercing sword wave forward. Constellation/Reliquary class stats stretch it:
/// ClassAbilityDamage scales the wave's damage, ClassAbilityArea its size and reach, and
/// ClassAbilityCount adds extra waves fanned out to the sides.
/// </summary>
public class SoldierClass : MonoBehaviour
{
    const float FINISHER_MULTIPLIER = 2f;
    const float FAN_DEGREES = 18f;
    // Vanguard (Soldier ascension): waves on the 2nd swing too, bigger waves, a brief guard on the 3rd.
    const float VANGUARD_WAVE_MULTIPLIER = 1.5f;
    const float VANGUARD_GUARD_SECONDS = 0.4f;

    [SerializeField] float waveDamageFraction = 0.9f; // of attack strength, before multipliers
    [SerializeField] float waveRange = 3.6f;
    [SerializeField] float waveSpeed = 11f;
    [SerializeField] float waveRadius = 0.55f;
    [SerializeField] Color waveColor = new Color(0.7f, 0.88f, 1f, 0.9f);

    VSPlayer player;

    void Awake()
    {
        player = GetComponent<VSPlayer>();
        if (player != null) player.FinisherDamageMultiplier = FINISHER_MULTIPLIER;
    }

    void OnEnable()
    {
        if (player != null) player.SwingStarted += OnSwing;
    }

    void OnDisable()
    {
        if (player != null) player.SwingStarted -= OnSwing;
    }

    void OnSwing(int step, Vector2 facing)
    {
        PlayerStats stats = player.Stats;
        bool vanguard = stats.IsAscended;
        if (step < (vanguard ? 2 : 3) || player.Health.IsDead) return;

        float area = Mathf.Max(0.25f, stats.Get(StatType.ClassAbilityArea));
        float damage = stats.Get(StatType.AttackStrength) * waveDamageFraction
                       * Mathf.Max(0.1f, stats.Get(StatType.MeleeDamageMultiplier))
                       * Mathf.Max(0.1f, stats.Get(StatType.ClassAbilityDamage));
        int waves = 1 + Mathf.Max(0, Mathf.RoundToInt(stats.Get(StatType.ClassAbilityCount)));
        if (vanguard)
        {
            area *= VANGUARD_WAVE_MULTIPLIER;
            damage *= VANGUARD_WAVE_MULTIPLIER;
            if (step >= 3)
            {
                player.GrantInvulnerability(VANGUARD_GUARD_SECONDS);
                FxUtil.Burst(transform.position, 0.9f, new Color(1f, 0.85f, 0.4f, 0.5f), 0.25f, ringOnly: true);
            }
        }

        Vector2 origin = (Vector2)transform.position + facing * 0.35f;
        for (int i = 0; i < waves; i++)
        {
            // 0, +18°, -18°, +36°, ...
            float angle = i == 0 ? 0f : FAN_DEGREES * ((i + 1) / 2) * (i % 2 == 1 ? 1f : -1f);
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * facing;
            SwordWave.Launch(player, origin, dir, Mathf.Max(1, Mathf.RoundToInt(damage)),
                waveRadius * area, waveRange * Mathf.Sqrt(area), waveSpeed, waveColor);
        }
    }
}
