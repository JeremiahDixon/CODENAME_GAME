using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// First-pass Reliquary content (candles, items, add-ons, relics), used to fill Resources/ReliquaryConfig.
/// <see cref="AddMissing"/> only adds entries whose id isn't in the asset yet, so tuning done in the
/// inspector is never overwritten. Also the fallback when the asset is missing.
/// </summary>
public static class ReliquaryDefaults
{
    static readonly Color Wax = new Color(0.95f, 0.9f, 0.78f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.32f);
    static readonly Color Blood = new Color(0.9f, 0.22f, 0.25f);
    static readonly Color Ash = new Color(0.55f, 0.55f, 0.6f);
    static readonly Color Bronze = new Color(0.85f, 0.6f, 0.3f);
    static readonly Color Pale = new Color(0.75f, 0.85f, 1f);
    static readonly Color Violet = new Color(0.7f, 0.45f, 1f);

    /// <summary>Adds every default entry whose id (or relic class+level) isn't already in <paramref name="config"/>. Returns how many were added.</summary>
    public static int AddMissing(ReliquaryConfigSO config)
    {
        int added = 0;
        foreach (CandleDef c in Candles()) if (config.FindCandle(c.id) == null) { config.candles.Add(c); added++; }
        foreach (ItemDef i in Items()) if (config.FindItem(i.id) == null) { config.items.Add(i); added++; }
        foreach (AddonDef a in Addons()) if (config.FindAddon(a.id) == null) { config.addons.Add(a); added++; }
        foreach (RelicDef r in Relics()) if (config.FindRelic(r.classId, r.level) == null) { config.relics.Add(r); added++; }
        return added;
    }

    #region Candles

    static CandleDef Candle(string id, string name, CandleFamily family, Rarity rarity, Color color, string description, string flavor = "")
        => new CandleDef { id = id, displayName = name, family = family, rarity = rarity, color = color, description = description, flavor = flavor };

    static StarEffect Pct(StatType stat, float amount) => StarEffect.Stat(stat, ModifierKind.PercentAdd, amount);
    static StarEffect Flat(StatType stat, float amount) => StarEffect.Stat(stat, ModifierKind.Flat, amount);

