using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Count Vladric, the Crimson Lord: boss of the Crimson Crypt. Three phases:
///  0 Nightfall (100-66%): blood-bolt spirals, telegraphed bat-swarm lanes with a gap to slip through,
///    blood pools seeping up under the player, and aimed fans.
///  1 Crimson Ward (66-33%): raises warding coffins. While any coffin stands he is immune; breaking the
///    last one stuns him and he takes bonus damage. Adds Mist Step: he dissolves, reappears elsewhere
///    and bursts a ring of bolts.
///  2 Blood Moon (below 33%): the light turns red, he wards himself again, and adds Blood Drain: a
///    tether that drains the player's health to heal him unless they run out of its range, which
///    snaps it and stuns him. Bat lanes now sweep both ways at once.
/// </summary>
public class VampireLord : Boss
{
    const string SHEET = "CountA";
    const int WARD_PHASE = 1;
    const int BLOOD_MOON_PHASE = 2;
    const float ARENA_MARGIN = 0.12f;

    [Header("Blood bolts")]
    [SerializeField] GameObject boltPrefab;
    [SerializeField] Transform castPoint;
    [SerializeField] float boltSpeed = 4.5f;
    [SerializeField] int boltDamage = 12;
    [SerializeField] float boltLifetime = 6f;
    [SerializeField] float fanSpread = 14f;

    [Header("Bat swarm lanes")]
    [SerializeField] GameObject batPrefab;
    [SerializeField] float batSpeed = 6.5f;
    [SerializeField] float batSpacing = 0.65f;
    [SerializeField] int batDamage = 15;
    [Tooltip("Width of the safe gap in a lane.")]
    [SerializeField] float laneGap = 2.4f;
    [SerializeField] float laneWarning = 1.1f;

    [Header("Blood pools")]
    [SerializeField] float poolRadius = 1.1f;
    [SerializeField] float poolWarning = 0.9f;
    [SerializeField] float poolDuration = 5f;
    [SerializeField] int poolDamage = 6;
    [SerializeField] float poolTick = 0.5f;

    [Header("Crimson Ward")]
    [SerializeField] GameObject coffinPrefab;
    [SerializeField] int wardCoffins = 3;
    [SerializeField] int bloodMoonCoffins = 2;
    [SerializeField] float wardBreakStun = 3f;
    [SerializeField] float stunnedDamageMultiplier = 1.5f;
    [SerializeField] Color wardColor = new Color(0.7f, 0.35f, 1f, 0.45f);

    [Header("Mist Step")]
    [SerializeField] int mistRingBolts = 16;
    [SerializeField] float mistTravelTime = 0.45f;

    [Header("Blood Drain")]
    [SerializeField] float drainRange = 6f;
    [SerializeField] float drainDuration = 3.5f;
    [SerializeField] float drainTick = 0.4f;
    [SerializeField] int drainDamage = 5;
    [SerializeField] int drainHeal = 45;
    [SerializeField] float snapStun = 2f;

    [Header("Blood Moon")]
    [SerializeField] float enragedSpeedMultiplier = 1.3f;
    [SerializeField] Color enragedColor = new Color(1f, 0.7f, 0.75f);
    [SerializeField] Color bloodMoonLight = new Color(1f, 0.45f, 0.45f);

    enum Movement { Hover, Chase, Hold }

    SpriteFlipbook flipbook;
    Collider2D body;
    Movement movement;
    float hoverTime;

    readonly List<WardCoffin> coffins = new List<WardCoffin>();
    readonly List<GameObject> hazards = new List<GameObject>();
    SpriteRenderer wardShield;
    float blockFlash;
    bool wardBrokenPendingStun;
    bool misted;
    bool stunned;

    LineRenderer tether;
    Light2D globalLight;
    Color originalLightColor;
    bool lightTinted;

    bool WardUp
    {
        get
        {
            coffins.RemoveAll(c => c == null);
            return coffins.Count > 0;
        }
    }

    Vector2 CastOrigin => castPoint != null ? (Vector2)castPoint.position : (Vector2)transform.position;

