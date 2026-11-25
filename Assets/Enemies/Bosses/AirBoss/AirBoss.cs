using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Air Boss. Hovers at the right edge tracking the player and fires bouncing mini-me projectiles.
///  0 (100-66%): rapid single shots aimed at the player.
///  1 (66-33%): slower three-way spreads.
///  2 Tempest (below 33%): tinted and faster; telegraphed radial bursts followed by five-way volleys.
/// </summary>
public class AirBoss : Boss
{
    [SerializeField] GameObject aMiniMe;
    [SerializeField] Transform shotPoint;

    [Header("Phase 0: single shots")]
    [SerializeField] float startTimeBtwAttack = 0.5f;
    [SerializeField] float launchForce = 10f;

    [Header("Phase 1: spread shots")]
    [SerializeField] float startTimeBtwAttackTriple = 1f;
    [SerializeField] float launchForceTriple = 8f;
    [Tooltip("Degrees between projectiles in a spread.")]
    [SerializeField] float spreadAngle = 15f;

    [Header("Phase 2: tempest")]
    [SerializeField] int burstCount = 12;
    [SerializeField] float burstForce = 6f;
    [SerializeField] float enragedSpeedMultiplier = 1.4f;
    [SerializeField] Color enragedColor = new Color(0.7f, 0.85f, 1f);

    [Header("Screen shake")]
    [Tooltip("Shake strength for each spread volley (phases 1 and 2).")]
    [SerializeField] float spreadShake = 0.12f;
    [Tooltip("Shake strength for the tempest's radial burst.")]
    [SerializeField] float burstShake = 0.45f;

    const int POOL_SIZE = 60;
    const float PROJECTILE_LIFETIME = 4f;
    const float HOME_VIEWPORT_X = 0.8f;

    readonly Queue<GameObject> pool = new Queue<GameObject>();
    readonly List<GameObject> inFlight = new List<GameObject>();

    void Start()
    {
        for (int i = 0; i < POOL_SIZE; i++)
        {
            GameObject projectile = Instantiate(aMiniMe, shotPoint.position, shotPoint.rotation);
            projectile.SetActive(false);
            pool.Enqueue(projectile);
        }
    }

    void Update()
    {
        if (IsDefeated || playerPos == null) return;

        FacePlayer();
        Vector3 home = new Vector3(ViewportPoint(HOME_VIEWPORT_X, 0.5f).x, playerPos.position.y, 0f);
        transform.position = Vector2.MoveTowards(transform.position, home, currentSpeed * Time.deltaTime);
    }

    protected override IEnumerator RunPhase(int phase)
    {
        switch (phase)
        {
            case 0: return SingleShotPhase();
            case 1: return SpreadPhase();
            default: return TempestPhase();
        }
    }

    IEnumerator SingleShotPhase()
    {
        while (true)
        {
            Fire(AimAtPlayer(), launchForce);
            yield return new WaitForSeconds(startTimeBtwAttack);
        }
    }

    IEnumerator SpreadPhase()
    {
        while (true)
        {
            FireSpread(3, launchForceTriple);
            Shake(spreadShake);
            yield return new WaitForSeconds(startTimeBtwAttackTriple);
        }
    }

    IEnumerator TempestPhase()
    {
        while (true)
        {
            yield return Telegraph(0.5f);
            RadialBurst();
            Shake(burstShake);
            yield return new WaitForSeconds(0.6f);

            for (int i = 0; i < 3; i++)
            {
                FireSpread(5, launchForceTriple);
                Shake(spreadShake);
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(0.8f);
        }
    }

    protected override void OnPhaseEntered(int phase)
    {
        if (phase < 2) return;
        restingColor = enragedColor;
        spriteRenderer.color = restingColor;
        currentSpeed = speed * enragedSpeedMultiplier;
    }

    Vector2 AimAtPlayer()
    {
        if (playerPos == null) return facingRight ? Vector2.right : Vector2.left;
        return ((Vector2)playerPos.position - (Vector2)shotPoint.position).normalized;
    }

    void FireSpread(int count, float force)
    {
        Vector2 aim = AimAtPlayer();
        for (int i = 0; i < count; i++)
        {
            Fire(Rotate(aim, (i - (count - 1) / 2f) * spreadAngle), force);
        }
    }

    void RadialBurst()
    {
        float offset = Random.Range(0f, 360f / burstCount); // So safe gaps aren't always in the same place.
        for (int i = 0; i < burstCount; i++)
        {
            Fire(Rotate(Vector2.right, offset + i * 360f / burstCount), burstForce);
        }
    }

    void Fire(Vector2 direction, float force)
    {
        if (pool.Count == 0) return;

        GameObject projectile = pool.Dequeue();
        inFlight.Add(projectile);
        projectile.transform.SetPositionAndRotation(shotPoint.position, shotPoint.rotation);
        projectile.GetComponent<SpriteRenderer>().flipX = direction.x > 0f;
        projectile.SetActive(true);
        projectile.GetComponent<BoxCollider2D>().enabled = true;
        projectile.GetComponent<Rigidbody2D>().linearVelocity = direction * force;
        StartCoroutine(RecallAfter(projectile));
    }

    IEnumerator RecallAfter(GameObject projectile)
    {
        yield return new WaitForSeconds(PROJECTILE_LIFETIME);
        Recall(projectile);
    }

    void Recall(GameObject projectile)
    {
        if (projectile == null) return;
        inFlight.Remove(projectile);
        projectile.GetComponent<SpriteRenderer>().flipX = false;
        projectile.SetActive(false);
        if (!pool.Contains(projectile)) pool.Enqueue(projectile);
    }

    protected override void Die()
    {
        // Clear the air when the boss goes down (Boss.Die stops the recall coroutines).
        foreach (GameObject projectile in inFlight.ToArray()) Recall(projectile);
        base.Die();
    }
}
