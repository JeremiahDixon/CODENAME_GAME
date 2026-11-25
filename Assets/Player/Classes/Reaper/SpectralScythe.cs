using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A boomerang scythe. Flies out while slowing down, then curves back to the Reaper. It passes through
/// enemies, hitting each one at most once on the way out and once on the way back.
/// Moves itself (its Rigidbody2D is not simulated), so walls don't stop it.
/// </summary>
public class SpectralScythe : Projectile
{
    [SerializeField] float outSpeed = 10f;
    [SerializeField] float outTime = 0.4f;
    [SerializeField] float returnSpeed = 12f;
    [SerializeField] float returnTurnRate = 40f;
    [SerializeField] float hitRadius = 0.4f;
    [SerializeField] float catchDistance = 0.4f;
    [SerializeField] float spinSpeed = 1080f;
    [SerializeField] float knockbackForce = 2.5f;

    ScytheThrow weapon;
    Vector2 velocity;
    Vector2 direction;
    float time;
    bool returning;
    readonly HashSet<GameObject> hitThisLeg = new HashSet<GameObject>();

    public void Throw(ScytheThrow thrower, Vector2 throwDirection)
    {
        weapon = thrower;
        direction = throwDirection.normalized;
        velocity = direction * outSpeed;
        time = 0f;
        returning = false;
        hitThisLeg.Clear();
    }

    void Update()
    {
        if (!GameManager.IsPlaying || weapon == null) return;

        float dt = Time.deltaTime;
        time += dt;
        transform.Rotate(Vector3.back * spinSpeed * dt);

        if (!returning)
        {
            velocity = direction * outSpeed * Mathf.Max(0.15f, 1f - time / outTime);
            if (time >= outTime)
            {
                returning = true;
                hitThisLeg.Clear();
            }
        }
        else
        {
            Vector2 toOwner = OwnerPosition - (Vector2)transform.position;
            if (toOwner.magnitude <= catchDistance || Owner == null)
            {
                weapon.Recall(gameObject);
                return;
            }
            velocity = Vector2.MoveTowards(velocity, toOwner.normalized * returnSpeed, returnTurnRate * dt);
        }

        transform.position += (Vector3)(velocity * dt);
        CombatQuery.DamageAreaOnce(transform.position, hitRadius, damage, Owner, hitThisLeg, knockbackForce, 0.12f);
    }
}
