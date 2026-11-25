using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Mushroom Boss. Three phases:
///  0 Bloom (100-60%): aimed mushroom lines, a spore bomb barrage, mushroom patches that spawn minions.
///  1 Spore Storm (60-25%): fanned mushroom lines, denser barrages, and a leap slam.
///  2 Enraged (below 25%): red tint, faster; chained leap slams that land on the player with a
///    shockwave and a ring of spore bombs, broken up by wide mushroom fans.
/// Gas clouds drift across the arena throughout, more often in later phases.
/// </summary>
public class MushroomBoss : Boss
{
    const int ENRAGED_PHASE = 2;

    [Header("Mushroom lines")]
    [SerializeField] GameObject mushroomPrefab;
    [Tooltip("Seconds between each mushroom along a line.")]
    [SerializeField] float spawnInterval = 0.125f;
    [SerializeField] float maxDistance = 20f;
    [Tooltip("Distance between mushrooms along a line.")]
    [SerializeField] float spawnOffset = 0.75f;
    [Tooltip("Where lines and spore bombs come from.")]
    [SerializeField] Transform ogSpawnPoint;
    [Tooltip("Degrees between lines in a fan.")]
    [SerializeField] float fanSpread = 22f;

    [Header("Spore bombs")]
    [SerializeField] GameObject sporeBombPrefab;
    [Tooltip("Length of a barrage in phase 0.")]
    [SerializeField] float attackDuration = 10f;
    [SerializeField] float bombSpawnInterval = 0.5f;
    [Tooltip("How far around the player bombs land; also the minimum spacing between patches.")]
    [SerializeField] float spawnRadius = 4f;
    [SerializeField] int sporeRingCount = 8;

    [Header("Mushroom patches")]
    [SerializeField] GameObject mushroomPatchPrefab;
    [Tooltip("Maximum patches alive at once.")]
    [SerializeField] int maxPatches = 3;
    [SerializeField] LayerMask terrainLayer;
    [SerializeField] float terrainCheckRadius = 1f;

    [Header("Leap slam")]
    [SerializeField] float jumpHeight = 5f;
    [SerializeField] float jumpDuration = 1f;
    [SerializeField] float slamRadius = 2.5f;
    [SerializeField] int slamDamage = 30;
    [SerializeField] float slamKnockback = 8f;

    [Header("Gas clouds")]
    [SerializeField] GameObject gasCloudPrefab;
    [SerializeField] int numberOfClouds = 5;
    [Tooltip("Seconds between gas waves, per phase.")]
    [SerializeField] float[] gasIntervals = { 10f, 8f, 6f };

    [Header("Enrage")]
    [SerializeField] float enragedSpeedMultiplier = 1.35f;
    [SerializeField] Color enragedColor = new Color(1f, 0.65f, 0.65f);

    const float ARENA_MARGIN = 0.12f;
    const float HOME_VIEWPORT_X = 0.9f;
    const int PATCH_PLACEMENT_ATTEMPTS = 30;
    const float PATCH_MIN_PLAYER_DISTANCE = 2.5f;

    Shockwave shockwave;
    readonly List<GameObject> livePatches = new List<GameObject>();
    GameObject leapShadow;
    bool isLeaping;

    void Start()
    {
        shockwave = GetComponent<Shockwave>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        isLeaping = false;
        StartCoroutine(GasLoop());
    }

    void Update()
    {
        if (IsDefeated || playerPos == null || isLeaping) return;

        FacePlayer();

        // Outside the enraged phase, hover at the right edge tracking the player's height.
        if (Phase < ENRAGED_PHASE)
        {
            Vector3 home = new Vector3(ViewportPoint(HOME_VIEWPORT_X, 0.5f).x, playerPos.position.y, 0f);
            transform.position = Vector2.MoveTowards(transform.position, home, currentSpeed * Time.deltaTime);
        }
    }

    #region Phases

    protected override IEnumerator RunPhase(int phase)
    {
        switch (phase)
        {
            case 0: return BloomPhase();
            case 1: return SporeStormPhase();
            default: return EnragedPhase();
        }
    }

    IEnumerator BloomPhase()
    {
        yield return new WaitForSeconds(2f);
        while (true)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return Telegraph(0.4f);
                yield return MushroomLines(1);
                yield return new WaitForSeconds(0.8f);
            }

