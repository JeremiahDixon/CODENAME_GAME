using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Meteor Tome: every few seconds, flaming meteors crash down on random enemies near the player.
/// Each impact is marked on the ground first and blasts everything in its radius.
/// Added to the player by the MeteorStrike powerup effect. Blasts follow the Area stat and volleys
/// Attack Speed. Evolved (Cataclysm Codex): every impact leaves the ground burning.
/// </summary>
public class MeteorTome : MonoBehaviour
{
    const float SEARCH_RANGE = 9f;
    const float FALL_TIME = 0.65f;
    const float FALL_HEIGHT = 6f;
    const float STAGGER = 0.12f;
    const float RETRY_DELAY = 0.5f;
    const string FIRE_SHEET = "FireSmallA";
    static readonly Color MarkerColor = new Color(1f, 0.35f, 0.1f, 0.22f);
    static readonly Color BlastColor = new Color(1f, 0.6f, 0.2f, 0.8f);
    static readonly Color BurnColor = new Color(1f, 0.35f, 0.05f, 0.12f);
    const float BURN_SECONDS = 2.5f;
    const float BURN_TICK = 0.4f;
    const float BURN_DAMAGE_FRACTION = 0.15f;
    const float BURN_RADIUS_FRACTION = 0.8f;
    bool evolved;

    IPlayer owner;
    int meteorsPerVolley;
    int damage;
    float blastRadius;
    float interval;
    float timer = 1f;
    readonly List<Transform> candidates = new List<Transform>();

    public void Configure(IPlayer player, int count, int meteorDamage, float radius, float secondsBetweenVolleys)
    {
        owner = player;
        meteorsPerVolley = Mathf.Max(1, count);
        damage = meteorDamage;
        blastRadius = radius;
        interval = Mathf.Max(0.5f, secondsBetweenVolleys);
        timer = Mathf.Min(timer, interval);
    }

    public void Evolve() => evolved = true;

    void Update()
    {
        if (owner == null || !GameManager.IsPlaying) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        timer = Volley() ? WeaponTuning.Interval(owner, interval) : RETRY_DELAY;
    }

    bool Volley()
    {
        Vector2 center = owner.transform.position;
        CombatQuery.EnemiesInRange(center, SEARCH_RANGE, candidates);
        if (candidates.Count == 0) return false;

        for (int i = 0; i < meteorsPerVolley; i++)
        {
            Vector2 target;
            if (candidates.Count > 0)
            {
                int pick = Random.Range(0, candidates.Count);
                target = candidates[pick].position;
                candidates.RemoveAt(pick);
            }
            else
            {
                target = center + Random.insideUnitCircle * SEARCH_RANGE * 0.6f;
            }
            StartCoroutine(Meteor(target, i * STAGGER));
        }
        return true;
    }

    IEnumerator Meteor(Vector2 target, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        float blastRadius = WeaponTuning.Area(owner, this.blastRadius);

        SpriteRenderer marker = FxUtil.Telegraph(target, blastRadius, MarkerColor);
        SpriteRenderer rock = FxUtil.CreateSprite("Meteor", null, target, 0.9f, Color.white, FxUtil.OVERLAY_LAYER, 15);
        rock.gameObject.AddComponent<SpriteFlipbook>().Configure(FIRE_SHEET, 0, -1, 12f);
        rock.transform.localScale = Vector3.one * 5f;

        Vector2 start = target + new Vector2(FALL_HEIGHT * 0.35f, FALL_HEIGHT);
        float elapsed = 0f;
        while (elapsed < FALL_TIME)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / FALL_TIME);
            rock.transform.position = Vector2.Lerp(start, target, t * t);
            if (marker != null) marker.transform.localScale = Vector3.one * blastRadius * 2f * Mathf.Lerp(0.4f, 1f, t);
            yield return null;
        }

        Destroy(rock.gameObject);
        if (marker != null) Destroy(marker.gameObject);

        CombatQuery.DamageArea(target, blastRadius, damage, owner, 3f, 0.2f);
        FxUtil.Burst(target, blastRadius, BlastColor, 0.35f);
        FxUtil.Burst(target, blastRadius * 1.2f, new Color(1f, 0.3f, 0.1f, 0.6f), 0.4f, ringOnly: true);
        if (evolved)
        {
            GroundHazard.Spawn(target, blastRadius * BURN_RADIUS_FRACTION, Mathf.Max(1, Mathf.RoundToInt(damage * BURN_DAMAGE_FRACTION)),
                BURN_TICK, BURN_SECONDS, owner, BurnColor, FIRE_SHEET);
        }
    }
}
