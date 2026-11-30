using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Saved Reliquary progress: the Essence wallet, the shared inventory of candles / items / add-ons,
/// each class's web level, prestige and bought nodes, and unlocked Relics. Webs are generated from a
/// seed (see <see cref="ReliquaryWeb"/>); content comes from Resources/ReliquaryConfig.
/// </summary>
public static class Reliquary
{
    public enum BuyCheck { Ok, Owned, Core, NotConnected, NotEnoughEssence, ClassLocked }

    /// <summary>What a purchase did, for the screen to animate.</summary>
    public struct BuyResult
    {
        public bool success;
        public ReliquaryNode node;
        /// <summary>Essence an Essence Cache paid back.</summary>
        public int refund;
        /// <summary>The purchase completed the web, which moved on to the next level.</summary>
        public bool levelledUp;
        /// <summary>The purchase completed the last level's web (prestige is now possible, if any tiers are left).</summary>
        public bool mastered;
    }

    const string RESOURCE_PATH = "ReliquaryConfig";
    const string ESSENCE_KEY = "reliquary_essence";
    const string INVENTORY_KEY = "reliquary_inventory";
    const string RELICS_KEY = "reliquary_relics";
    const string LEVEL_PREFIX = "reliquary_level_";
    const string PRESTIGE_PREFIX = "reliquary_prestige_";
    const string BOUGHT_PREFIX = "reliquary_bought_";
    const string PALETTE_PREFIX = "reliquary_palette_";

    static ReliquaryConfigSO config;
    static Dictionary<string, int> inventory;
    static HashSet<string> relics;
    static readonly Dictionary<string, HashSet<int>> bought = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, ReliquaryWeb> webs = new Dictionary<string, ReliquaryWeb>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised after anything saved here changes (Essence, inventory, webs).</summary>
    public static event Action Changed;

    public static ReliquaryConfigSO Config
    {
        get
        {
            if (config == null)
            {
                config = Resources.Load<ReliquaryConfigSO>(RESOURCE_PATH);
                if (config == null)
                {
                    Debug.LogWarning($"No Resources/{RESOURCE_PATH} asset; using built-in defaults. Run Tools/CODENAME/Build Reliquary.");
                    config = ScriptableObject.CreateInstance<ReliquaryConfigSO>();
                    ReliquaryDefaults.AddMissing(config);
                }
            }
            return config;
        }
    }

    #region Essence

    public static int Essence => PlayerPrefs.GetInt(ESSENCE_KEY, 0);

