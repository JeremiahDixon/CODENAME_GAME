using UnityEngine;

/// <summary>A small straight-flying player shot (used by Tinkerer turrets). Pooled via PrefabPool.</summary>
public class PlayerBolt : MonoBehaviour
{
    [SerializeField] float hitRadius = 0.2f;
    [SerializeField] float lifetime = 1.5f;

    IPlayer owner;
    Vector2 velocity;
    int damage;
    float life;

    public void Launch(IPlayer player, Vector2 boltVelocity, int boltDamage)
    {
        owner = player;
        velocity = boltVelocity;
        damage = boltDamage;
        life = lifetime;
        transform.right = velocity;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        life -= Time.deltaTime;
        if (life <= 0f) { gameObject.SetActive(false); return; }

        transform.position += (Vector3)(velocity * Time.deltaTime);
        if (CombatQuery.DamageArea(transform.position, hitRadius, damage, owner, 0.5f) > 0)
        {
            FxUtil.Burst(transform.position, 0.25f, new Color(1f, 0.9f, 0.4f, 0.8f), 0.15f);
            gameObject.SetActive(false);
        }
    }
}
