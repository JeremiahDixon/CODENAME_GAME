using UnityEngine;

/// <summary>
/// Ranged "kiter" enemy. Keeps a preferred distance from the player, picks firing spots that have
/// line of sight and don't require walking past the player, leads its shots based on the player's
/// movement, relocates after a few shots, and backs off when the player closes in.
/// Shoot() is called by an animation event on WitchShoot.anim.
/// </summary>
public class Witch : Enemy
{
    const int POSITION_SAMPLES = 20;
    const float ARRIVE_DISTANCE = 0.1f;
    const float VELOCITY_SMOOTHING = 8f;

    [Header("Combat Settings")]
    public GameObject laserPrefab;
    public Transform firePoint;
    [Tooltip("Seconds between shots.")]
    public float fireRate = 1f;
    public float laserSpeed = 7f;
    [Tooltip("How much of the player's movement to lead shots by (0 = aim at player, 1 = perfect intercept).")]
    [Range(0f, 1f)] public float leadAccuracy = 0.75f;
    [Tooltip("Random spread added to each shot, in degrees.")]
    public float aimSpread = 4f;
    [Tooltip("Delay after arriving at a spot before the first shot, so attacks are readable.")]
    public float aimDelay = 0.5f;
    [Tooltip("Shots fired from one spot before relocating.")]
    public int shotsPerPosition = 2;

    [Header("Movement Settings")]
    public float edgePadding = 0.1f;
    [Tooltip("Max time spent at one spot before relocating.")]
    public float idleDuration = 4f;
    [Tooltip("If the player gets closer than this, the witch flees.")]
    public float minPlayerDistance = 3.5f;
    [Tooltip("Distance the witch tries to keep from the player.")]
    public float preferredDistance = 6f;
    [Tooltip("How far from the preferred distance is still acceptable.")]
    public float rangeTolerance = 1.5f;
    [Tooltip("How far around the player (degrees) the witch will strafe when relocating.")]
    public float strafeArc = 70f;
    public float fleeSpeedMultiplier = 1.3f;

    [Header("Terrain Avoidance")]
    public LayerMask terrainLayer;
    public float terrainCheckRadius = 1f;

    enum State { Repositioning, Attacking, Fleeing }
    State currentState;

    Vector2 targetPosition;
    float stateTimer;
    float fireCountdown;
    int shotsAtPosition;

    GameObject laserInstance;
    Laser laserScript;

    Vector2 lastPlayerPos;
    Vector2 playerVelocity;

