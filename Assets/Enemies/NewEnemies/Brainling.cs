using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Brainling: a fragile support enemy that hangs back from the player and periodically pulses,
/// healing every enemy around it. Its pulse is telegraphed by a growing green ring. Kill it first.
/// </summary>
public class Brainling : SimpleEnemy
{
    [Header("Positioning")]
    [SerializeField] float preferredDistance = 4.5f;
    [SerializeField] float distanceTolerance = 1f;

    [Header("Healing")]
    [SerializeField] float healRadius = 3.5f;
    [SerializeField] float healInterval = 4f;
    [SerializeField] float chargeTime = 0.8f;
    [Range(0f, 1f)]
    [SerializeField] float healFraction = 0.3f;
    [SerializeField] Color healColor = new Color(0.4f, 1f, 0.5f, 0.35f);

    static readonly List<Collider2D> overlap = new List<Collider2D>();

    float healTimer;
    float strafeDirection;
    SpriteRenderer chargeMarker;

    protected override void OnEnable()
    {
        base.OnEnable();
        healTimer = healInterval * Random.Range(0.5f, 1f);
        strafeDirection = Random.value < 0.5f ? -1f : 1f;
    }

    protected override void Tick(float dt)
    {
        TryContactDamage();
        if (IsFrozen) return;

        KeepDistance(dt);
        FacePlayer();

        healTimer -= dt;
        if (healTimer <= chargeTime && chargeMarker == null)
        {
            chargeMarker = FxUtil.Telegraph(transform.position, healRadius, new Color(healColor.r, healColor.g, healColor.b, 0.08f));
        }
        if (chargeMarker != null)
        {
            float t = 1f - Mathf.Clamp01(healTimer / chargeTime);
            chargeMarker.transform.position = transform.position;
            chargeMarker.transform.localScale = Vector3.one * healRadius * 2f * Mathf.Lerp(0.2f, 1f, t);
        }
        if (healTimer <= 0f)
        {
            healTimer = healInterval;
            HealPulse();
        }
    }

    void KeepDistance(float dt)
    {
        float distance = DistanceToPlayer;
        Vector2 toPlayer = DirectionToPlayer;
        Vector2 velocity;
        if (distance < preferredDistance - distanceTolerance) velocity = -toPlayer;
        else if (distance > preferredDistance + distanceTolerance) velocity = toPlayer;
        else velocity = new Vector2(-toPlayer.y, toPlayer.x) * strafeDirection * 0.6f;
        Move(velocity * currentSpeed, dt);
    }

    void HealPulse()
    {
        ClearMarker();
        FxUtil.Burst(transform.position, healRadius, healColor, 0.4f, ringOnly: true);

        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer, useTriggers = true };
        Physics2D.OverlapCircle(transform.position, healRadius, filter, overlap);
        foreach (Collider2D hit in overlap)
        {
            if (!hit.TryGetComponent(out Enemy ally) || ally == this || !ally.IsAlive || ally is Boss) continue;
            if (ally.CurrentHp >= ally.MaxHp) continue;
            ally.Heal(Mathf.CeilToInt(ally.MaxHp * healFraction));
            FxUtil.Burst(ally.transform.position, 0.35f, new Color(0.4f, 1f, 0.5f, 0.7f), 0.3f);
        }
    }

    void ClearMarker()
    {
        if (chargeMarker != null) Destroy(chargeMarker.gameObject);
        chargeMarker = null;
    }

    protected override void OnDied() => ClearMarker();

    void OnDisable() => ClearMarker();
}
