using UnityEngine;

/// <summary>Arrow with a chance to freeze the enemy it hits.</summary>
public class IceArrow : Arrow
{
    const int FREEZE_CHANCE_PERCENT = 25;

    [Tooltip("Base freeze duration. The owner's FreezeTimeBonus stat is added on top.")]
    public float freezeTime;

    protected override void OnHitEnemy(IEnemy enemy)
    {
        if (!enemy.IsFreezable || Random.Range(0, 100) >= FREEZE_CHANCE_PERCENT) return;

        float bonus = Owner != null ? Owner.Stats.Get(StatType.FreezeTimeBonus) : 0f;
        enemy.Freeze(freezeTime + bonus);
    }
}
