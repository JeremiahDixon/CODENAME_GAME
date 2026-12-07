using System.Collections;
using UnityEngine;

/// <summary>
/// Orc passive (Axe Rush): picking up a thrown axe returns it and gives a short speed boost.
/// Constellation class stars stretch it: ClassAbilityDuration lengthens the rush and
/// ClassAbilityDamage above 1 adds that much bonus damage while it lasts.
/// </summary>
public class OrcClass : MonoBehaviour
{
    const string AXE_TAG = "Axe";
    const float BOOST_AMOUNT = 2f;
    const float BOOST_DURATION = 2f;
    const float ASCENDED_DURATION_MULTIPLIER = 2f; // Berserker's Return

    IPlayer player;
    AxeThrow axeThrow;
    bool boosted;

    void Awake()
    {
        player = GetComponent<IPlayer>();
        axeThrow = GetComponentInChildren<AxeThrow>();
    }

    void OnCollisionEnter2D(Collision2D other)
    {
        if (!other.gameObject.CompareTag(AXE_TAG)) return;

        axeThrow.Recall(other.gameObject);
        if (!boosted) StartCoroutine(SpeedBoost());
    }

    IEnumerator SpeedBoost()
    {
        boosted = true;
        player.Stats.AddModifier(StatType.MoveSpeed, new StatModifier(ModifierKind.Flat, BOOST_AMOUNT, this));
        float damageBonus = player.Stats.Get(StatType.ClassAbilityDamage) - 1f;
        if (damageBonus > 0f)
            player.Stats.AddModifier(StatType.DamageMultiplier, new StatModifier(ModifierKind.PercentAdd, damageBonus, this));

        float duration = BOOST_DURATION * Mathf.Max(0.1f, player.Stats.Get(StatType.ClassAbilityDuration));
        if (player.Stats.IsAscended) duration *= ASCENDED_DURATION_MULTIPLIER;
        yield return new WaitForSeconds(duration);

        player.Stats.RemoveModifiersFromSource(StatType.MoveSpeed, this);
        player.Stats.RemoveModifiersFromSource(StatType.DamageMultiplier, this);
        boosted = false;
    }
}
