using System;
using UnityEngine;

/// <summary>
/// A coffin the Vampire Lord raises to ward himself. While any stand he can't be hurt.
/// Coffins can be destroyed by any player attack, and periodically release bats if left alone.
/// </summary>
public class WardCoffin : Damagable
{
    [SerializeField] int maxHp = 450;
    [SerializeField] GameObject minionPrefab;
    [SerializeField] float minionInterval = 6f;
    [SerializeField] float riseTime = 0.5f;

    public event Action<WardCoffin> Broken;

    int hp;
    float minionTimer;
    float riseTimer;
    float hitFlash;
    bool broken;
    SpriteRenderer spriteRenderer;
    Vector3 baseScale;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;
    }

    void OnEnable()
    {
        hp = maxHp;
        broken = false;
        minionTimer = minionInterval * UnityEngine.Random.Range(0.6f, 1f);
        riseTimer = 0f;
        transform.localScale = new Vector3(baseScale.x, 0.01f, baseScale.z);
        FxUtil.Burst(transform.position, 0.8f, new Color(0.6f, 0.2f, 0.8f, 0.6f), 0.4f, ringOnly: true);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (riseTimer < riseTime)
        {
            riseTimer += dt;
            transform.localScale = new Vector3(baseScale.x, baseScale.y * Mathf.Clamp01(riseTimer / riseTime), baseScale.z);
        }

        if (hitFlash > 0f)
        {
            hitFlash -= dt;
            spriteRenderer.color = hitFlash > 0f ? new Color(1f, 0.6f, 0.6f) : Color.white;
        }

        if (!GameManager.IsPlaying || minionPrefab == null) return;

        minionTimer -= dt;
        // Rattle shortly before a bat bursts out.
        if (minionTimer < 0.6f) transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 50f) * 6f);
        if (minionTimer <= 0f)
        {
            minionTimer = minionInterval;
            transform.localRotation = Quaternion.identity;
            ReleaseMinion();
        }
    }

    void ReleaseMinion()
    {
        GameObject minion = PrefabPool.Get(minionPrefab, transform.position + Vector3.up * 0.3f, Quaternion.identity);
        if (minion.TryGetComponent(out Enemy enemy)) enemy.Init(null, PlayerQuery.Player);
        FxUtil.Burst(transform.position, 0.5f, new Color(0.5f, 0.1f, 0.2f, 0.6f), 0.25f);
    }

    public override void TakeDamage(int damage)
    {
        if (broken || damage <= 0) return;
        hp -= damage;
        hitFlash = 0.1f;
        if (hp <= 0) Break();
    }

    void Break()
    {
        broken = true;
        FxUtil.Burst(transform.position, 1.2f, new Color(0.7f, 0.3f, 0.9f, 0.8f), 0.4f);
        FxUtil.Burst(transform.position, 1.6f, new Color(0.9f, 0.9f, 1f, 0.6f), 0.5f, ringOnly: true);

        // Arrows/axes stuck in the coffin belong to the player's weapon pools; hand them back.
        foreach (Projectile projectile in GetComponentsInChildren<Projectile>(true))
        {
            projectile.transform.SetParent(null);
            projectile.gameObject.SetActive(false);
        }

        Broken?.Invoke(this);
        Destroy(gameObject);
    }
}
