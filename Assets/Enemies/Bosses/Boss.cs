using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Base class for bosses. Handles:
/// - Phases: crossing a health threshold interrupts the current phase's attack loop, plays an
///   invulnerable transition, then starts the next phase's loop. Subclasses write one sequential
///   coroutine per phase (RunPhase), so attacks can never overlap by accident.
/// - A death sequence before the boss is removed, and ending the run if configured.
/// - Health/phase notifications for the boss health bar.
/// - Never being recycled when it goes off-screen (unlike regular enemies).
/// </summary>
public abstract class Boss : Enemy
{
    [Header("Boss")]
    [Tooltip("Health fractions (0-1) at which the boss enters its next phase, highest first.")]
    [SerializeField] float[] phaseThresholds = { 0.6f, 0.25f };
    [SerializeField] float phaseTransitionTime = 1.5f;
    [SerializeField] float deathSequenceTime = 2f;
    [Tooltip("Defeating this boss wins the run.")]
    [SerializeField] bool endsRunOnDefeat = true;

    const float FLASH_INTERVAL = 0.08f;
    static readonly Color TransitionFlashColor = new Color(1f, 0.35f, 0.35f);
    static readonly Color TelegraphColor = new Color(1f, 0.85f, 0.3f);

    /// <summary>Raised when health or phase changes, and when the boss is defeated.</summary>
    public event Action<Boss> Changed;

    public string DisplayName => enemySo.EnemyName;
    public float HealthFraction => maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
    public IReadOnlyList<float> PhaseThresholds => phaseThresholds;
    public int Phase { get; private set; }
    public bool IsDefeated { get; private set; }
    public bool IsInvulnerable { get; private set; }

    protected CinemachineImpulseSource impulseSource;
    /// <summary>Sprite colour outside of flashes (e.g. an enraged tint).</summary>
    protected Color restingColor = Color.white;

    Coroutine phaseRoutine;

    // Fight timing, logged on defeat so boss HP can be tuned from real kill times.
    float spawnedAt, phaseStartedAt;
    readonly System.Text.StringBuilder phaseTimes = new System.Text.StringBuilder();
    /// <summary>"Boss: 74.2s (P1 30.1s, P2 25.0s, P3 19.1s)" for the last boss killed, or null.</summary>
    public static string LastFightReport { get; private set; }
    /// <summary>Seconds since the current boss spawned (for DevTools), or -1 when none is alive.</summary>
    public static float CurrentFightSeconds => current != null && !current.IsDefeated ? Time.time - current.spawnedAt : -1f;
    static Boss current;
    bool devBypassGate;

    /// <summary>DevTools damage: ignores the phase gate so "Kill boss" works in one press.</summary>
    public void DevDamage(int damage)
    {
        devBypassGate = true;
        try { TakeDamage(damage); }
        finally { devBypassGate = false; }
    }

    protected override bool RespawnsWhenOffscreen => false;

    protected override void Awake()
    {
        base.Awake();
        impulseSource = GetComponent<CinemachineImpulseSource>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Phase = 0;
        IsDefeated = false;
        IsInvulnerable = false;
        restingColor = Color.white;
        spawnedAt = phaseStartedAt = Time.time;
        phaseTimes.Clear();
        current = this;

        GameEvents.RaiseBossSpawned(this);
        StartCoroutine(BeginFirstPhase());
    }

    IEnumerator BeginFirstPhase()
    {
        yield return null; // Let Start() run so subclasses are initialised.
        OnPhaseEntered(0);
        phaseRoutine = StartCoroutine(RunPhase(0));
    }

    /// <summary>The attack loop for a phase. Usually loops forever; it is stopped on phase change or death.</summary>
    protected abstract IEnumerator RunPhase(int phase);

    /// <summary>Called when a phase starts (after its transition). Use it for tints, speed changes, etc.</summary>
    protected virtual void OnPhaseEntered(int phase) { }

    /// <summary>Called when a phase is interrupted, before the transition. Clean up anything mid-attack.</summary>
    protected virtual void OnPhaseInterrupted(int phase) { }

    /// <summary>
    /// Phase gate: a hit can't take the boss past its next phase threshold. The phase transition always
    /// plays, so every phase is fought (a big volley used to skip phases outright).
    /// </summary>
    protected override int LimitDamage(int damage)
    {
        if (devBypassGate || damage <= 0 || Phase >= phaseThresholds.Length) return damage;
        int floorHp = Mathf.FloorToInt(phaseThresholds[Phase] * maxHp);
        return hp > floorHp ? Mathf.Min(damage, hp - floorHp) : damage;
    }

