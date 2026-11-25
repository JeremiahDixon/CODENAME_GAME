using UnityEngine;

/// <summary>
/// Vampire Bat: weaves erratically toward the player, then flashes and dive-bombs in a straight line.
/// Dodge sideways during the flash and it overshoots.
/// </summary>
public class VampireBat : SimpleEnemy
{
    [Header("Bat")]
    [SerializeField] float diveRange = 3.5f;
    [SerializeField] float windupTime = 0.45f;
    [SerializeField] float diveSpeed = 9f;
    [SerializeField] float diveTime = 0.4f;
    [SerializeField] float recoverTime = 1f;
    [SerializeField] float weaveAmplitude = 1.5f;
    [SerializeField] float weaveFrequency = 4f;
    [SerializeField] Color windupColor = new Color(1f, 0.4f, 0.4f);

    enum State { Approach, Windup, Dive, Recover }
    State state;
    float timer;
    float weavePhase;
    Vector2 diveDirection;

    protected override void OnEnable()
    {
        base.OnEnable();
        state = State.Approach;
        weavePhase = Random.value * 10f;
    }

    protected override void Tick(float dt)
    {
        if (IsFrozen) return;

        switch (state)
        {
            case State.Approach:
                weavePhase += dt * weaveFrequency;
                Vector2 toPlayer = DirectionToPlayer;
                Vector2 side = new Vector2(-toPlayer.y, toPlayer.x);
                Move(toPlayer * currentSpeed + side * Mathf.Cos(weavePhase) * weaveAmplitude, dt);
                FacePlayer();
                TryContactDamage();
                if (DistanceToPlayer < diveRange) Enter(State.Windup, windupTime);
                break;

            case State.Windup:
                spriteRenderer.color = Mathf.Repeat(timer, 0.12f) < 0.06f ? windupColor : Color.white;
                if (Countdown(dt))
                {
                    diveDirection = DirectionToPlayer;
                    spriteRenderer.color = Color.white;
                    Enter(State.Dive, diveTime);
                }
                break;

            case State.Dive:
                Move(diveDirection * diveSpeed, dt);
                TryContactDamage();
                if (Countdown(dt)) Enter(State.Recover, recoverTime);
                break;

            case State.Recover:
                Move(diveDirection * currentSpeed * 0.3f, dt);
                if (Countdown(dt)) Enter(State.Approach, 0f);
                break;
        }
    }

    void Enter(State next, float duration)
    {
        state = next;
        timer = duration;
    }

    bool Countdown(float dt)
    {
        timer -= dt;
        return timer <= 0f;
    }
}