            yield return Telegraph(0.6f);
            yield return SporeBarrage(attackDuration, bombSpawnInterval);
            yield return new WaitForSeconds(1f);

            yield return GrowPatches();
            yield return new WaitForSeconds(2f);
        }
    }

    IEnumerator SporeStormPhase()
    {
        while (true)
        {
            for (int i = 0; i < 2; i++)
            {
                yield return Telegraph(0.35f);
                yield return MushroomLines(3);
                yield return new WaitForSeconds(0.6f);
            }

            yield return Telegraph(0.5f);
            yield return SporeBarrage(attackDuration * 0.7f, bombSpawnInterval * 0.6f);

            yield return GrowPatches();
            yield return new WaitForSeconds(1.5f);

            yield return LeapSlam(shockwaveRings: 2, sporeRing: false);
            yield return new WaitForSeconds(1.5f);
        }
    }

    IEnumerator EnragedPhase()
    {
        while (true)
        {
            for (int i = 0; i < 2; i++)
            {
                yield return LeapSlam(shockwaveRings: 3, sporeRing: true);
                yield return new WaitForSeconds(0.8f);
            }

            yield return Telegraph(0.3f);
            yield return MushroomLines(5);
            yield return new WaitForSeconds(1f);
        }
    }

    protected override void OnPhaseEntered(int phase)
    {
        if (phase == 1)
        {
            SpawnGasClouds(); // The "storm" announces itself.
        }
        else if (phase == ENRAGED_PHASE)
        {
            restingColor = enragedColor;
            spriteRenderer.color = restingColor;
            currentSpeed = speed * enragedSpeedMultiplier;
        }
    }

    protected override void OnPhaseInterrupted(int phase)
    {
        isLeaping = false;
        if (leapShadow != null) Destroy(leapShadow);
    }

    #endregion

    #region Attacks

    /// <summary>Lines of mushrooms erupting toward where the player is now. More lines fan out.</summary>
    IEnumerator MushroomLines(int lineCount)
    {
        Vector2 origin = ogSpawnPoint.position;
        Vector2 aim = playerPos != null ? ((Vector2)playerPos.position - origin).normalized : Vector2.left;
        int steps = Mathf.CeilToInt(maxDistance / spawnOffset);

        for (int step = 1; step <= steps; step++)
        {
            for (int line = 0; line < lineCount; line++)
            {
                float angle = (line - (lineCount - 1) / 2f) * fanSpread;
                Vector2 position = origin + Rotate(aim, angle) * step * spawnOffset;
                Instantiate(mushroomPrefab, position, Quaternion.identity);
            }
            yield return new WaitForSeconds(spawnInterval);
        }
    }

    IEnumerator SporeBarrage(float duration, float interval)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (playerPos != null)
            {
                Vector2 target = (Vector2)playerPos.position + Random.insideUnitCircle * spawnRadius;
                LaunchSporeBomb(ogSpawnPoint.position, target);
            }
            elapsed += interval;
            yield return new WaitForSeconds(interval);
        }
    }

    void SporeRing(Vector3 center)
    {
        for (int i = 0; i < sporeRingCount; i++)
        {
            float angle = i * 360f / sporeRingCount;
            Vector2 target = (Vector2)center + Rotate(Vector2.right, angle) * spawnRadius * 0.75f;
            LaunchSporeBomb(center, target);
        }
    }

    void LaunchSporeBomb(Vector3 from, Vector2 target)
    {
        GameObject bomb = Instantiate(sporeBombPrefab, from, Quaternion.identity);
        bomb.GetComponent<SporeBomb>().Initialize(target);
    }

    /// <summary>Grows patches until <see cref="maxPatches"/> are alive, spaced apart and away from terrain.</summary>
    IEnumerator GrowPatches()
    {
        livePatches.RemoveAll(patch => patch == null);

        while (livePatches.Count < maxPatches)
        {
            if (!TryFindPatchPosition(out Vector2 position)) yield break; // Arena too crowded; try again next cycle.
            livePatches.Add(Instantiate(mushroomPatchPrefab, position, Quaternion.identity));
            yield return new WaitForSeconds(0.3f);
        }
    }

    bool TryFindPatchPosition(out Vector2 position)
    {
        // Try with full terrain clearance first, then relax it so placement can't stall the fight.
        foreach (float terrainClearance in new[] { terrainCheckRadius, terrainCheckRadius * 0.5f })
        {
            for (int attempt = 0; attempt < PATCH_PLACEMENT_ATTEMPTS; attempt++)
            {
                position = new Vector2(Random.Range(0.15f, 0.85f), Random.Range(0.15f, 0.85f));
                position = ViewportPoint(position.x, position.y);
                if (IsValidPatchPosition(position, terrainClearance)) return true;
            }
        }
        position = default;
        return false;
    }

    bool IsValidPatchPosition(Vector2 position, float terrainClearance)
    {
        foreach (GameObject patch in livePatches)
        {
            if (Vector2.Distance(patch.transform.position, position) < spawnRadius) return false;
        }
        if (playerPos != null && Vector2.Distance(playerPos.position, position) < PATCH_MIN_PLAYER_DISTANCE) return false;
        return Physics2D.OverlapCircle(position, terrainClearance, terrainLayer) == null;
    }

    /// <summary>
    /// Leaps onto where the player is standing. A shadow marks the landing spot while the boss
    /// telegraphs; landing hurts anyone in the slam radius and sends out a shockwave.
    /// </summary>
    IEnumerator LeapSlam(int shockwaveRings, bool sporeRing)
    {
        if (playerPos == null) yield break;

        Vector3 start = transform.position;
        Vector3 target = ClampToArena(playerPos.position, ARENA_MARGIN);
        leapShadow = CreateShadow(target);

        yield return Telegraph(0.6f);

        isLeaping = true;
        float elapsed = 0f;
        while (elapsed < jumpDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / jumpDuration);
            transform.position = Vector3.Lerp(start, target, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * jumpHeight;
            if (leapShadow != null) leapShadow.transform.localScale = ShadowScale(Mathf.Lerp(0.5f, 1f, t));
            yield return null;
        }

        transform.position = target;
        if (leapShadow != null) Destroy(leapShadow);
        isLeaping = false;

        SlamImpact(shockwaveRings, sporeRing);
        yield return new WaitForSeconds(0.4f);
    }

    void SlamImpact(int shockwaveRings, bool sporeRing)
    {
        Shake(0.5f);
        if (shockwave != null) shockwave.TriggerShockwave(shockwaveRings);
        if (sporeRing) SporeRing(transform.position);

        if (player != null && Vector2.Distance(playerPos.position, transform.position) <= slamRadius)
        {
            player.TakeDamage(slamDamage);
            player.ApplyKnockback(playerPos.position - transform.position, slamKnockback, 0.2f);
        }
    }

    GameObject CreateShadow(Vector3 position)
    {
        var shadow = new GameObject("MushroomBoss Shadow");
        shadow.transform.position = position;
        shadow.transform.localScale = ShadowScale(0.5f);

        var shadowRenderer = shadow.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = spriteRenderer.sprite;
        shadowRenderer.color = new Color(0f, 0f, 0f, 0.35f);
        shadowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        shadowRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
        return shadow;
    }

    Vector3 ShadowScale(float size)
    {
        Vector3 bossScale = transform.localScale;
        return new Vector3(Mathf.Abs(bossScale.x) * size, Mathf.Abs(bossScale.y) * size * 0.35f, 1f);
    }

    #endregion

    #region Gas clouds

    IEnumerator GasLoop()
    {
        yield return new WaitForSeconds(5f);
        while (true)
        {
            SpawnGasClouds();
            yield return new WaitForSeconds(gasIntervals[Mathf.Min(Phase, gasIntervals.Length - 1)]);
        }
    }

    void SpawnGasClouds()
    {
        Vector3 min = ViewportPoint(0f, 0f);
        Vector3 max = ViewportPoint(1f, 1f);
        for (int i = 0; i < numberOfClouds; i++)
        {
            Vector2 position = new Vector2(Random.Range(min.x, max.x), Random.Range(min.y, max.y));
            GameObject cloud = Instantiate(gasCloudPrefab, position, Quaternion.identity);
            if (cloud.TryGetComponent(out GasCloud gas)) gas.Initialize(8f, Random.Range(1f, 2f));
        }
    }

    #endregion

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, slamRadius);
    }
}
