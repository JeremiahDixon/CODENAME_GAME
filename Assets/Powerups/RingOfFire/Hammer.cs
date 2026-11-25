using UnityEngine;

/// <summary>A spinning hammer orbiting the player (see HammerSpin). Damages what it touches.</summary>
public class Hammer : MonoBehaviour
{
    const int SPIN_SPEED = 1080;

    public float knockbackForce = 2f;
    public float knockbackDuration = 0.15f;
    public int damage = 40;

    IPlayer owner;

    public void Configure(IPlayer owner, int damage)
    {
        this.owner = owner;
        this.damage = damage;
    }

    void Update()
    {
        transform.Rotate(Vector3.back * SPIN_SPEED * Time.deltaTime);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        Vector2 origin = owner != null ? (Vector2)owner.transform.position : (Vector2)transform.position;
        PlayerDamage.Apply(collision.gameObject, damage, owner, origin, knockbackForce, knockbackDuration);
    }
}
