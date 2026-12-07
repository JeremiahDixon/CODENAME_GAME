using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything the Reliquary hands out and how its webs and Essence are tuned. Lives at
/// Resources/ReliquaryConfig (made by Tools/CODENAME/Build Reliquary, which only adds missing entries).
/// </summary>
[CreateAssetMenu(fileName = "ReliquaryConfig", menuName = "Scriptable Objects/Reliquary Config")]
public class ReliquaryConfigSO : ScriptableObject
{
    [Serializable]
    public class RarityBand
    {
        [Tooltip("First web level (after prestige shift) this band applies to.")]
        public int fromLevel = 1;
        [Tooltip("Weights for Common, Uncommon, Rare, Very Rare, Ultra Rare.")]
        public float[] weights = { 60, 30, 10, 0, 0 };
    }

    [Header("Web layout")]
    public int[] ringSizes = { 6, 8, 10 };
    public float[] ringRadii = { 210f, 390f, 570f };
    [Min(1)] public int maxLevel = 25;
    [Min(0)] public int maxPrestige = 3;
    [Tooltip("Each prestige tier makes webs roll rarities as if this many levels higher.")]
    public int prestigeLevelShift = 9;

    [Header("Node contents (weights)")]
    public float candleWeight = 45f;
    public float addonWeight = 25f;
    public float itemWeight = 15f;
    public float cacheWeight = 10f;

    [Header("Costs (Essence)")]
    [Tooltip("Cost by rarity: Common, Uncommon, Rare, Very Rare, Ultra Rare.")]
    public int[] costs = { 40, 70, 120, 200, 320 };
    public int relicCost = 250;
    [Tooltip("An Essence Cache refunds this fraction of its cost, rolled between min and max.")]
    public Vector2 cacheRefund = new Vector2(0.6f, 1.2f);
    public List<RarityBand> rarityBands = new List<RarityBand>
    {
        new RarityBand { fromLevel = 1, weights = new float[] { 60, 30, 10, 0, 0 } },
        new RarityBand { fromLevel = 10, weights = new float[] { 40, 35, 20, 5, 0 } },
        new RarityBand { fromLevel = 20, weights = new float[] { 25, 35, 25, 12, 3 } },
    };

    [Header("Essence scoring")]
    [Tooltip("Most Essence one category can give in a run (before candle bonuses, which raise it too).")]
    public int categoryCap = 250;
    public float killsPerEssence = 8f;
    public float essencePerMinute = 12f;
    public float noHitMinuteBonus = 5f;
    public float goldPerEssence = 7.5f;
    public float essencePerHealthPod = 2f;
    [Tooltip("Valor per 1% of the boss's health dealt.")]
    public float valorPerBossPercent = 1.5f;
    public float valorForBossKill = 100f;

    [Header("Content")]
    public List<CandleDef> candles = new List<CandleDef>();
    public List<ItemDef> items = new List<ItemDef>();
    public List<AddonDef> addons = new List<AddonDef>();
    public List<RelicDef> relics = new List<RelicDef>();
    [Tooltip("Boss prefabs the Crossed Bell can swap in (any level's boss).")]
    public List<GameObject> bossPool = new List<GameObject>();

    public int Cost(Rarity rarity) => costs[Mathf.Clamp((int)rarity, 0, costs.Length - 1)];

    public CandleDef FindCandle(string id) => string.IsNullOrEmpty(id) ? null : candles.Find(c => c.id == id);
    public ItemDef FindItem(string id) => string.IsNullOrEmpty(id) ? null : items.Find(c => c.id == id);
    public AddonDef FindAddon(string id) => string.IsNullOrEmpty(id) ? null : addons.Find(c => c.id == id);

    /// <summary>A candle, item or add-on by id.</summary>
    public ReliquaryEntry FindEntry(string id) =>
        (ReliquaryEntry)FindCandle(id) ?? (ReliquaryEntry)FindItem(id) ?? FindAddon(id);

    public RelicDef FindRelic(string classId, int level) =>
        relics.Find(r => r.level == level && string.Equals(r.classId, classId, StringComparison.OrdinalIgnoreCase));

    public RarityBand BandFor(int level)
    {
        RarityBand best = rarityBands.Count > 0 ? rarityBands[0] : null;
        foreach (RarityBand band in rarityBands)
            if (level >= band.fromLevel && (best == null || band.fromLevel >= best.fromLevel)) best = band;
        return best;
    }

    public int NodeCount
    {
        get
        {
            int total = 0;
            foreach (int size in ringSizes) total += size;
            return total;
        }
    }
}