    public static List<CandleDef> Candles()
    {
        var list = new List<CandleDef>();

        // Fortune: more rewards.
        foreach (EssenceCategory category in System.Enum.GetValues(typeof(EssenceCategory)))
        {
            var c = Candle("tallow_" + category.ToString().ToLowerInvariant(), "Tallow Stub of " + category, CandleFamily.Fortune, Rarity.Common,
                ReliquaryText.CategoryColor(category), $"+25% {category} Essence.", "A stub of plain tallow, scored with a single word.");
            switch (category)
            {
                case EssenceCategory.Slaughter: c.modifiers.slaughterEssence = 0.25f; break;
                case EssenceCategory.Endurance: c.modifiers.enduranceEssence = 0.25f; break;
                case EssenceCategory.Plunder: c.modifiers.plunderEssence = 0.25f; break;
                default: c.modifiers.valorEssence = 0.25f; break;
            }
            list.Add(c);
        }

        var taper = Candle("bright_taper", "Bright Taper", CandleFamily.Fortune, Rarity.Uncommon, Wax, "+25% Essence in every category.", "Burns clean and tall.");
        taper.modifiers.allEssence = 0.25f;
        list.Add(taper);

        var gilded = Candle("gilded_candle", "Gilded Candle", CandleFamily.Fortune, Rarity.Uncommon, Gold, "+40% gold.", "Gold leaf curls off it as it melts.");
        gilded.effects.Add(Pct(StatType.GoldGainMultiplier, 0.4f));
        list.Add(gilded);

        var hoarder = Candle("hoarders_wick", "Hoarder's Wick", CandleFamily.Fortune, Rarity.Rare, Gold, "+75% gold.\n+50% Plunder Essence.", "Never lit twice. Never wasted.");
        hoarder.effects.Add(Pct(StatType.GoldGainMultiplier, 0.75f));
        hoarder.modifiers.plunderEssence = 0.5f;
        list.Add(hoarder);

        // Ritual: harder run, bigger payout.
        var bloodMoon = Candle("blood_moon", "Blood Moon", CandleFamily.Ritual, Rarity.Uncommon, Blood, "Enemies have +30% HP.\n+60% XP.\n+25% Slaughter Essence.", "The night runs red, and so do they.");
        bloodMoon.effects.Add(Pct(StatType.EnemyHealthMultiplier, 0.3f));
        bloodMoon.effects.Add(Pct(StatType.ExperienceMultiplier, 0.6f));
        bloodMoon.modifiers.slaughterEssence = 0.25f;
        list.Add(bloodMoon);

        var hungry = Candle("hungry_wax", "Hungry Wax", CandleFamily.Ritual, Rarity.Rare, Blood, "+40% enemy spawns.\n+25% XP.", "It draws them in like moths.");
        hungry.effects.Add(Pct(StatType.ExperienceMultiplier, 0.25f));
        hungry.modifiers.spawnRate = 1.4f;
        list.Add(hungry);

        var ashen = Candle("ashen_candle", "Ashen Candle", CandleFamily.Ritual, Rarity.Rare, Ash, "No health pods drop.\n+50% Essence in every category.", "Nothing grows where its smoke settles.");
        ashen.modifiers.noHealthPods = true;
        ashen.modifiers.allEssence = 0.5f;
        list.Add(ashen);

        var black = Candle("black_candle", "Black Candle", CandleFamily.Ritual, Rarity.VeryRare, new Color(0.35f, 0.2f, 0.45f),
            "Enemies have +50% HP and deal +30% damage.\n+100% Essence in every category.\n+50% gold.", "Its flame gives no light.");
        black.effects.Add(Pct(StatType.EnemyHealthMultiplier, 0.5f));
        black.effects.Add(Pct(StatType.DamageTakenMultiplier, 0.3f));
        black.effects.Add(Pct(StatType.GoldGainMultiplier, 0.5f));
        black.modifiers.allEssence = 1f;
        list.Add(black);

        var eclipse = Candle("eclipse_candle", "Eclipse Candle", CandleFamily.Ritual, Rarity.UltraRare, new Color(0.95f, 0.35f, 0.2f),
            "Black Candle and Early Bell together:\nenemies +50% HP, +30% damage, boss at 10:00.\n+200% Essence in every category. +50% gold.", "Two flames, one wick.");
        eclipse.effects.Add(Pct(StatType.EnemyHealthMultiplier, 0.5f));
        eclipse.effects.Add(Pct(StatType.DamageTakenMultiplier, 0.3f));
        eclipse.effects.Add(Pct(StatType.GoldGainMultiplier, 0.5f));
        eclipse.modifiers.bossTime = 600f;
        eclipse.modifiers.allEssence = 2f;
        list.Add(eclipse);

        // Bell: moves the boss.
        var late = Candle("late_bell", "Late Bell", CandleFamily.Bell, Rarity.Common, Bronze, "The boss arrives at 18:00 instead of 15:00.\n+25% Endurance Essence.", "Rung a little behind the hour.");
        late.modifiers.bossTime = 1080f;
        late.modifiers.enduranceEssence = 0.25f;
        list.Add(late);

        var early = Candle("early_bell", "Early Bell", CandleFamily.Bell, Rarity.Uncommon, Bronze, "The boss arrives at 10:00.\nValor Essence x1.5.", "It never waits for the hour.");
        early.modifiers.bossTime = 600f;
        early.modifiers.valorEssence = 0.5f;
        list.Add(early);

        var crossed = Candle("crossed_bell", "Crossed Bell", CandleFamily.Bell, Rarity.VeryRare, Violet, "This level's boss is replaced by another level's boss.\nValor Essence x2.", "Two bells, two tolls, one answer.");
        crossed.modifiers.bossSwap = true;
        crossed.modifiers.valorEssence = 1f;
        list.Add(crossed);

        // Blessing: a head start.
        var pale = Candle("pale_candle", "Pale Candle", CandleFamily.Blessing, Rarity.Common, Pale, "+1 level-up reroll.", "A second look, by candlelight.");
        pale.effects.Add(Flat(StatType.Rerolls, 1f));
        list.Add(pale);

        var scholar = Candle("scholars_candle", "Scholar's Candle", CandleFamily.Blessing, Rarity.Uncommon, Pale, "Start with 2 free level-ups.", "Burned down to the last page.");
        scholar.effects.Add(Flat(StatType.StartingLevelUps, 2f));
        list.Add(scholar);

        var seer = Candle("seers_candle", "Seer's Candle", CandleFamily.Blessing, Rarity.Rare, Pale, "+1 powerup choice on every level-up.", "Shows one more road.");
        seer.effects.Add(Flat(StatType.PowerupChoices, 1f));
        list.Add(seer);

        var votive = Candle("votive_of_return", "Votive of Return", CandleFamily.Blessing, Rarity.VeryRare, Gold, "+1 revive: survive a killing blow at 30% HP.", "Lit for someone who came back.");
        votive.effects.Add(Flat(StatType.Revives, 1f));
        list.Add(votive);

        var ward = Candle("ward_candle", "Ward Candle", CandleFamily.Blessing, Rarity.VeryRare, Pale, "Your item is not lost if you die before the boss.", "What is warded is not taken.");
        ward.modifiers.keepItemOnDeath = true;
        list.Add(ward);

        var ascendant = Candle("ascendant_candle", "Ascendant Candle", CandleFamily.Blessing, Rarity.UltraRare, Gold, "+1 revive.\n+1 powerup choice on every level-up.\n+100% Essence in every category.", "Only rolls at Prestige III.");
        ascendant.effects.Add(Flat(StatType.Revives, 1f));
        ascendant.effects.Add(Flat(StatType.PowerupChoices, 1f));
        ascendant.modifiers.allEssence = 1f;
        ascendant.prestigeOnly = true;
        list.Add(ascendant);

        // Class candles (unlocked by Relics).
        list.Add(ClassCandle("soldier_candle", "Drill Candle", "Soldier", Rarity.Rare, new Color(0.6f, 0.75f, 1f), "+25% melee damage.\n+15% melee range.",
            Pct(StatType.MeleeDamageMultiplier, 0.25f), Pct(StatType.MeleeRangeMultiplier, 0.15f)));
        list.Add(ClassCandle("orc_candle", "Warpaint Candle", "Orc", Rarity.Rare, new Color(1f, 0.55f, 0.3f), "Axe rush lasts 50% longer.\n+25% axe rush damage.",
            Pct(StatType.ClassAbilityDuration, 0.5f), Pct(StatType.ClassAbilityDamage, 0.25f)));
        list.Add(ClassCandle("reaper_candle", "Soulwick", "Reaper", Rarity.Rare, new Color(0.7f, 0.6f, 1f), "Soul storm cooldown -20%.\n+1 soul per storm.\n+5% soul chance on kill.",
            Pct(StatType.ClassAbilityCooldown, -0.2f), Flat(StatType.ClassAbilityCount, 1f), Flat(StatType.ClassProcChance, 0.05f)));
        list.Add(ClassCandle("tinkerer_candle", "Tinker's Taper", "Tinkerer", Rarity.Rare, new Color(0.5f, 1f, 0.7f), "Turret cooldown -20%.\n+1 turret out at once.",
            Pct(StatType.ClassAbilityCooldown, -0.2f), Flat(StatType.ClassAbilityCount, 1f)));

        list.Add(ClassCandle("soldier_ultra", "Last Rites", "Soldier", Rarity.UltraRare, new Color(0.9f, 0.9f, 1f), "+60% melee damage.\nYou take +25% damage.",
            Pct(StatType.MeleeDamageMultiplier, 0.6f), Pct(StatType.DamageTakenMultiplier, 0.25f)));
        list.Add(ClassCandle("orc_ultra", "Bloodfrenzy Candle", "Orc", Rarity.UltraRare, Blood, "Axe rush lasts twice as long.\n+50% axe rush damage.\n-10% armor.",
            Pct(StatType.ClassAbilityDuration, 1f), Pct(StatType.ClassAbilityDamage, 0.5f), Flat(StatType.Armor, -0.1f)));
        list.Add(ClassCandle("reaper_ultra", "Harvest Moon", "Reaper", Rarity.UltraRare, new Color(1f, 0.75f, 0.35f), "+25% soul chance on kill.\n+50% soul damage.\n-25% max HP.",
            Flat(StatType.ClassProcChance, 0.25f), Pct(StatType.ClassAbilityDamage, 0.5f), StarEffect.MaxHealthPercent(-0.25f)));
        list.Add(ClassCandle("tinkerer_ultra", "Overclock", "Tinkerer", Rarity.UltraRare, new Color(0.4f, 1f, 1f), "+2 turrets out at once.\n-20% damage.",
            Flat(StatType.ClassAbilityCount, 2f), Pct(StatType.DamageMultiplier, -0.2f)));

        return list;
    }