    protected override void Awake()
    {
        base.Awake();
        flipbook = GetComponent<SpriteFlipbook>();
        body = GetComponent<Collider2D>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        movement = Movement.Hover;
        misted = false;
        stunned = false;
        wardBrokenPendingStun = false;
        hoverTime = 0f;
        if (body != null) body.enabled = true;
    }

    void Update()
    {
        if (IsDefeated || playerPos == null) return;

        if (blockFlash > 0f) blockFlash -= Time.deltaTime;
        UpdateWardShield();

        if (misted || stunned) return;
        FacePlayer();

        float dt = Time.deltaTime;
        switch (movement)
        {
            case Movement.Hover:
                hoverTime += dt;
                Vector3 home = ViewportPoint(0.72f + Mathf.Sin(hoverTime * 0.7f) * 0.08f, 0.5f + Mathf.Sin(hoverTime * 0.45f) * 0.22f);
                transform.position = Vector2.MoveTowards(transform.position, home, currentSpeed * dt);
                break;
            case Movement.Chase:
                transform.position = Vector2.MoveTowards(transform.position, PlayerQuery.Center, currentSpeed * 0.55f * dt);
                break;
        }
    }

    #region Phases

    protected override IEnumerator RunPhase(int phase)
    {
        switch (phase)
        {
            case 0: return NightfallPhase();
            case 1: return CrimsonWardPhase();
            default: return BloodMoonPhase();
        }
    }

    IEnumerator NightfallPhase()
    {
        yield return new WaitForSeconds(1.5f);
        while (true)
        {
            yield return Telegraph(0.5f);
            yield return BloodSpiral(2, 2.5f, 0.1f, 13f);
            yield return new WaitForSeconds(0.8f);

            yield return Telegraph(0.4f);
            yield return BatLanes(Random.value < 0.5f, false);
            yield return new WaitForSeconds(1f);

            SpawnBloodPools(3);
            yield return new WaitForSeconds(0.8f);

            for (int i = 0; i < 3; i++)
            {
                FireFan(5, boltSpeed * 1.2f);
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(1.2f);
        }
    }

    IEnumerator CrimsonWardPhase()
    {
        while (true)
        {
            yield return MistStep(false);
            yield return new WaitForSeconds(0.4f);
            yield return MistStep(false);
            yield return StunIfWardBroke();

            yield return Telegraph(0.35f);
            yield return BatLanes(true, false);
            yield return new WaitForSeconds(0.5f);
            yield return BatLanes(false, false);
            yield return new WaitForSeconds(0.8f);
            yield return StunIfWardBroke();

            yield return Telegraph(0.4f);
            SpawnBloodPools(3);
            yield return BloodSpiral(3, 2.5f, 0.09f, 14f);
            yield return new WaitForSeconds(1f);
            yield return StunIfWardBroke();
        }
    }

    IEnumerator BloodMoonPhase()
    {
        while (true)
        {
            yield return BloodDrain();
            yield return StunIfWardBroke();

            yield return MistStep(false);
            yield return Telegraph(0.3f);
            yield return BatLanes(true, true);
            yield return new WaitForSeconds(0.8f);
            yield return StunIfWardBroke();

            SpawnBloodPools(4);
            yield return BloodSpiral(4, 3f, 0.08f, -12f);
            yield return new WaitForSeconds(0.8f);
            yield return StunIfWardBroke();
        }
    }

    protected override void OnPhaseEntered(int phase)
    {
        if (phase == WARD_PHASE)
        {
            RaiseWard(wardCoffins);
        }
        else if (phase == BLOOD_MOON_PHASE)
        {
            restingColor = enragedColor;
            spriteRenderer.color = restingColor;
            currentSpeed = speed * enragedSpeedMultiplier;
            TintLight(true);
            Shake(0.6f);
            RaiseWard(bloodMoonCoffins);
        }
    }

    protected override void OnPhaseInterrupted(int phase)
    {
        EndTether();
        EndMist();
        stunned = false;
        movement = Movement.Hover;
        ClearHazards();
    }

    #endregion

    #region Damage & ward

    public override void TakeDamage(int damage)
    {
        if (misted) return;
        if (WardUp)
        {
            blockFlash = 0.15f;
            return;
        }
        if (stunned) damage = Mathf.RoundToInt(damage * stunnedDamageMultiplier);
        base.TakeDamage(damage);
    }

    void RaiseWard(int count)
    {
        if (coffinPrefab == null) return;
        Shake(0.3f);

        var placed = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            Vector2 position = FindOpenSpot(placed, 3f);
            placed.Add(position);
            WardCoffin coffin = Instantiate(coffinPrefab, position, Quaternion.identity).GetComponent<WardCoffin>();
            coffin.Broken += OnCoffinBroken;
            coffins.Add(coffin);
        }
        EnsureWardShield();
    }