    public static void AddEssence(int amount)
    {
        if (amount == 0) return;
        PlayerPrefs.SetInt(ESSENCE_KEY, Mathf.Max(0, Essence + amount));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    static bool SpendEssence(int amount)
    {
        if (Essence < amount) return false;
        PlayerPrefs.SetInt(ESSENCE_KEY, Essence - amount);
        return true;
    }

    #endregion

    #region Inventory

    public static int Count(string id)
    {
        LoadInventory();
        return !string.IsNullOrEmpty(id) && inventory.TryGetValue(id, out int count) ? count : 0;
    }

    /// <summary>Every owned entry id with its count.</summary>
    public static IEnumerable<KeyValuePair<string, int>> Owned()
    {
        LoadInventory();
        foreach (var pair in inventory) if (pair.Value > 0) yield return pair;
    }

    public static void Give(string id, int amount = 1)
    {
        if (string.IsNullOrEmpty(id) || amount == 0) return;
        LoadInventory();
        inventory[id] = Mathf.Clamp(Count(id) + amount, 0, 99);
        SaveInventory();
        Changed?.Invoke();
    }

    /// <summary>Removes one; false if none are owned.</summary>
    public static bool Take(string id)
    {
        if (Count(id) <= 0) return false;
        inventory[id] = Count(id) - 1;
        SaveInventory();
        Changed?.Invoke();
        return true;
    }

    static void LoadInventory()
    {
        if (inventory != null) return;
        inventory = new Dictionary<string, int>();
        foreach (string part in PlayerPrefs.GetString(INVENTORY_KEY, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = part.Split(':');
            if (kv.Length == 2 && int.TryParse(kv[1], out int count) && count > 0) inventory[kv[0]] = count;
        }
    }

    static void SaveInventory()
    {
        var sb = new StringBuilder();
        foreach (var pair in inventory)
        {
            if (pair.Value <= 0) continue;
            if (sb.Length > 0) sb.Append(',');
            sb.Append(pair.Key).Append(':').Append(pair.Value);
        }
        PlayerPrefs.SetString(INVENTORY_KEY, sb.ToString());
        PlayerPrefs.Save();
    }

    #endregion

    #region Relics & availability

    static void LoadRelics()
    {
        if (relics != null) return;
        relics = new HashSet<string>(PlayerPrefs.GetString(RELICS_KEY, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsRelicUnlocked(RelicDef relic)
    {
        if (relic == null) return false;
        LoadRelics();
        return relics.Contains(relic.Key);
    }

    static void UnlockRelic(RelicDef relic)
    {
        LoadRelics();
        if (!relics.Add(relic.Key)) return;
        PlayerPrefs.SetString(RELICS_KEY, string.Join(",", relics));
        webs.Clear(); // new content can roll now
    }

    /// <summary>True if an unlocked relic opened up the candle / item with this id.</summary>
    public static bool IsUnlockedByRelic(string id)
    {
        foreach (RelicDef relic in Config.relics)
            if (relic.unlockId == id && IsRelicUnlocked(relic)) return true;
        return false;
    }

    /// <summary>Whether <paramref name="entry"/> can roll in <paramref name="classId"/>'s web.</summary>
    public static bool IsAvailable(ReliquaryEntry entry, string classId)
    {
        if (entry == null || !entry.UsableBy(classId)) return false;
        if (entry.prestigeOnly && Prestige(classId) < Config.maxPrestige) return false;
        if (entry is AddonDef addon) return IsAvailable(Config.FindItem(addon.itemId), classId);
        return !entry.unlockedByRelic || IsUnlockedByRelic(entry.id);
    }

    public static bool HasPalette(string classId) => HasRelicReward(classId, RelicReward.Palette);

    public static bool PaletteOn(string classId) => HasPalette(classId) && PlayerPrefs.GetInt(PALETTE_PREFIX + classId, 1) == 1;

    public static void SetPalette(string classId, bool on)
    {
        PlayerPrefs.SetInt(PALETTE_PREFIX + classId, on ? 1 : 0);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <summary>The class's Relic title (e.g. "the Ferryman"), or null.</summary>
    public static string Title(string classId)
    {
        foreach (RelicDef relic in Config.relics)
            if (relic.reward == RelicReward.Title && string.Equals(relic.classId, classId, StringComparison.OrdinalIgnoreCase) && IsRelicUnlocked(relic))
                return relic.unlockId;
        return null;
    }

    static bool HasRelicReward(string classId, RelicReward reward)
    {
        foreach (RelicDef relic in Config.relics)
            if (relic.reward == reward && string.Equals(relic.classId, classId, StringComparison.OrdinalIgnoreCase) && IsRelicUnlocked(relic))
                return true;
        return false;
    }

    /// <summary>Tint for a class's Shrouded Palette.</summary>
    public static Color PaletteColor(string classId)
    {
        switch (classId)
        {
            case "Soldier": return new Color(0.72f, 0.84f, 1f);
            case "Orc": return new Color(1f, 0.78f, 0.62f);
            case "Reaper": return new Color(0.82f, 0.7f, 1f);
            case "Tinkerer": return new Color(0.7f, 1f, 0.82f);
            default: return new Color(0.85f, 0.85f, 1f);
        }
    }

    #endregion

    #region Webs

    public static int Level(string classId) => Mathf.Clamp(PlayerPrefs.GetInt(LEVEL_PREFIX + classId, 1), 1, Config.maxLevel);

    public static int Prestige(string classId) => Mathf.Clamp(PlayerPrefs.GetInt(PRESTIGE_PREFIX + classId, 0), 0, Config.maxPrestige);

    public static ReliquaryWeb Web(string classId)
    {
        int level = Level(classId), prestige = Prestige(classId);
        if (webs.TryGetValue(classId, out ReliquaryWeb web) && web.level == level && web.prestige == prestige) return web;
        web = ReliquaryWeb.Generate(Config, classId, level, prestige);
        webs[classId] = web;
        return web;
    }

    static HashSet<int> Bought(string classId)
    {
        if (bought.TryGetValue(classId, out HashSet<int> set)) return set;
        set = new HashSet<int>();
        foreach (string part in PlayerPrefs.GetString(BOUGHT_PREFIX + classId, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(part, out int index)) set.Add(index);
        bought[classId] = set;
        return set;
    }

    static void SaveBought(string classId) => PlayerPrefs.SetString(BOUGHT_PREFIX + classId, string.Join(",", Bought(classId)));

    public static bool IsBought(string classId, int index) => index == 0 || Bought(classId).Contains(index);

    public static int BoughtCount(string classId) => Bought(classId).Count;

    public static bool IsConnected(ReliquaryWeb web, ReliquaryNode node)
    {
        foreach (int link in node.links)
            if (IsBought(web.classId, link)) return true;
        return false;
    }

    public static BuyCheck Check(ReliquaryWeb web, ReliquaryNode node)
    {
        if (node.type == ReliquaryNodeType.Core) return BuyCheck.Core;
        if (IsBought(web.classId, node.index)) return BuyCheck.Owned;
        if (!Unlocks.IsClassUnlocked(web.classId)) return BuyCheck.ClassLocked;
        if (!IsConnected(web, node)) return BuyCheck.NotConnected;
        if (Essence < node.cost) return BuyCheck.NotEnoughEssence;
        return BuyCheck.Ok;
    }

    /// <summary>
    /// The cheapest run of unbought nodes from what's owned to <paramref name="target"/> (inclusive),
    /// nearest first. Empty if the target is owned.
    /// </summary>
    public static List<ReliquaryNode> PathTo(ReliquaryWeb web, ReliquaryNode target)
    {
        var path = new List<ReliquaryNode>();
        if (IsBought(web.classId, target.index)) return path;

        int n = web.nodes.Count;
        var dist = new int[n];
        var prev = new int[n];
        var done = new bool[n];
        for (int i = 0; i < n; i++) { dist[i] = int.MaxValue; prev[i] = -1; }
        for (int i = 0; i < n; i++) if (IsBought(web.classId, i)) dist[i] = 0;

        for (int step = 0; step < n; step++)
        {
            int u = -1;
            for (int i = 0; i < n; i++) if (!done[i] && dist[i] != int.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0) break;
            done[u] = true;
            if (u == target.index) break;
            foreach (int v in web.nodes[u].links)
            {
                int cost = IsBought(web.classId, v) ? 0 : web.nodes[v].cost;
                if (dist[u] + cost < dist[v]) { dist[v] = dist[u] + cost; prev[v] = u; }
            }
        }

        for (int at = target.index; at >= 0 && !IsBought(web.classId, at); at = prev[at]) path.Insert(0, web.nodes[at]);
        return path;
    }

    public static int PathCost(List<ReliquaryNode> path)
    {
        int total = 0;
        foreach (ReliquaryNode node in path) total += node.cost;
        return total;
    }

    /// <summary>Buys one node: pays, hands out what it holds, and advances the web if that was the last node.</summary>
    public static BuyResult Buy(ReliquaryWeb web, ReliquaryNode node)
    {
        var result = new BuyResult { node = node };
        if (Check(web, node) != BuyCheck.Ok || !SpendEssence(node.cost)) return result;

        Bought(web.classId).Add(node.index);
        SaveBought(web.classId);
        result.success = true;

        switch (node.type)
        {
            case ReliquaryNodeType.Candle:
            case ReliquaryNodeType.Item:
            case ReliquaryNodeType.Addon:
                LoadInventory();
                inventory[node.contentId] = Mathf.Clamp(Count(node.contentId) + 1, 0, 99);
                SaveInventory();
                break;
            case ReliquaryNodeType.EssenceCache:
                Vector2 range = Config.cacheRefund;
                result.refund = Mathf.RoundToInt(node.cost * UnityEngine.Random.Range(range.x, range.y));
                PlayerPrefs.SetInt(ESSENCE_KEY, Essence + result.refund);
                break;
            case ReliquaryNodeType.Relic:
                UnlockRelic(node.relic);
                break;
        }

        if (IsComplete(web))
        {
            if (web.level < Config.maxLevel)
            {
                PlayerPrefs.SetInt(LEVEL_PREFIX + web.classId, web.level + 1);
                Bought(web.classId).Clear();
                SaveBought(web.classId);
                result.levelledUp = true;
            }
            else
            {
                result.mastered = true;
            }
        }

        PlayerPrefs.Save();
        Changed?.Invoke();
        return result;
    }

    public static bool IsComplete(ReliquaryWeb web)
    {
        foreach (ReliquaryNode node in web.nodes)
            if (!IsBought(web.classId, node.index)) return false;
        return true;
    }

    /// <summary>The last level's web is complete.</summary>
    public static bool IsMastered(string classId) => Level(classId) >= Config.maxLevel && IsComplete(Web(classId));

    public static bool CanPrestige(string classId) => IsMastered(classId) && Prestige(classId) < Config.maxPrestige;

    /// <summary>Resets the class's web to level 1 at the next prestige tier. Inventory, Relics and Essence stay.</summary>
    public static bool DoPrestige(string classId)
    {
        if (!CanPrestige(classId)) return false;
        PlayerPrefs.SetInt(PRESTIGE_PREFIX + classId, Prestige(classId) + 1);
        PlayerPrefs.SetInt(LEVEL_PREFIX + classId, 1);
        Bought(classId).Clear();
        SaveBought(classId);
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    #endregion

    #region Dev tools

    /// <summary>Dev tools: buys every node of the class's current web for free (advancing it).</summary>
    public static void DevCompleteWeb(string classId)
    {
        if (!Unlocks.IsClassUnlocked(classId)) return;
        ReliquaryWeb web = Web(classId);
        // Fund it first, then buy ring by ring so every node is connected when its turn comes.
        var order = new List<ReliquaryNode>(web.nodes);
        order.Sort((a, b) => a.ring.CompareTo(b.ring));
        int needed = 0;
        foreach (ReliquaryNode node in order) if (!IsBought(classId, node.index)) needed += node.cost;
        PlayerPrefs.SetInt(ESSENCE_KEY, Essence + needed);
        foreach (ReliquaryNode node in order)
        {
            if (IsBought(classId, node.index)) continue;
            if (!Buy(web, node).success) break;
        }
    }

    /// <summary>Dev tools: one of every candle, item and add-on.</summary>
    public static void DevGrantAll(int each = 1)
    {
        LoadInventory();
        foreach (CandleDef c in Config.candles) inventory[c.id] = Mathf.Clamp(Count(c.id) + each, 0, 99);
        foreach (ItemDef i in Config.items) inventory[i.id] = Mathf.Clamp(Count(i.id) + each, 0, 99);
        foreach (AddonDef a in Config.addons) inventory[a.id] = Mathf.Clamp(Count(a.id) + each, 0, 99);
        SaveInventory();
        Changed?.Invoke();
    }

    /// <summary>Wipes Essence, inventory, webs, prestige, relics and the saved loadout.</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(ESSENCE_KEY);
        PlayerPrefs.DeleteKey(INVENTORY_KEY);
        PlayerPrefs.DeleteKey(RELICS_KEY);
        foreach (string classId in KnownClasses())
        {
            PlayerPrefs.DeleteKey(LEVEL_PREFIX + classId);
            PlayerPrefs.DeleteKey(PRESTIGE_PREFIX + classId);
            PlayerPrefs.DeleteKey(BOUGHT_PREFIX + classId);
            PlayerPrefs.DeleteKey(PALETTE_PREFIX + classId);
        }
        RunLoadout.Clear();
        PlayerPrefs.Save();
        inventory = null;
        relics = null;
        bought.Clear();
        webs.Clear();
        Changed?.Invoke();
    }

    /// <summary>Class ids with webs: the GameManager's classes, plus any a relic names.</summary>
    public static List<string> KnownClasses()
    {
        var list = new List<string>();
        if (GameManager.Instance != null)
            foreach (ClassSO c in GameManager.Instance.AvailableClasses)
                if (c != null && !list.Contains(c.className)) list.Add(c.className);
        foreach (RelicDef relic in Config.relics)
            if (!list.Contains(relic.classId)) list.Add(relic.classId);
        return list;
    }

    #endregion

    // Re-read from PlayerPrefs on each play session (in case domain reload is disabled).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        config = null;
        inventory = null;
        relics = null;
        bought.Clear();
        webs.Clear();
        Changed = null;
    }
}
