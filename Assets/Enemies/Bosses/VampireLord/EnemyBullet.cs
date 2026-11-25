using UnityEngine;

/// <summary>A simple enemy projectile that flies straight (or curves) and hurts the player on touch. Pooled via PrefabPool.</summary>
public class EnemyBullet : MonoBehaviour
{
    [SerializeField] float hitRadius = 0.15f;
    [Tooltip("Rotate the sprite to face its velocity (bolts). Off: just flip horizontally (bats).")]
    [SerializeField] bool rotateToVelocity = true;

    Vector2 velocity;
    int damage;
    float life;
    float curveDegreesPerSecond;
    SpriteRenderer spriteRenderer;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Launch(Vector2 bulletVelocity, int bulletDamage, float lifetime, float curve = 0f)
    {
        velocity = bulletVelocity;
        damage = bulletDamage;
        life = lifetime;
        curveDegreesPerSecond = curve;
        Orient();
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { gameObject.SetActive(false); return; }

        if (curveDegreesPerSecond != 0f)
        {
            velocity = Quaternion.Euler(0f, 0f, curveDegreesPerSecond * dt) * velocity;
            Orient();
        }
        transform.position += (Vector3)(velocity * dt);

        if (PlayerQuery.TryHit(transform.position, hitRadius, damage))
        {
            FxUtil.Burst(transform.position, 0.3f, new Color(1f, 0.2f, 0.25f, 0.7f), 0.15f);
            gameObject.SetActive(false);
        }
    }

    void Orient()
    {
        if (rotateToVelocity) transform.right = velocity;
        else if (spriteRenderer != null) spriteRenderer.flipX = velocity.x < 0f;
    }
}
