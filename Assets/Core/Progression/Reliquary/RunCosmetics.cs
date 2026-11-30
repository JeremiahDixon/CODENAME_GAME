using UnityEngine;

/// <summary>
/// Cosmetic Reliquary rewards on the player during a run: the Shrouded Palette (Relic, level 15),
/// a pulsing outline at Prestige II+, and a burst on death / victory at Prestige III.
/// </summary>
public class RunCosmetics : MonoBehaviour
{
    static readonly Color[] TierColors =
    {
        Color.clear,
        new Color(0.85f, 0.55f, 0.3f),  // bronze
        new Color(0.8f, 0.85f, 0.95f),  // silver
        new Color(1f, 0.82f, 0.3f),     // gold
    };

    int tier;
    SpriteRenderer aura;
    SpriteRenderer body;

    public static Color TierColor(int tier) => TierColors[Mathf.Clamp(tier, 0, TierColors.Length - 1)];

    public static void Apply(IPlayer player, string classId)
    {
        var go = ((Component)player).gameObject;
        int tier = Reliquary.Prestige(classId);
        bool palette = Reliquary.PaletteOn(classId);
        if (tier < 2 && !palette) return;

        var cosmetics = go.AddComponent<RunCosmetics>();
        cosmetics.tier = tier;
        cosmetics.body = go.GetComponent<SpriteRenderer>();
        if (palette && cosmetics.body != null) cosmetics.body.color = Reliquary.PaletteColor(classId);
        if (tier >= 2) cosmetics.CreateAura();
    }

    void CreateAura()
    {
        Color colour = TierColor(tier);
        aura = FxUtil.CreateSprite("PrestigeAura", FxUtil.Ring, transform.position, 1.6f, new Color(colour.r, colour.g, colour.b, 0.5f));
        aura.transform.SetParent(transform, worldPositionStays: true);
        if (body != null)
        {
            aura.sortingLayerID = body.sortingLayerID;
            aura.sortingOrder = body.sortingOrder - 1;
        }
    }

    void OnEnable()
    {
        GameEvents.PlayerDied += OnRunEnded;
        GameEvents.BossDefeated += OnBossDefeated;
    }

    void OnDisable()
    {
        GameEvents.PlayerDied -= OnRunEnded;
        GameEvents.BossDefeated -= OnBossDefeated;
    }

    void Update()
    {
        if (aura == null) return;
        // Pulses in a few visible steps, like the constellation's lit stars.
        float pulse = Mathf.Round((0.5f + 0.5f * Mathf.Sin(Time.time * 3f)) * 3f) / 3f;
        Color c = TierColor(tier);
        aura.color = new Color(c.r, c.g, c.b, 0.25f + 0.3f * pulse);
        FxUtil.SetWorldScale(aura.transform, 1.5f + 0.15f * pulse);
    }

    void OnRunEnded(IPlayer player) => Flourish();

    void OnBossDefeated() => Flourish();

    void Flourish()
    {
        if (tier < 3) return;
        Color gold = TierColor(3);
        FxUtil.Burst(transform.position, 3.5f, new Color(gold.r, gold.g, gold.b, 0.7f), 0.6f, ringOnly: true);
        FxUtil.Burst(transform.position, 2.2f, new Color(gold.r, gold.g, gold.b, 0.35f), 0.5f);
        Juice.Shards(transform.position, gold, 30, 5f, 0.13f);
    }
}
