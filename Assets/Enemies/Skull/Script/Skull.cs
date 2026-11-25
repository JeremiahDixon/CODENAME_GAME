/// <summary>Skulls have no attack animation, so they hit as soon as the attack starts.</summary>
public class Skull : MeleeEnemy
{
    protected override void BeginAttack()
    {
        tryToHitPlayer();
    }
}