    void OnCoffinBroken(WardCoffin coffin)
    {
        coffins.Remove(coffin);
        if (coffins.Count > 0 || IsDefeated) return;

        wardBrokenPendingStun = true;
        Shake(0.5f);
        FxUtil.Burst(transform.position, 2f, new Color(0.9f, 0.8f, 1f, 0.8f), 0.5f, ringOnly: true);
    }

    IEnumerator StunIfWardBroke()
    {
        if (!wardBrokenPendingStun) yield break;
        wardBrokenPendingStun = false;
        yield return Stun(wardBreakStun);
    }

    IEnumerator Stun(float seconds)
    {
        stunned = true;
        spriteRenderer.color = new Color(0.65f, 0.65f, 0.8f);
        FxUtil.Burst(transform.position, 1.2f, new Color(1f, 1f, 0.6f, 0.7f), 0.3f, ringOnly: true);
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            // Dizzy wobble.
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 12f) * 8f);
            yield return null;
        }
        transform.rotation = Quaternion.identity;
        spriteRenderer.color = restingColor;
        stunned = false;
    }

    void EnsureWardShield()
    {
        if (wardShield != null) return;
        var go = new GameObject("WardShield");
        go.transform.SetParent(transform, false);
        wardShield = go.AddComponent<SpriteRenderer>();
        wardShield.sprite = FxUtil.Ring;
        wardShield.sortingLayerName = spriteRenderer.sortingLayerName;
        wardShield.sortingOrder = spriteRenderer.sortingOrder + 1;
    }

    void UpdateWardShield()
    {
        if (wardShield == null) return;
        bool up = WardUp && !misted;
        wardShield.enabled = up;
        if (!up) return;

        FxUtil.SetWorldScale(wardShield.transform, 2.4f + Mathf.Sin(Time.time * 4f) * 0.1f);
        Color color = wardColor;
        if (blockFlash > 0f) color = new Color(1f, 1f, 1f, 0.9f);
        wardShield.color = color;
    }

    #endregion

    #region Attacks

    IEnumerator BloodSpiral(int arms, float duration, float interval, float turnPerShot)
    {
        float angle = Random.Range(0f, 360f);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            for (int arm = 0; arm < arms; arm++)
            {
                FireBolt(Rotate(Vector2.right, angle + arm * 360f / arms), boltSpeed);
            }
            angle += turnPerShot;
            elapsed += interval;
            yield return new WaitForSeconds(interval);
        }
    }

    void FireFan(int count, float speed)
    {
        Vector2 aim = (PlayerQuery.Center - CastOrigin).normalized;
        for (int i = 0; i < count; i++)
        {
            FireBolt(Rotate(aim, (i - (count - 1) / 2f) * fanSpread), speed);
        }
    }

    void RingBurst(int count, float speed)
    {
        float offset = Random.Range(0f, 360f / count);
        for (int i = 0; i < count; i++)
        {
            FireBolt(Rotate(Vector2.right, offset + i * 360f / count), speed);
        }
    }

    void FireBolt(Vector2 direction, float speed)
    {
        if (boltPrefab == null) return;
        PrefabPool.Get<EnemyBullet>(boltPrefab, CastOrigin).Launch(direction * speed, boltDamage, boltLifetime);
    }

    /// <summary>
    /// Bats sweep across the arena in a wall with one gap. Warning bands mark where they'll fly first.
    /// With <paramref name="both"/>, a horizontal and a vertical wall come at once: stand where the gaps cross.
    /// </summary>
    IEnumerator BatLanes(bool horizontalSweep, bool both)
    {
        Vector3 min = ViewportPoint(0f, 0f);
        Vector3 max = ViewportPoint(1f, 1f);
        Vector2 playerPoint = PlayerQuery.Center;

        var sweeps = new List<(bool horizontal, float gap, bool forward)>();
        sweeps.Add((horizontalSweep, PickGap(horizontalSweep, playerPoint, min, max), Random.value < 0.5f));
        if (both) sweeps.Add((!horizontalSweep, PickGap(!horizontalSweep, playerPoint, min, max), Random.value < 0.5f));

        var bands = new List<SpriteRenderer>();
        foreach (var sweep in sweeps) AddWarningBands(sweep.horizontal, sweep.gap, min, max, bands);

        float elapsed = 0f;
        while (elapsed < laneWarning)
        {
            elapsed += Time.deltaTime;
            float alpha = 0.12f + Mathf.PingPong(elapsed * 2f, 0.18f);
            foreach (SpriteRenderer band in bands) if (band != null) band.color = new Color(0.9f, 0.1f, 0.15f, alpha);
            yield return null;
        }
        foreach (SpriteRenderer band in bands) if (band != null) Destroy(band.gameObject);

        foreach (var sweep in sweeps) LaunchBatWall(sweep.horizontal, sweep.gap, sweep.forward, min, max);
    }

    float PickGap(bool horizontalSweep, Vector2 around, Vector3 min, Vector3 max)
    {
        // A horizontal sweep flies along x, so its gap is a range of y (and vice versa).
        float low = (horizontalSweep ? min.y : min.x) + laneGap;
        float high = (horizontalSweep ? max.y : max.x) - laneGap;
        float center = (horizontalSweep ? around.y : around.x) + Random.Range(-2f, 2f);
        return Mathf.Clamp(center, low, high);
    }

    void AddWarningBands(bool horizontalSweep, float gap, Vector3 min, Vector3 max, List<SpriteRenderer> bands)
    {
        float gapLow = gap - laneGap / 2f;
        float gapHigh = gap + laneGap / 2f;
        if (horizontalSweep)
        {
            bands.Add(Band(new Vector2(min.x, min.y), new Vector2(max.x, gapLow)));
            bands.Add(Band(new Vector2(min.x, gapHigh), new Vector2(max.x, max.y)));
        }
        else
        {
            bands.Add(Band(new Vector2(min.x, min.y), new Vector2(gapLow, max.y)));
            bands.Add(Band(new Vector2(gapHigh, min.y), new Vector2(max.x, max.y)));
        }
    }

    SpriteRenderer Band(Vector2 from, Vector2 to)
    {
        Vector2 center = (from + to) / 2f;
        SpriteRenderer band = FxUtil.CreateSprite("LaneWarning", FxUtil.Square, center, 1f, new Color(0.9f, 0.1f, 0.15f, 0.15f));
        band.transform.localScale = new Vector3(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y), 1f);
        hazards.Add(band.gameObject);
        return band;
    }

    void LaunchBatWall(bool horizontalSweep, float gap, bool forward, Vector3 min, Vector3 max)
    {
        if (batPrefab == null) return;

        float span = horizontalSweep ? max.x - min.x : max.y - min.y;
        float lifetime = (span + 2f) / batSpeed;
        float alongStart = horizontalSweep ? (forward ? min.x - 0.5f : max.x + 0.5f) : (forward ? min.y - 0.5f : max.y + 0.5f);
        Vector2 velocity = (horizontalSweep ? Vector2.right : Vector2.up) * (forward ? batSpeed : -batSpeed);
        float crossMin = horizontalSweep ? min.y : min.x;
        float crossMax = horizontalSweep ? max.y : max.x;

        for (float cross = crossMin + batSpacing / 2f; cross < crossMax; cross += batSpacing)
        {
            if (Mathf.Abs(cross - gap) < laneGap / 2f) continue;
            Vector2 position = horizontalSweep ? new Vector2(alongStart, cross) : new Vector2(cross, alongStart);
            PrefabPool.Get<EnemyBullet>(batPrefab, position).Launch(velocity, batDamage, lifetime);
        }
    }

    void SpawnBloodPools(int count)
    {
        Vector2 center = PlayerQuery.Center;
        for (int i = 0; i < count; i++)
        {
            // The first lands right under the player; the rest close by to cut off escape routes.
            Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle.normalized * Random.Range(1.6f, 3f);
            Vector2 position = ClampToArena(center + offset, ARENA_MARGIN);
            hazards.Add(BloodPool.Spawn(position, poolRadius, poolWarning, poolDuration, poolDamage, poolTick).gameObject);
        }
    }

    /// <summary>Dissolves into mist, glides to a new spot (marked first) and reappears with a ring of bolts.</summary>
    IEnumerator MistStep(bool nearPlayer)
    {
        misted = true;
        if (body != null) body.enabled = false;
        if (flipbook != null) flipbook.SetFrames(FxUtil.LoadMobFrames(SHEET, 8, 4), 10f);

        yield return FadeTo(0.15f, 0.25f);

        Vector2 destination = nearPlayer
            ? (Vector2)ClampToArena(PlayerQuery.Center + Random.insideUnitCircle.normalized * 3f, ARENA_MARGIN)
            : FindOpenSpot(null, 4f);
        SpriteRenderer marker = FxUtil.Telegraph(destination, 1f, new Color(0.6f, 0.2f, 0.9f, 0.2f));
        hazards.Add(marker.gameObject);

        Vector2 start = transform.position;
        float elapsed = 0f;
        while (elapsed < mistTravelTime)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector2.Lerp(start, destination, Mathf.SmoothStep(0f, 1f, elapsed / mistTravelTime));
            yield return null;
        }
        Destroy(marker.gameObject);

        EndMist();
        yield return FadeTo(1f, 0.2f);
        RingBurst(mistRingBolts, boltSpeed);
        yield return new WaitForSeconds(0.3f);
    }

    void EndMist()
    {
        if (!misted) return;
        misted = false;
        if (body != null) body.enabled = true;
        if (flipbook != null) flipbook.SetFrames(FxUtil.LoadMobFrames(SHEET, 1, 4), 6f);
    }

    IEnumerator FadeTo(float alpha, float duration)
    {
        float from = spriteRenderer.color.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            Color color = spriteRenderer.color;
            color.a = Mathf.Lerp(from, alpha, elapsed / duration);
            spriteRenderer.color = color;
            yield return null;
        }
        Color final = spriteRenderer.color;
        final.a = alpha;
        spriteRenderer.color = final;
    }

    /// <summary>
    /// Latches a blood tether onto the player, draining their health to heal himself while he creeps
    /// closer. Getting out of range (shown by a ring) snaps the tether and stuns him.
    /// </summary>
    IEnumerator BloodDrain()
    {
        if (Vector2.Distance(transform.position, PlayerQuery.Center) > drainRange * 0.8f)
        {
            yield return MistStep(true);
        }

        yield return Telegraph(0.5f);

        SpriteRenderer rangeRing = FxUtil.CreateSprite("DrainRange", FxUtil.Ring, transform.position, drainRange * 2f,
            new Color(0.9f, 0.1f, 0.2f, 0.35f));
        hazards.Add(rangeRing.gameObject);
        CreateTether();
        movement = Movement.Chase;

        float elapsed = 0f;
        float tick = drainTick;
        bool snapped = false;
        while (elapsed < drainDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            Vector2 target = PlayerQuery.Center;
            rangeRing.transform.position = transform.position;

            if (Vector2.Distance(transform.position, target) > drainRange)
            {
                snapped = true;
                break;
            }

            tether.SetPosition(0, CastOrigin);
            tether.SetPosition(1, target);
            tether.widthMultiplier = 0.08f + Mathf.PingPong(elapsed, 0.08f);

            tick -= dt;
            if (tick <= 0f)
            {
                tick = drainTick;
                IPlayer victim = PlayerQuery.Player;
                if (victim != null) victim.TakeDamage(drainDamage);
                Heal(drainHeal);
                FxUtil.Burst(target, 0.35f, new Color(0.9f, 0.05f, 0.1f, 0.7f), 0.2f);
            }
            yield return null;
        }

        movement = Movement.Hover;
        EndTether();
        Destroy(rangeRing.gameObject);

        if (snapped)
        {
            FxUtil.Burst(transform.position, 1.5f, new Color(1f, 0.3f, 0.3f, 0.7f), 0.3f, ringOnly: true);
            yield return Stun(snapStun);
        }
    }

    void CreateTether()
    {
        var go = new GameObject("BloodTether");
        tether = go.AddComponent<LineRenderer>();
        tether.useWorldSpace = true;
        tether.positionCount = 2;
        tether.startColor = new Color(0.6f, 0f, 0.05f);
        tether.endColor = new Color(1f, 0.2f, 0.25f);
        tether.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) tether.material = new Material(shader);
        tether.sortingLayerName = FxUtil.OVERLAY_LAYER;
        tether.sortingOrder = 10;
        hazards.Add(go);
    }

    void EndTether()
    {
        if (tether != null) Destroy(tether.gameObject);
        tether = null;
    }

    #endregion

    #region Helpers & cleanup

    /// <summary>A spot inside the arena away from the player, terrain and the given points.</summary>
    Vector2 FindOpenSpot(List<Vector2> avoid, float minPlayerDistance)
    {
        int terrainMask = LayerMask.GetMask("Terrain");
        Vector2 player = PlayerQuery.Center;
        Vector2 best = ViewportPoint(0.5f, 0.5f);
        for (int attempt = 0; attempt < 30; attempt++)
        {
            Vector2 candidate = ViewportPoint(Random.Range(0.15f, 0.85f), Random.Range(0.15f, 0.85f));
            if (Vector2.Distance(candidate, player) < minPlayerDistance) continue;
            if (Physics2D.OverlapCircle(candidate, 0.6f, terrainMask) != null) continue;

            bool crowded = false;
            if (avoid != null)
            {
                foreach (Vector2 other in avoid) if (Vector2.Distance(other, candidate) < 2.5f) crowded = true;
            }
            if (crowded) continue;
            return candidate;
        }
        return best;
    }

    void TintLight(bool on)
    {
        if (on)
        {
            if (globalLight == null) globalLight = FindGlobalLight();
            if (globalLight == null || lightTinted) return;
            originalLightColor = globalLight.color;
            globalLight.color = bloodMoonLight;
            lightTinted = true;
        }
        else if (lightTinted && globalLight != null)
        {
            globalLight.color = originalLightColor;
            lightTinted = false;
        }
    }

    static Light2D FindGlobalLight()
    {
        foreach (Light2D light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (light.lightType == Light2D.LightType.Global) return light;
        }
        return null;
    }

    void ClearHazards()
    {
        foreach (GameObject hazard in hazards) if (hazard != null) Destroy(hazard);
        hazards.Clear();
    }

    protected override void Die()
    {
        if (IsDefeated) return;
        ClearHazards();
        EndTether();
        foreach (WardCoffin coffin in coffins) if (coffin != null) Destroy(coffin.gameObject);
        coffins.Clear();
        if (wardShield != null) wardShield.enabled = false;
        PrefabPool.DeactivateAll(boltPrefab);
        PrefabPool.DeactivateAll(batPrefab);
        TintLight(false);
        transform.rotation = Quaternion.identity;
        base.Die();
    }

    void OnDisable()
    {
        TintLight(false);
        ClearHazards();
        EndTether();
    }

    #endregion
}
