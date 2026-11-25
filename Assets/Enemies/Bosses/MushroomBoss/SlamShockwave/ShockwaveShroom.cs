using UnityEngine;

/// <summary>A mushroom in the boss's slam shockwave ring. Damages the player on contact.</summary>
public class ShockwaveShroom : MonoBehaviour
{
    const int DAMAGE = 2;

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && collision.TryGetComponent(out IPlayer player))
        {
            player.TakeDamage(DAMAGE);
        }
    }
}
