using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One node of a Reliquary web.</summary>
public class ReliquaryNode
{
    public int index;
    /// <summary>0 = the core, 1.. = rings outward.</summary>
    public int ring;
    public Vector2 position;
    public readonly List<int> links = new List<int>();
    public ReliquaryNodeType type;
    public Rarity rarity;
    /// <summary>Candle / item / add-on id (empty for caches, relics and the core).</summary>
    public string contentId;
    public RelicDef relic;
    public int cost;
}

/// <summary>
/// A class's web for one level: a core plus rings of nodes. Generated from a fixed seed (class, level,
/// prestige), so it is the same every time it's opened; only the bought node indices are saved.
/// </summary>
public class ReliquaryWeb
{
    public readonly string classId;
    public readonly int level;
    public readonly int prestige;
    public readonly List<ReliquaryNode> nodes = new List<ReliquaryNode>();

    ReliquaryWeb(string classId, int level, int prestige)
    {
        this.classId = classId;
        this.level = level;
        this.prestige = prestige;
    }

    public ReliquaryNode Core => nodes[0];

    public static ReliquaryWeb Generate(ReliquaryConfigSO config, string classId, int level, int prestige)
    {
        var web = new ReliquaryWeb(classId, level, prestige);
        var rng = new System.Random(StableHash($"{classId}|{level}|{prestige}"));

        web.nodes.Add(new ReliquaryNode { index = 0, ring = 0, position = Vector2.zero, type = ReliquaryNodeType.Core });

        // Lay out the rings, each rotated a little at random so webs don't all look alike.
        var rings = new List<List<ReliquaryNode>>();
        for (int r = 0; r < config.ringSizes.Length; r++)
        {
            int count = Mathf.Max(1, config.ringSizes[r]);
            float radius = r < config.ringRadii.Length ? config.ringRadii[r] : 200f * (r + 1);
            float step = 360f / count;
            float offset = (float)rng.NextDouble() * step;
            var ring = new List<ReliquaryNode>();
            for (int i = 0; i < count; i++)
            {
                // A small radial wobble makes the web look hand-strung.
                float angle = (offset + i * step) * Mathf.Deg2Rad;
                float wobble = radius * (float)(rng.NextDouble() * 0.12 - 0.06);
                var node = new ReliquaryNode
                {
                    index = web.nodes.Count,
                    ring = r + 1,
                    position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius + wobble),
                };
                web.nodes.Add(node);
                ring.Add(node);
            }
            rings.Add(ring);
        }

        // Links: ring 1 to the core; every outer node to the nearest node of the ring inside it,
        // sometimes the second nearest too. Every inner node keeps at least one outward link.
        foreach (ReliquaryNode node in rings[0]) Link(web, node.index, 0);
        for (int r = 1; r < rings.Count; r++)
        {
            List<ReliquaryNode> inner = rings[r - 1];
            var outwardLinks = new HashSet<int>();
            foreach (ReliquaryNode node in rings[r])
            {
                var sorted = new List<ReliquaryNode>(inner);
                sorted.Sort((a, b) => Vector2.Distance(a.position, node.position).CompareTo(Vector2.Distance(b.position, node.position)));
                Link(web, node.index, sorted[0].index);
                outwardLinks.Add(sorted[0].index);
                if (sorted.Count > 1 && rng.NextDouble() < 0.4)
                {
                    Link(web, node.index, sorted[1].index);
                    outwardLinks.Add(sorted[1].index);
                }
            }
            foreach (ReliquaryNode lonely in inner)
            {
                if (outwardLinks.Contains(lonely.index)) continue;
                ReliquaryNode nearest = null;
                foreach (ReliquaryNode node in rings[r])
                    if (nearest == null || Vector2.Distance(node.position, lonely.position) < Vector2.Distance(nearest.position, lonely.position)) nearest = node;
                if (nearest != null) Link(web, nearest.index, lonely.index);
            }
        }

        // A Relic at its level, in the outer ring.
        // (The spot is always rolled, so the layout doesn't change once the relic is owned.)
        RelicDef relic = config.FindRelic(classId, level);
        int relicIndex = -1;
        if (relic != null)
        {
            List<ReliquaryNode> outer = rings[rings.Count - 1];
            relicIndex = outer[rng.Next(outer.Count)].index;
            if (Reliquary.IsRelicUnlocked(relic) && !Reliquary.IsBought(classId, relicIndex)) relicIndex = -1;
        }

