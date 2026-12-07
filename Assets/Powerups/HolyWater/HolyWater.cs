using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holy Water: every few seconds, flasks are lobbed at nearby enemies and shatter into blessed puddles
/// that burn whatever stands in them. Double Projectile adds flasks; puddles follow the Area stat.
/// Evolved (Font of Renewal): bigger, longer-lasting puddles that heal you while you stand in one.
/// Added to the player by the HolyWater powerup effect.
/// </summary>
public class HolyWater : MonoBehaviour
{
    const float SEARCH_RANGE = 6.5f;
    const float FLIGHT_TIME = 0.45f;
    const float ARC_HEIGHT = 1.4f;
    const float STAGGER = 0.12f;
    const float TICK = 0.5f;
    const float PUDDLE_SECONDS = 3f;
    const float EVOLVED_SECONDS = 4.5f;
    const float EVOLVED_RADIUS_MULTIPLIER = 1.3f;
    const int EVOLVED_HEAL = 1;
    static readonly Color PuddleColor = new Color(0.45f, 0.75f, 1f, 0.15f);
    static readonly Color FontColor = new Color(0.55f, 1f, 0.6f, 0.12f);

    IPlayer owner;
    int flasks;
    int damage;
    float radius;
    float interval;
    float timer = 1f;
    Sprite flaskSprite;
    bool evolved;
    readonly List<Transform> candidates = new List<Transform>();

    public void Configure(IPlayer player, int count, int tickDamage, float puddleRadius, float secondsBetweenThrows, Sprite sprite)
    {
        owner = player;
        flasks = Mathf.Max(1, count);
        damage = tickDamage;
        radius = puddleRadius;
        interval = Mathf.Max(0.3f, secondsBetweenThrows);
        if (sprite != null) flaskSprite = sprite;
        timer = Mathf.Min(timer, interval);
    }

    public void Evolve() => evolved = true;

    void Update()
    {
        if (owner == null || !GameManager.IsPlaying) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = WeaponTuning.Interval(owner, interval);

        Vector2 center = owner.transform.position;
        CombatQuery.EnemiesInRange(center, SEARCH_RANGE, candidates);
        int total = flasks + WeaponTuning.ExtraProjectiles(owner);
        for (int i = 0; i < total; i++)
        {
            Vector2 target;
            // The Font always blesses the ground at your feet first, so there's a puddle to heal in.
            if (evolved && i == 0) target = center;
            else if (candidates.Count > 0)
            {
                int pick = Random.Range(0, candidates.Count);
                target = candidates[pick].position;
                candidates.RemoveAt(pick);
            }
            else target = center + Random.insideUnitCircle * SEARCH_RANGE * 0.5f;
            StartCoroutine(Throw(target, i * STAGGER));
        }
    }

    IEnumerator Throw(Vector2 target, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (owner == null) yield break;

        Vector2 start = owner.transform.position;
        SpriteRenderer flask = FxUtil.CreateSprite("HolyWaterFlask", flaskSprite != null ? flaskSprite : FxUtil.Circle, start, 1f,
            Color.white, FxUtil.OVERLAY_LAYER, 14);
        flask.transform.localScale = Vector3.one * WeaponTuning.ScaleFor(flask.sprite, 0.55f);

        float elapsed = 0f;
        while (elapsed < FLIGHT_TIME)
        {
            if (GameManager.IsPlaying) elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / FLIGHT_TIME);
            flask.transform.position = Vector2.Lerp(start, target, t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * ARC_HEIGHT;
            flask.transform.Rotate(0f, 0f, -720f * Time.deltaTime);
            yield return null;
        }
        Destroy(flask.gameObject);

        float r = WeaponTuning.Area(owner, radius * (evolved ? EVOLVED_RADIUS_MULTIPLIER : 1f));
        Color color = evolved ? FontColor : PuddleColor;
        GroundHazard.Spawn(target, r, damage, TICK, evolved ? EVOLVED_SECONDS : PUDDLE_SECONDS, owner, color,
            healPerTick: evolved ? EVOLVED_HEAL : 0);
        FxUtil.Burst(target, r * 0.8f, new Color(color.r, color.g, color.b, 0.7f), 0.25f);
    }
}