    static CandleDef ClassCandle(string id, string name, string className, Rarity rarity, Color color, string description, params StarEffect[] effects)
    {
        var c = Candle(id, name, CandleFamily.Blessing, rarity, color, description, $"{className} only. Unlocked by a Relic.");
        c.requiredClass = className;
        c.unlockedByRelic = true;
        c.effects.AddRange(effects);
        return c;
    }

    #endregion

    #region Items & add-ons

    static ItemDef Item(string id, string name, ItemKind kind, Rarity rarity, int charges, Color color, string description, string flavor = "")
        => new ItemDef { id = id, displayName = name, kind = kind, rarity = rarity, charges = charges, color = color, description = description, flavor = flavor };

    public static List<ItemDef> Items()
    {
        var list = new List<ItemDef>
        {
            Item("hourglass", "Hourglass", ItemKind.Hourglass, Rarity.Uncommon, 2, new Color(0.95f, 0.85f, 0.5f), "Freeze every enemy on screen for 3 s.", "The sand runs up."),
            Item("grave_bell", "Grave Bell", ItemKind.GraveBell, Rarity.Common, 3, Bronze, "A shockwave knocks back and stuns nearby enemies for 1 s.", "It tolls for them."),
            Item("lantern", "Lantern of Gathering", ItemKind.Lantern, Rarity.Uncommon, 2, new Color(1f, 0.75f, 0.35f), "Pull every XP orb and gold coin on the map to you.", "All lost things come to its light."),
            Item("bone_flask", "Bone Flask", ItemKind.BoneFlask, Rarity.Common, 1, new Color(0.85f, 0.95f, 0.75f), "Heal 40% of your max HP.", "Tastes of marrow."),
            Item("lucky_coin", "Lucky Coin", ItemKind.LuckyCoin, Rarity.Rare, 0, Gold, "Passive: +1 level-up reroll and +1 banish.", "Heads, you live."),
        };

        list.Add(ClassItem("war_horn", "War Horn", ItemKind.WarHorn, "Soldier", new Color(0.75f, 0.8f, 1f), "+40% damage and attack speed for 8 s."));
        list.Add(ClassItem("blood_totem", "Blood Totem", ItemKind.BloodTotem, "Orc", Blood, "Heal 25% of your max HP and gain +30% damage for 6 s."));
        list.Add(ClassItem("soul_jar", "Soul Jar", ItemKind.SoulJar, "Reaper", new Color(0.7f, 0.6f, 1f), "Release a burst of souls: 4x Attack Strength to every enemy near you."));
        list.Add(ClassItem("overcharger", "Overcharger", ItemKind.Overcharger, "Tinkerer", new Color(0.4f, 1f, 0.8f), "For 10 s: turret cooldown -60% and turrets last 50% longer."));
        return list;
    }

