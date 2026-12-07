using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phantom Blades: spectral swords that hover around the player, dart at nearby enemies, slash them,
/// then drift back. Each blade picks a different target when it can. Evolved (Fate's Edge): golden,
/// faster blades whose slashes are +50% likely to crit. Added to the player by the PhantomBlade effect.
/// </summary>
public class PhantomBlades : MonoBehaviour
{
    const float SPEED = 11f;
    const float EVOLVED_SPEED = 15f;
    const float HOVER_RADIUS = 0.9f;
    const float HOVER_SPIN = 90f; // degrees per second around the player
    const float HIT_DISTANCE = 0.35f;
    const float SLASH_RADIUS = 0.45f;
    const float BLADE_SIZE = 0.6f;
    const float EVOLVED_CRIT_BONUS = 0.5f;
    const float MAX_CHASE_SECONDS = 1.5f;
    const float SPRITE_ANGLE = 45f; // the sword art points up-right
    static readonly Color BladeTint = new Color(0.65f, 0.95f, 1f, 0.85f);
    static readonly Color FateTint = new Color(1f, 0.88f, 0.45f, 0.95f);
    static readonly Color SlashColor = new Color(0.7f, 0.95f, 1f, 0.6f);

    class Blade
    {
        public SpriteRenderer renderer;
        public Transform target;
        public float cooldown;
        public float chase;
    }

    IPlayer owner;
    int damage;
    float range;
    float interval;
    Sprite bladeSprite;
    bool evolved;
    float hoverAngle;
    readonly List<Blade> blades = new List<Blade>();
    readonly HashSet<Transform> claimed = new HashSet<Transform>();
    readonly List<Transform> nearby = new List<Transform>();

    public void Configure(IPlayer player, int count, int slashDamage, float huntRange, float secondsBetweenSlashes, Sprite sprite)
    {
        owner = player;
        damage = slashDamage;
        range = huntRange > 0f ? huntRange : 5f;
        interval = Mathf.Max(0.1f, secondsBetweenSlashes);
        if (sprite != null) bladeSprite = sprite;
        SetBladeCount(Mathf.Max(1, count));
    }

    public void Evolve()
    {
        evolved = true;
        foreach (Blade blade in blades) blade.renderer.color = FateTint;
    }

    void SetBladeCount(int count)
    {
        while (blades.Count < count)
        {
            SpriteRenderer renderer = FxUtil.CreateSprite("PhantomBlade", bladeSprite, owner.transform.position, 1f,
                evolved ? FateTint : BladeTint, FxUtil.OVERLAY_LAYER, 11);
            renderer.transform.localScale = Vector3.one * WeaponTuning.ScaleFor(bladeSprite, BLADE_SIZE);
            blades.Add(new Blade { renderer = renderer, cooldown = blades.Count * 0.2f });
        }
        foreach (Blade blade in blades)
        {
            if (bladeSprite != null) blade.renderer.sprite = bladeSprite;
        }
    }

    void OnDestroy()
    {
        foreach (Blade blade in blades) if (blade.renderer != null) Destroy(blade.renderer.gameObject);
    }

    void Update()
    {
        if (owner == null) return;
        bool playing = GameManager.IsPlaying;
        float dt = playing ? Time.deltaTime : 0f;
        hoverAngle += HOVER_SPIN * dt;

        claimed.Clear();
        foreach (Blade blade in blades) if (blade.target != null) claimed.Add(blade.target);

        Vector2 home = owner.transform.position;
        float speed = evolved ? EVOLVED_SPEED : SPEED;
        for (int i = 0; i < blades.Count; i++)
        {
            Blade blade = blades[i];
            Transform bladeTransform = blade.renderer.transform;
            Vector2 position = bladeTransform.position;
            blade.cooldown -= dt;

            if (blade.target != null && (!CombatQuery.IsAliveTarget(blade.target) || (blade.chase += dt) > MAX_CHASE_SECONDS))
            {
                claimed.Remove(blade.target);
                blade.target = null;
            }
            if (playing && blade.target == null && blade.cooldown <= 0f)
            {
                blade.target = PickTarget(home);
                blade.chase = 0f;
            }

            Vector2 goal;
            if (blade.target != null)
            {
                goal = blade.target.position;
                if (Vector2.Distance(position, goal) <= HIT_DISTANCE)
                {
                    Slash(blade, goal);
                    continue;
                }
            }
            else
            {
                float angle = (hoverAngle + i * 360f / blades.Count) * Mathf.Deg2Rad;
                goal = home + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * HOVER_RADIUS;
            }

            Vector2 next = Vector2.MoveTowards(position, goal, (blade.target != null ? speed : speed * 0.7f) * dt);
            Vector2 moved = next - position;
            bladeTransform.position = next;
            Vector2 facing = blade.target != null ? goal - next : (moved.sqrMagnitude > 0.00001f ? moved : next - home);
            if (facing.sqrMagnitude > 0.00001f)
                bladeTransform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg - SPRITE_ANGLE);
        }
    }

    Transform PickTarget(Vector2 home)
    {
        CombatQuery.EnemiesInRange(home, range, nearby);
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Transform candidate in nearby)
        {
            if (claimed.Contains(candidate)) continue;
            float distance = ((Vector2)candidate.position - home).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = candidate; }
        }
        // Everything is claimed: double up on the nearest.
        if (best == null && nearby.Count > 0) best = nearby[0];
        if (best != null) claimed.Add(best);
        return best;
    }

    void Slash(Blade blade, Vector2 at)
    {
        PlayerDamage.Apply(blade.target.gameObject, damage, owner, owner.transform.position, 1.5f, 0.1f,
            evolved ? EVOLVED_CRIT_BONUS : 0f);
        // Brush anything right next to the target too, at half damage.
        CombatQuery.DamageAreaOnce(at, WeaponTuning.Area(owner, SLASH_RADIUS), Mathf.Max(1, damage / 2), owner,
            new HashSet<GameObject> { blade.target.gameObject });
        FxUtil.Burst(at, 0.45f, evolved ? new Color(1f, 0.85f, 0.4f, 0.6f) : SlashColor, 0.15f, ringOnly: true);

        claimed.Remove(blade.target);
        blade.target = null;
        blade.chase = 0f;
        blade.cooldown = WeaponTuning.Interval(owner, interval);
    }
}
