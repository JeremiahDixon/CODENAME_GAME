using System.Collections;
using UnityEngine;

/// <summary>Orc passive: picking up a thrown axe returns it and gives a short speed boost.</summary>
public class OrcClass : MonoBehaviour
{
    const string AXE_TAG = "Axe";
    const float BOOST_AMOUNT = 2f;
    const float BOOST_DURATION = 2f;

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
        yield return new WaitForSeconds(BOOST_DURATION);
        player.Stats.RemoveModifiersFromSource(StatType.MoveSpeed, this);
        boosted = false;
    }
}