    static ItemDef ClassItem(string id, string name, ItemKind kind, string className, Color color, string description)
    {
        var item = Item(id, name, kind, Rarity.Rare, 2, color, description, $"{className} only. Unlocked by a Relic.");
        item.requiredClass = className;
        item.unlockedByRelic = true;
        return item;
    }

    static AddonDef Addon(string id, string name, string itemId, AddonEffect effect, float amount, Rarity rarity, string description, string requiredClass = null)
        => new AddonDef { id = id, displayName = name, itemId = itemId, effect = effect, amount = amount, rarity = rarity, description = description, requiredClass = requiredClass, color = ReliquaryText.RarityColor(rarity) };

    public static List<AddonDef> Addons() => new List<AddonDef>
    {
        Addon("cracked_glass", "Cracked Glass", "hourglass", AddonEffect.ExtraCharge, 1, Rarity.Common, "Hourglass: +1 charge."),
        Addon("still_sand", "Still Sand", "hourglass", AddonEffect.StillSand, 1.5f, Rarity.Uncommon, "Hourglass: freeze lasts 1.5 s longer."),
        Addon("shattered_moment", "Shattered Moment", "hourglass", AddonEffect.ShatteredMoment, 0.5f, Rarity.Rare, "Hourglass: frozen enemies take +50% damage."),
        Addon("iron_clapper", "Iron Clapper", "grave_bell", AddonEffect.IronClapper, 0.4f, Rarity.Common, "Grave Bell: +40% radius."),
        Addon("funeral_toll", "Funeral Toll", "grave_bell", AddonEffect.FuneralToll, 0.2f, Rarity.Rare, "Grave Bell: the wave deals 20% of max HP to non-bosses."),
        Addon("tithe", "Tithe", "grave_bell", AddonEffect.Tithe, 3, Rarity.Uncommon, "Grave Bell: enemies the wave kills give 3 gold each."),
        Addon("wide_wick", "Wide Wick", "lantern", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "Lantern: +1 charge."),
        Addon("rich_oil", "Rich Oil", "lantern", AddonEffect.RichOil, 0.25f, Rarity.Common, "Lantern: gathered XP is worth +25%."),
        Addon("moth_glass", "Moth Glass", "lantern", AddonEffect.MothGlass, 1, Rarity.Uncommon, "Lantern: heal 1 HP per orb gathered (up to 25% of max HP)."),
        Addon("marrow", "Marrow", "bone_flask", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "Bone Flask: +1 charge."),
        Addon("hardened_draught", "Hardened Draught", "bone_flask", AddonEffect.HardenedDraught, 3, Rarity.Rare, "Bone Flask: 3 s invulnerable after drinking."),
        Addon("bitter_dregs", "Bitter Dregs", "bone_flask", AddonEffect.BitterDregs, 0.1f, Rarity.Common, "Bone Flask: heals 60% instead, but -10% max HP for the run."),
        Addon("two_faced", "Two-Faced", "lucky_coin", AddonEffect.TwoFaced, 1, Rarity.Uncommon, "Lucky Coin: +1 more reroll and banish."),
        Addon("gilded_edge", "Gilded Edge", "lucky_coin", AddonEffect.Gilded, 1, Rarity.Rare, "Lucky Coin: +1 powerup choice on every level-up."),
        Addon("spare_reed", "Spare Reed", "war_horn", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "War Horn: +1 charge.", "Soldier"),
        Addon("totem_fang", "Totem Fang", "blood_totem", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "Blood Totem: +1 charge.", "Orc"),
        Addon("jar_stopper", "Jar Stopper", "soul_jar", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "Soul Jar: +1 charge.", "Reaper"),
        Addon("spare_coil", "Spare Coil", "overcharger", AddonEffect.ExtraCharge, 1, Rarity.Uncommon, "Overcharger: +1 charge.", "Tinkerer"),
    };

