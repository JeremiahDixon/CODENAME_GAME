using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Experience dropped by enemies. Picked up on touch like gold and potions (ItemCollectScript pulls it
/// in, DroppedItemBounce pops it out). Pooled: it deactivates itself when collected.
/// The sprite changes with the amount it holds, so bigger orbs read as more valuable.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ExperienceOrb : MonoBehaviour
{
    const string PLAYER_TAG = "Player";

    [Tooltip("Sprites from smallest to largest value.")]
    [SerializeField] Sprite[] tierSprites;
    [Tooltip("Minimum value for each tier above the first (one fewer entry than tierSprites).")]
    [SerializeField] int[] tierThresholds = { 10, 30 };

    static readonly List<ExperienceOrb> active = new List<ExperienceOrb>();

    SpriteRenderer spriteRenderer;

    public int Value { get; private set; }

    /// <summary>
    /// Spawns an orb holding <paramref name="value"/> experience. When too many orbs are on the ground,
    /// the value is added to the oldest one instead, so nothing is lost and the scene stays light.
    /// </summary>
    public static void Drop(ExperienceOrb prefab, Vector3 position, int value, int maxOnGround)
    {
        active.RemoveAll(orb => orb == null);
        if (maxOnGround > 0 && active.Count >= maxOnGround)
        {
            active[0].SetValue(active[0].Value + value);
            return;
        }

        PrefabPool.Get<ExperienceOrb>(prefab.gameObject, position).SetValue(value);
    }

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    void OnEnable() => active.Add(this);

    void OnDisable() => active.Remove(this);

    public void SetValue(int value)
    {
        Value = value;
        if (tierSprites == null || tierSprites.Length == 0) return;

        int tier = 0;
        for (int i = 0; i < tierThresholds.Length && i + 1 < tierSprites.Length; i++)
        {
            if (value >= tierThresholds[i]) tier = i + 1;
        }
        spriteRenderer.sprite = tierSprites[tier];
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Value <= 0 || !other.CompareTag(PLAYER_TAG)) return;

        int collected = Value;
        Value = 0; // Guards against a second player collider triggering in the same step.
        gameObject.SetActive(false);
        Juice.XpPicked(transform.position);

        var context = GameplayContext.Current;
        if (context != null && context.PlaySystem != null) context.PlaySystem.GainExperience(collected);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => active.Clear();
}
