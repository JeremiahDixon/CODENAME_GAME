using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's progress in the constellation (the out-of-run skill tree): which stars are lit,
/// lighting stars with gold, respec, and applying lit stars to a newly spawned player.
/// The layout comes from Resources/Constellation; lit star ids are saved in PlayerPrefs.
/// </summary>
public static class Constellation
{
    public enum LightCheck { Ok, AlreadyLit, NotConnected, Excluded, NotEnoughGold, ClassLocked }

    const string LIT_KEY = "constellation_lit";
    const string RESOURCE_PATH = "Constellation";

    /// <summary>Source object for the stat modifiers the constellation adds.</summary>
    static readonly object ModifierSource = new object();

    static ConstellationSO tree;
    static HashSet<string> lit;

    /// <summary>Raised after a star is lit or the tree is respecced.</summary>
    public static event Action Changed;

    public static ConstellationSO Tree
    {
        get
        {
            if (tree == null)
            {
                tree = Resources.Load<ConstellationSO>(RESOURCE_PATH);
                if (tree == null) Debug.LogError($"No Resources/{RESOURCE_PATH} asset. Run Tools/CODENAME/Build Constellation.");
            }
            return tree;
        }
    }

    static int Gold => GameManager.Instance != null ? GameManager.Instance.Gold : 0;

    public static bool IsLit(StarNode node)
    {
        if (node == null) return false;
        if (node.kind == StarKind.Core) return true;
        Load();
        return lit.Contains(node.id);
    }

    /// <summary>The lit star that blocks <paramref name="node"/> (same exclusive group), or null.</summary>
    public static StarNode BlockedBy(StarNode node)
    {
        if (Tree == null || node == null || string.IsNullOrEmpty(node.exclusiveGroup)) return null;
        foreach (StarNode other in Tree.nodes)
        {
            if (other != node && other.exclusiveGroup == node.exclusiveGroup && IsLit(other)) return other;
        }
        return null;
    }

    public static bool IsConnected(StarNode node)
    {
        if (Tree == null || node == null) return false;
        foreach (StarNode neighbour in Tree.Neighbours(node))
            if (IsLit(neighbour)) return true;
        return false;
    }

    public static LightCheck Check(StarNode node)
    {
        if (IsLit(node)) return LightCheck.AlreadyLit;
        if (!IsConnected(node)) return LightCheck.NotConnected;
        if (BlockedBy(node) != null) return LightCheck.Excluded;
        if (node.IsClassStar && !Unlocks.IsClassUnlocked(node.requiredClass)) return LightCheck.ClassLocked;
        if (Gold < node.cost) return LightCheck.NotEnoughGold;
        return LightCheck.Ok;
    }

    /// <summary>Spends the gold and lights the star. False if it can't be lit right now.</summary>
    public static bool TryLight(StarNode node)
    {
        if (Check(node) != LightCheck.Ok) return false;
        if (node.cost > 0 && (GameManager.Instance == null || !GameManager.Instance.SpendGold(node.cost))) return false;
        lit.Add(node.id);
        Save();
        Changed?.Invoke();
        return true;
    }

    public static int LitCount
    {
        get
        {
            int count = 0;
            if (Tree == null) return 0;
            foreach (StarNode node in Tree.nodes)
                if (node.kind != StarKind.Core && IsLit(node)) count++;
            return count;
        }
    }

    /// <summary>Gold a respec gives back before its fee: the current cost of every lit star.</summary>
    public static int RefundValue
    {
        get
        {
            int total = 0;
            if (Tree == null) return 0;
            foreach (StarNode node in Tree.nodes)
                if (node.kind != StarKind.Core && IsLit(node)) total += node.cost;
            return total;
        }
    }

    public static int RespecCost => Tree != null ? Tree.respecCost : 0;

    public static bool CanRespec => LitCount > 0 && Gold + RefundValue >= RespecCost;

    /// <summary>Unlights every star, refunding its cost minus the flat respec fee.</summary>
    public static bool Respec()
    {
        if (!CanRespec || GameManager.Instance == null) return false;
        int refund = RefundValue;
        lit.Clear();
        Save();
        GameManager.Instance.GainGold(refund);
        GameManager.Instance.SpendGold(RespecCost);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Dev tools: unlight everything without touching gold.</summary>
    public static void ResetAll()
    {
        Load();
        lit.Clear();
        Save();
        Changed?.Invoke();
    }

    public static IEnumerable<StarNode> LitNodes()
    {
        if (Tree == null) yield break;
        foreach (StarNode node in Tree.nodes)
            if (IsLit(node)) yield return node;
    }

    /// <summary>Powerups a run as <paramref name="playerClass"/> starts with (level 1 of each). PowerupMenu grants these.</summary>
    public static IEnumerable<PowerupSO> StartingPowerups(ClassSO playerClass)
    {
        foreach (StarNode node in LitNodes())
            if (node.startingPowerup != null && node.AppliesTo(playerClass)) yield return node.startingPowerup;
    }

    /// <summary>Applies every lit star's stat and health bonuses. Called once when the player spawns.</summary>
    public static void ApplyTo(IPlayer player)
    {
        if (player == null || Tree == null) return;

        int flatHealth = 0;
        float percentHealth = 0f;
        foreach (StarNode node in LitNodes())
        {
            if (!node.AppliesTo(player.Class)) continue; // Another class's star.
            foreach (StarEffect effect in node.effects)
            {
                switch (effect.type)
                {
                    case StarEffectType.Stat:
                        player.Stats.AddModifier(effect.stat, new StatModifier(effect.modifierKind, effect.amount, ModifierSource));
                        break;
                    case StarEffectType.MaxHealthFlat:
                        flatHealth += Mathf.RoundToInt(effect.amount);
                        break;
                    case StarEffectType.MaxHealthPercent:
                        percentHealth += effect.amount;
                        break;
                }
            }
        }

        if (flatHealth != 0 || percentHealth != 0f)
        {
            int max = Mathf.RoundToInt((player.Health.Max + flatHealth) * (1f + percentHealth));
            player.Health.SetMaxAndFill(max);
        }
    }

    static void Load()
    {
        if (lit != null) return;
        lit = new HashSet<string>();
        string saved = PlayerPrefs.GetString(LIT_KEY, "");
        foreach (string id in saved.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            lit.Add(id.Trim());
    }

    static void Save()
    {
        PlayerPrefs.SetString(LIT_KEY, string.Join(",", lit));
        PlayerPrefs.Save();
    }

    // Re-read from PlayerPrefs on each play session (in case domain reload is disabled).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        lit = null;
        tree = null;
        Changed = null;
    }
}
