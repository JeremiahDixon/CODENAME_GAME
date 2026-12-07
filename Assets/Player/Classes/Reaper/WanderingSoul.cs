using UnityEngine;

/// <summary>
/// A soul released by the Reaper. It drifts out, hunts the nearest enemy and bursts on contact,
/// damaging everything around it. Bursts on its own when its time runs out. Pooled via PrefabPool.
/// </summary>
public class WanderingSoul : MonoBehaviour
{
    [SerializeField] float speed = 5.5f;
    [SerializeField] float turnRate = 6f;
    [SerializeField] float seekRange = 8f;
    [SerializeField] float lifetime = 5f;
    [SerializeField] float burstRadius = 1f;
    [SerializeField] float triggerDistance = 0.35f;
    [SerializeField] Color burstColor = new Color(0.55f, 0.9f, 1f, 0.7f);

    const float RETARGET_INTERVAL = 0.2f;

    IPlayer owner;
    int damage;
    float life;
    float retarget;
    Vector2 velocity;
    Transform target;

    float radiusMultiplier = 1f;
    float seekMultiplier = 1f;

    public void Launch(IPlayer player, int burstDamage, float burstRadiusMultiplier = 1f, float seekRangeMultiplier = 1f)
    {
        seekMultiplier = Mathf.Max(0.1f, seekRangeMultiplier);
        owner = player;
        damage = burstDamage;
        radiusMultiplier = Mathf.Max(0.1f, burstRadiusMultiplier);
        life = lifetime;
        retarget = 0f;
        target = null;
        velocity = Random.insideUnitCircle.normalized * speed * 0.6f;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Burst(); return; }

        retarget -= dt;
        if (retarget <= 0f || !CombatQuery.IsAliveTarget(target))
        {
            retarget = RETARGET_INTERVAL;
            target = CombatQuery.NearestEnemy(transform.position, seekRange * seekMultiplier);
        }

        Vector2 desired;
        if (target != null)
        {
            Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
            if (toTarget.magnitude <= triggerDistance) { Burst(); return; }
            desired = toTarget.normalized * speed;
        }
        else
        {
            // Nothing to hunt: circle lazily near the Reaper.
            Vector2 home = owner != null ? (Vector2)owner.transform.position : (Vector2)transform.position;
            Vector2 toHome = home - (Vector2)transform.position;
            desired = (toHome + new Vector2(-toHome.y, toHome.x) * 0.8f).normalized * speed * 0.5f;
        }

        velocity = Vector2.Lerp(velocity, desired, turnRate * dt);
        transform.position += (Vector3)(velocity * dt);
    }

    void Burst()
    {
        float radius = burstRadius * radiusMultiplier;
        CombatQuery.DamageArea(transform.position, radius, damage, owner, 1.5f);
        FxUtil.Burst(transform.position, radius, burstColor, 0.3f);
        gameObject.SetActive(false);
    }
}
