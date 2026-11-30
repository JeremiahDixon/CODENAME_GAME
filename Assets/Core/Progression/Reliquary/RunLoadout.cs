using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the player picked in the Preparation panel: one candle, one item and up to two add-ons for it.
/// Saved, so Restart and the next visit to the panel start from the same picks. Nothing is spent until
/// a run actually starts (<see cref="RunSession.Begin"/>).
/// </summary>
public static class RunLoadout
{
    const string KEY = "reliquary_loadout";

    public static string CandleId { get; private set; } = "";
    public static string ItemId { get; private set; } = "";
    public static string Addon1 { get; private set; } = "";
    public static string Addon2 { get; private set; } = "";

    static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        string[] parts = PlayerPrefs.GetString(KEY, "").Split('|');
        CandleId = parts.Length > 0 ? parts[0] : "";
        ItemId = parts.Length > 1 ? parts[1] : "";
        Addon1 = parts.Length > 2 ? parts[2] : "";
        Addon2 = parts.Length > 3 ? parts[3] : "";
    }

    public static void Set(string candle, string item, string addon1, string addon2)
    {
        loaded = true;
        CandleId = candle ?? "";
        ItemId = item ?? "";
        Addon1 = string.IsNullOrEmpty(ItemId) ? "" : addon1 ?? "";
        Addon2 = string.IsNullOrEmpty(ItemId) ? "" : addon2 ?? "";
        PlayerPrefs.SetString(KEY, $"{CandleId}|{ItemId}|{Addon1}|{Addon2}");
        PlayerPrefs.Save();
    }

    public static void Clear() => Set("", "", "", "");

    /// <summary>
    /// The saved picks that can actually be used by <paramref name="classId"/> right now (owned, right class,
    /// add-ons that fit the item). <paramref name="dropped"/> names whatever had to be left out.
    /// </summary>
    public static void Resolve(string classId, out CandleDef candle, out ItemDef item, out List<AddonDef> addons, out List<string> dropped)
    {
        Load();
        ReliquaryConfigSO config = Reliquary.Config;
        dropped = new List<string>();
        addons = new List<AddonDef>();

        candle = config.FindCandle(CandleId);
        if (candle != null && (Reliquary.Count(candle.id) <= 0 || !candle.UsableBy(classId)))
        {
            dropped.Add(candle.displayName);
            candle = null;
        }

        item = config.FindItem(ItemId);
        if (item != null && (Reliquary.Count(item.id) <= 0 || !item.UsableBy(classId)))
        {
            dropped.Add(item.displayName);
            item = null;
        }

        if (item == null) return;
        var used = new Dictionary<string, int>();
        foreach (string id in new[] { Addon1, Addon2 })
        {
            AddonDef addon = config.FindAddon(id);
            if (addon == null) continue;
            used.TryGetValue(addon.id, out int already);
            if (addon.itemId != item.id || Reliquary.Count(addon.id) <= already)
            {
                dropped.Add(addon.displayName);
                continue;
            }
            used[addon.id] = already + 1;
            addons.Add(addon);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        loaded = false;
        CandleId = ItemId = Addon1 = Addon2 = "";
    }
}