    public override void TakeDamage(int damage)
    {
        if (IsInvulnerable || IsDefeated) return;

        base.TakeDamage(damage);
        if (IsDefeated) return;

        Changed?.Invoke(this);
        if (Phase < phaseThresholds.Length && HealthFraction <= phaseThresholds[Phase])
        {
            StartCoroutine(TransitionToNextPhase());
        }
    }

    IEnumerator TransitionToNextPhase()
    {
        IsInvulnerable = true;
        StopPhase();
        RecordPhaseTime();

        // Skip any thresholds a single big hit jumped past.
        do { Phase++; } while (Phase < phaseThresholds.Length && HealthFraction <= phaseThresholds[Phase]);
        Changed?.Invoke(this);

        Shake(0.4f);
        yield return Flash(TransitionFlashColor, phaseTransitionTime);

        IsInvulnerable = false;
        OnPhaseEntered(Phase);
        phaseRoutine = StartCoroutine(RunPhase(Phase));
    }

    void StopPhase()
    {
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        phaseRoutine = null;
        OnPhaseInterrupted(Phase);
    }

    public override void Heal(int amount)
    {
        if (IsDefeated) return;
        base.Heal(amount);
        Changed?.Invoke(this);
    }

    /// <summary>Lets subclasses refresh the health bar after changing state it shows.</summary>
    protected void RaiseChanged() => Changed?.Invoke(this);

    protected override void Die()
    {
        if (IsDefeated) return;
        IsDefeated = true;
        RecordPhaseTime();
        LastFightReport = $"{DisplayName}: {Time.time - spawnedAt:0.0}s ({phaseTimes}) maxHp {maxHp}";
        Debug.Log($"[BossTTK] {LastFightReport}");
        StopAllCoroutines();
        OnPhaseInterrupted(Phase);
        Changed?.Invoke(this);
        StartCoroutine(DeathSequence());
    }

    IEnumerator DeathSequence()
    {
        float elapsed = 0f;
        while (elapsed < deathSequenceTime)
        {
            Shake(0.25f);
            yield return Flash(Color.white * 0.4f + Color.red * 0.6f, 0.3f);
            elapsed += 0.3f;
        }
        spriteRenderer.color = Color.white;
        base.Die(); // Score, loot, OnDied, return to pool.
    }

    protected override void OnDied()
    {
        if (endsRunOnDefeat) GameEvents.RaiseBossDefeated();
    }

    void RecordPhaseTime()
    {
        if (phaseTimes.Length > 0) phaseTimes.Append(", ");
        phaseTimes.Append($"P{Phase + 1} {Time.time - phaseStartedAt:0.0}s");
        phaseStartedAt = Time.time;
    }

    #region Helpers for subclasses

    /// <summary>Flashes a warning colour so the player can read an incoming attack.</summary>
    protected IEnumerator Telegraph(float duration) => Flash(TelegraphColor, duration);

    protected IEnumerator Flash(Color color, float duration)
    {
        float elapsed = 0f;
        bool on = false;
        while (elapsed < duration)
        {
            on = !on;
            spriteRenderer.color = on ? color : restingColor;
            yield return new WaitForSeconds(FLASH_INTERVAL);
            elapsed += FLASH_INTERVAL;
        }
        spriteRenderer.color = restingColor;
    }

    protected void Shake(float strength)
    {
        if (impulseSource != null && GameSettings.ScreenShake) impulseSource.GenerateImpulse(new Vector3(-strength, -strength, 0f));
    }

    /// <summary>World-space point at the given viewport coordinates (z = 0).</summary>
    protected static Vector3 ViewportPoint(float x, float y)
    {
        Vector3 point = Camera.main.ViewportToWorldPoint(new Vector3(x, y, 0f));
        point.z = 0f;
        return point;
    }

    /// <summary>Keeps a world position inside the visible arena, with a margin in viewport units.</summary>
    protected static Vector3 ClampToArena(Vector3 position, float margin)
    {
        Camera cam = Camera.main;
        Vector3 viewport = cam.WorldToViewportPoint(position);
        viewport.x = Mathf.Clamp(viewport.x, margin, 1f - margin);
        viewport.y = Mathf.Clamp(viewport.y, margin, 1f - margin);
        Vector3 world = cam.ViewportToWorldPoint(viewport);
        world.z = 0f;
        return world;
    }

    protected static Vector2 Rotate(Vector2 direction, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
    }

    #endregion
}