        // Each node rolls from its own seed, so unlocking new content only changes the nodes that roll it.
        int rollLevel = Mathf.Min(config.maxLevel, level + prestige * config.prestigeLevelShift);
        foreach (ReliquaryNode node in web.nodes)
        {
            if (node.ring == 0) continue;
            if (node.index == relicIndex)
            {
                node.type = ReliquaryNodeType.Relic;
                node.relic = relic;
                node.rarity = Rarity.UltraRare;
                node.cost = config.relicCost;
                continue;
            }
            var nodeRng = new System.Random(StableHash($"{classId}|{level}|{prestige}|{node.index}"));
            FillNode(config, web, node, nodeRng, rollLevel);
        }
        return web;
    }

    static void FillNode(ReliquaryConfigSO config, ReliquaryWeb web, ReliquaryNode node, System.Random rng, int rollLevel)
    {
        Rarity rarity = RollRarity(config, rng, rollLevel);
        ReliquaryNodeType type = RollType(config, rng);

        ReliquaryEntry entry = null;
        if (type == ReliquaryNodeType.Candle) entry = Pick(config.candles, web, rarity, rng);
        else if (type == ReliquaryNodeType.Item) entry = Pick(config.items, web, rarity, rng);
        else if (type == ReliquaryNodeType.Addon) entry = Pick(config.addons, web, rarity, rng);

        // Nothing of that kind left to roll (e.g. no add-ons for this class): fall back to a candle.
        if (type != ReliquaryNodeType.EssenceCache && entry == null)
        {
            type = ReliquaryNodeType.Candle;
            entry = Pick(config.candles, web, rarity, rng);
            if (entry == null) type = ReliquaryNodeType.EssenceCache;
        }

        node.type = type;
        if (entry != null)
        {
            node.contentId = entry.id;
            node.rarity = entry.rarity;
        }
        else
        {
            node.rarity = rarity;
        }
        node.cost = config.Cost(node.rarity);
    }

    static ReliquaryNodeType RollType(ReliquaryConfigSO config, System.Random rng)
    {
        float total = config.candleWeight + config.addonWeight + config.itemWeight + config.cacheWeight;
        float roll = (float)rng.NextDouble() * Mathf.Max(0.001f, total);
        if ((roll -= config.candleWeight) < 0f) return ReliquaryNodeType.Candle;
        if ((roll -= config.addonWeight) < 0f) return ReliquaryNodeType.Addon;
        if ((roll -= config.itemWeight) < 0f) return ReliquaryNodeType.Item;
        return ReliquaryNodeType.EssenceCache;
    }

    static Rarity RollRarity(ReliquaryConfigSO config, System.Random rng, int level)
    {
        ReliquaryConfigSO.RarityBand band = config.BandFor(level);
        if (band == null || band.weights == null || band.weights.Length == 0) return Rarity.Common;
        float total = 0f;
        foreach (float w in band.weights) total += Mathf.Max(0f, w);
        float roll = (float)rng.NextDouble() * total;
        for (int i = 0; i < band.weights.Length; i++)
        {
            roll -= Mathf.Max(0f, band.weights[i]);
            if (roll < 0f) return (Rarity)Mathf.Min(i, (int)Rarity.UltraRare);
        }
        return Rarity.Common;
    }

    /// <summary>A random available entry of <paramref name="rarity"/>, stepping down a rarity until something fits.</summary>
    static T Pick<T>(List<T> pool, ReliquaryWeb web, Rarity rarity, System.Random rng) where T : ReliquaryEntry
    {
        for (int r = (int)rarity; r >= 0; r--)
        {
            var candidates = pool.FindAll(e => e.rarity == (Rarity)r && Reliquary.IsAvailable(e, web.classId));
            if (candidates.Count > 0) return candidates[rng.Next(candidates.Count)];
        }
        return null;
    }

    static void Link(ReliquaryWeb web, int a, int b)
    {
        if (a == b) return;
        if (!web.nodes[a].links.Contains(b)) web.nodes[a].links.Add(b);
        if (!web.nodes[b].links.Contains(a)) web.nodes[b].links.Add(a);
    }

    /// <summary>FNV-1a: the same on every platform and run (string.GetHashCode isn't guaranteed to be).</summary>
    public static int StableHash(string text)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return (int)hash;
        }
    }
}