    #endregion

    #region Relics

    public static List<RelicDef> Relics()
    {
        var list = new List<RelicDef>();
        AddClassRelics(list, "Soldier", "soldier_candle", "Drill Candle", "war_horn", "War Horn", "soldier_ultra", "Last Rites", "the Unbroken");
        AddClassRelics(list, "Orc", "orc_candle", "Warpaint Candle", "blood_totem", "Blood Totem", "orc_ultra", "Bloodfrenzy Candle", "the Red Tide");
        AddClassRelics(list, "Reaper", "reaper_candle", "Soulwick", "soul_jar", "Soul Jar", "reaper_ultra", "Harvest Moon", "the Ferryman");
        AddClassRelics(list, "Tinkerer", "tinkerer_candle", "Tinker's Taper", "overcharger", "Overcharger", "tinkerer_ultra", "Overclock", "the Clockwright");
        return list;
    }

    static void AddClassRelics(List<RelicDef> list, string cls, string candleId, string candleName, string itemId, string itemName, string ultraId, string ultraName, string title)
    {
        list.Add(new RelicDef { classId = cls, level = 5, reward = RelicReward.ClassCandle, unlockId = candleId, displayName = $"Relic: {candleName}", description = $"{candleName} can now roll in the {cls}'s web." });
        list.Add(new RelicDef { classId = cls, level = 10, reward = RelicReward.ClassItem, unlockId = itemId, displayName = $"Relic: {itemName}", description = $"The {itemName} and its add-on can now roll in the {cls}'s web." });
        list.Add(new RelicDef { classId = cls, level = 15, reward = RelicReward.Palette, displayName = "Relic: Shrouded Palette", description = $"An alternate colour palette for the {cls}. Toggle it in the Reliquary." });
        list.Add(new RelicDef { classId = cls, level = 20, reward = RelicReward.ClassUltraCandle, unlockId = ultraId, displayName = $"Relic: {ultraName}", description = $"{ultraName}, an Ultra Rare candle, can now roll in the {cls}'s web." });
        list.Add(new RelicDef { classId = cls, level = 25, reward = RelicReward.Title, unlockId = title, displayName = $"Relic: \"{title}\"", description = $"The title \"{cls} {title}\" on the class select card. Completing this web unlocks Prestige." });
    }

    #endregion
}