    void Start()
    {
        if (firePoint == null)
        {
            Debug.LogError("FirePoint is not assigned in Witch script!");
            return;
        }

        if (laserPrefab != null)
        {
            laserInstance = Instantiate(laserPrefab, firePoint.position, Quaternion.identity);
            laserInstance.SetActive(false);
            laserScript = laserInstance.GetComponent<Laser>();
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (playerPos != null) lastPlayerPos = playerPos.position;
        playerVelocity = Vector2.zero;
        EnterReposition();
    }

    void Update()
    {
        if (playerPos == null || firePoint == null) return;

        TrackPlayerVelocity();

        switch (currentState)
        {
            case State.Repositioning: UpdateReposition(); break;
            case State.Attacking: UpdateAttack(); break;
            case State.Fleeing: UpdateFlee(); break;
        }

        FacePlayer();
        transform.position = new Vector3(transform.position.x, transform.position.y, 0);
    }

    // ---------- States ----------

    void EnterReposition()
    {
        currentState = State.Repositioning;
        targetPosition = playerPos != null ? FindBestPosition(fleeing: false) : (Vector2)transform.position;
        SetWalking(true);
    }

    void UpdateReposition()
    {
        if (DistanceToPlayer() < minPlayerDistance) { EnterFlee(); return; }

        MoveTowardsTarget(currentSpeed);
        if (Vector2.Distance(transform.position, targetPosition) < ARRIVE_DISTANCE) EnterAttack();
    }

    void EnterAttack()
    {
        currentState = State.Attacking;
        stateTimer = idleDuration;
        shotsAtPosition = 0;
        fireCountdown = Mathf.Max(fireCountdown, aimDelay);
        SetWalking(false);
    }

    void UpdateAttack()
    {
        float distance = DistanceToPlayer();
        if (distance < minPlayerDistance) { EnterFlee(); return; }

        stateTimer -= Time.deltaTime;
        bool tooFar = distance > preferredDistance + rangeTolerance * 2f;
        bool doneHere = shotsAtPosition >= shotsPerPosition && !IsLaserActive();
        bool hasSight = HasLineOfSight(firePoint.position, playerPos.position);

        if (stateTimer <= 0f || tooFar || doneHere || !hasSight || !IsInCameraView(transform.position))
        {
            EnterReposition();
            return;
        }

        HandleShooting();
    }

    void EnterFlee()
    {
        currentState = State.Fleeing;
        targetPosition = FindBestPosition(fleeing: true);
        SetWalking(true);
    }

    void UpdateFlee()
    {
        // Safe again: go find a proper firing spot.
        if (DistanceToPlayer() > preferredDistance - rangeTolerance) { EnterReposition(); return; }

        // Re-plan if we reached the spot or the player cut us off.
        bool arrived = Vector2.Distance(transform.position, targetPosition) < ARRIVE_DISTANCE;
        if (arrived || DistanceToPlayer(targetPosition) < minPlayerDistance)
        {
            targetPosition = FindBestPosition(fleeing: true);
        }

        MoveTowardsTarget(currentSpeed * fleeSpeedMultiplier);
    }

    // ---------- Positioning ----------

    /// <summary>
    /// Samples spots around the player and scores them. Attacking prefers spots near the preferred range,
    /// a short strafe from where we are now. Fleeing prefers spots directly away from the player.
    /// Spots near terrain, without line of sight, or that require walking past the player are rejected/penalised.
    /// </summary>
    Vector2 FindBestPosition(bool fleeing)
    {
        Vector2 self = transform.position;
        Vector2 player = playerPos.position;
        Vector2 fromPlayer = self - player;
        float currentAngle = fromPlayer.sqrMagnitude > 0.001f
            ? Mathf.Atan2(fromPlayer.y, fromPlayer.x) * Mathf.Rad2Deg
            : Random.Range(0f, 360f);

        Vector2 best = self;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < POSITION_SAMPLES; i++)
        {
            // Spread samples over the whole circle but bias toward the desired arc.
            float arc = fleeing ? 90f : strafeArc;
            float offset = i < POSITION_SAMPLES / 2 ? Random.Range(-arc, arc) : Random.Range(-180f, 180f);
            float angle = (currentAngle + offset) * Mathf.Deg2Rad;
            float radius = preferredDistance + Random.Range(-rangeTolerance, rangeTolerance);

            Vector2 candidate = ClampToCameraBounds(player + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            if (IsNearTerrain(candidate)) continue;

            float score = ScorePosition(candidate, self, player, Mathf.Abs(offset), fleeing);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        // Nothing valid (e.g. boxed in by terrain): step directly away from the player.
        if (float.IsNegativeInfinity(bestScore))
        {
            Vector2 away = fromPlayer.sqrMagnitude > 0.001f ? fromPlayer.normalized : Random.insideUnitCircle.normalized;
            best = ClampToCameraBounds(self + away * 2f);
        }

        return best;
    }

    float ScorePosition(Vector2 candidate, Vector2 self, Vector2 player, float angleOffset, bool fleeing)
    {
        float distToPlayer = Vector2.Distance(candidate, player);
        float travel = Vector2.Distance(self, candidate);
        float score = 0f;

        // Clamping to the screen can pull spots closer to the player than intended.
        if (distToPlayer < minPlayerDistance) score -= 20f;
        score -= Mathf.Abs(distToPlayer - preferredDistance) * 2f;

        // Never path through the player.
        float pathClearance = DistanceToSegment(player, self, candidate);
        if (pathClearance < minPlayerDistance) score -= (minPlayerDistance - pathClearance) * 6f;

        // Walking into a wall on the way there is a bad plan.
        if (Physics2D.Linecast(self, candidate, terrainLayer)) score -= 8f;

        if (!HasLineOfSight(candidate, player)) score -= 10f;

        if (fleeing)
        {
            score -= angleOffset / 45f;            // prefer running straight away
            score += distToPlayer * 0.5f;          // further is safer
        }
        else
        {
            score -= angleOffset / 60f * 2f;       // short strafes look deliberate
            score -= travel * 0.2f;                // don't cross the whole screen
            if (travel < 1f) score -= 3f;          // but do actually move
        }

        // Avoid corners/edges where the witch can get trapped.
        score -= EdgePenalty(candidate);

        return score;
    }

    float EdgePenalty(Vector2 position)
    {
        if (Camera.main == null) return 0f;
        Vector3 vp = Camera.main.WorldToViewportPoint(position);
        float edge = Mathf.Min(vp.x, 1f - vp.x, vp.y, 1f - vp.y);
        return edge < 0.15f ? (0.15f - edge) * 20f : 0f;
    }

    static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 0.0001f) return Vector2.Distance(point, a);
        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSq);
        return Vector2.Distance(point, a + ab * t);
    }

    void MoveTowardsTarget(float moveSpeed)
    {
        transform.position = Vector2.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
    }

    // ---------- Shooting ----------

    void HandleShooting()
    {
        if (laserInstance == null || currentSpeed <= 0f) return; // frozen witches don't shoot

        fireCountdown -= Time.deltaTime;
        if (fireCountdown <= 0f && !IsLaserActive())
        {
            if (anim != null) anim.SetTrigger("isShooting");
            fireCountdown = fireRate;
            shotsAtPosition++;
        }
    }

    /// <summary>Animation event on WitchShoot.anim.</summary>
    void Shoot()
    {
        if (laserInstance == null || playerPos == null) return;

        Vector2 origin = firePoint.position;
        Vector2 aimPoint = PredictPlayerPosition(origin);
        Vector2 direction = (aimPoint - origin).normalized;
        direction = Quaternion.Euler(0f, 0f, Random.Range(-aimSpread, aimSpread)) * direction;

        laserInstance.transform.position = origin;
        laserInstance.SetActive(true);
        if (laserScript != null) laserScript.SetDirection(direction, laserSpeed);
    }

    /// <summary>
    /// Solves for where the laser would intercept the player if they keep moving at their current
    /// velocity, then blends between that and their current position by leadAccuracy.
    /// </summary>
    Vector2 PredictPlayerPosition(Vector2 origin)
    {
        Vector2 target = playerPos.position;
        Vector2 toTarget = target - origin;

        float a = Vector2.Dot(playerVelocity, playerVelocity) - laserSpeed * laserSpeed;
        float b = 2f * Vector2.Dot(toTarget, playerVelocity);
        float c = Vector2.Dot(toTarget, toTarget);

        float time;
        if (Mathf.Abs(a) < 0.0001f)
        {
            time = Mathf.Abs(b) > 0.0001f ? -c / b : -1f;
        }
        else
        {
            float discriminant = b * b - 4f * a * c;
            if (discriminant < 0f) return target;
            float sqrt = Mathf.Sqrt(discriminant);
            float t1 = (-b - sqrt) / (2f * a);
            float t2 = (-b + sqrt) / (2f * a);
            time = Mathf.Min(t1, t2) > 0f ? Mathf.Min(t1, t2) : Mathf.Max(t1, t2);
        }

        if (time <= 0f) return target;
        return target + playerVelocity * time * leadAccuracy;
    }

    void TrackPlayerVelocity()
    {
        Vector2 current = playerPos.position;
        if (Time.deltaTime > 0f)
        {
            Vector2 instant = (current - lastPlayerPos) / Time.deltaTime;
            // Ignore teleports/respawns.
            if (instant.sqrMagnitude < 2500f)
                playerVelocity = Vector2.Lerp(playerVelocity, instant, VELOCITY_SMOOTHING * Time.deltaTime);
        }
        lastPlayerPos = current;
    }

    bool IsLaserActive() => laserInstance != null && laserInstance.activeInHierarchy;

    // ---------- Helpers ----------

    float DistanceToPlayer() => DistanceToPlayer(transform.position);
    float DistanceToPlayer(Vector2 from) => Vector2.Distance(from, playerPos.position);

    bool HasLineOfSight(Vector2 from, Vector2 to) => !Physics2D.Linecast(from, to, terrainLayer);

    void SetWalking(bool walking)
    {
        if (anim == null) return;
        anim.SetBool("isWalking", walking);
        anim.SetBool("isIdle", !walking);
    }

    bool IsInCameraView(Vector2 position)
    {
        if (Camera.main == null) return false;
        Vector3 viewportPos = Camera.main.WorldToViewportPoint(position);
        return viewportPos.x > 0f && viewportPos.x < 1f && viewportPos.y > 0f && viewportPos.y < 1f;
    }

    bool IsNearTerrain(Vector2 position)
    {
        return Physics2D.OverlapCircle(position, terrainCheckRadius, terrainLayer) != null;
    }

    Vector2 ClampToCameraBounds(Vector2 position)
    {
        if (Camera.main == null) return position;

        Vector3 viewportPosition = Camera.main.WorldToViewportPoint(position);
        viewportPosition.x = Mathf.Clamp(viewportPosition.x, edgePadding, 1f - edgePadding);
        viewportPosition.y = Mathf.Clamp(viewportPosition.y, edgePadding, 1f - edgePadding);

        return Camera.main.ViewportToWorldPoint(viewportPosition);
    }

    protected override void OnDied()
    {
        currentState = State.Repositioning;
        fireCountdown = 0f;

        if (laserInstance != null) laserInstance.SetActive(false);
    }
}
