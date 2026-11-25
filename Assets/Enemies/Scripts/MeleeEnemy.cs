using UnityEngine;

/// <summary>
/// Enemy that walks toward the player and attacks when in range. The attack animation calls
/// tryToHitPlayer via an animation event (or subclasses override BeginAttack to hit directly).
/// </summary>
public class MeleeEnemy : Enemy
{
    const string ATTACKING_TRIGGER = "isAttackingTrigger";
    const float ATTACK_DISTANCE = 0.75f;
    const float ATTACK_INTERVAL = 3f;

    [SerializeField] protected float timeBtwAttack;
    [SerializeField] protected Transform attackPos;
    [SerializeField] protected float attackRange;

    protected virtual void Update()
    {
        if (playerPos == null) return;

        float distance = Vector2.Distance(transform.position, playerPos.position);
        if (distance > ATTACK_DISTANCE)
        {
            transform.position = Vector2.MoveTowards(transform.position, playerPos.position, currentSpeed * Time.deltaTime);
            anim.SetBool(RUNNING, true);
        }
        else
        {
            anim.SetBool(RUNNING, false);
            if (timeBtwAttack <= 0)
            {
                timeBtwAttack = ATTACK_INTERVAL;
                BeginAttack();
            }
        }

        if (timeBtwAttack >= 0) timeBtwAttack -= Time.deltaTime;

        FacePlayer();
    }

    protected virtual void BeginAttack()
    {
        anim.SetTrigger(ATTACKING_TRIGGER);
    }

    // Animation event (name must match the clips).
    public void tryToHitPlayer()
    {
        RaycastHit2D hit = Physics2D.CircleCast(attackPos.position, attackRange, transform.right, 0f, whatIsPlayer);
        if (hit && hit.collider is BoxCollider2D && hit.collider.TryGetComponent(out IPlayer target))
        {
            target.TakeDamage(strength);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (attackPos == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(attackPos.position, attackRange);
    }
}
