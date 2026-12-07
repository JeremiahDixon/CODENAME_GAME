using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools/CODENAME/Build Evolutions: sets up the slot/evolution content. Safe to re-run:
///  - melds the evolution icons from PixelItems sprites (base + corner overlay + gold outline) into
///    Assets/Powerups/Evolutions/Icons (always regenerated; the source art is never touched);
///  - sets the category of the original powerups (weapon vs passive);
///  - creates the new weapons, passives, evolutions and fallback rewards if they don't exist yet
///    (existing assets keep their tuned levels; only icons and recipe links are refreshed);
///  - rebuilds Resources/PowerupCatalog.
/// </summary>
public static class EvolutionBuilder
{
    const string ITEMS = "Assets/AssetPacks/PixelItems/Sprite/Item/";
    const string POWERUPS = "Assets/Powerups/ScriptableObjects/";
    const string EVOLUTIONS = "Assets/Powerups/Evolutions/ScriptableObjects/";
    const string ICONS = "Assets/Powerups/Evolutions/Icons/";
    const string CATALOG = "Assets/Resources/PowerupCatalog.asset";
    const int ICON_SIZE = 16;
    const int OVERLAY_SIZE = 10;
    static readonly Color32 Gold = new Color32(255, 204, 64, 255);
    static readonly Color32 OverlayEdge = new Color32(20, 14, 26, 255);

    [MenuItem("Tools/CODENAME/Build Evolutions")]
    public static void Build()
    {
        EnsureFolder(POWERUPS);
        EnsureFolder(EVOLUTIONS);
        EnsureFolder(ICONS);

        BuildIcons();
        AssetDatabase.Refresh();

        // ---- Original powerups: categories --------------------------------------------------------
        PowerupSO hammer = Load("HammerSpinSO"), storm = Load("StormScrollSO"), lantern = Load("SacredLanternSO"),
            meteor = Load("MeteorTomeSO"), thorn = Load("ThornMailSO"), iceBow = Load("IceBowSO");
        foreach (PowerupSO weapon in new[] { hammer, storm, lantern, meteor, thorn, iceBow }) SetCategory(weapon, PowerupCategory.Weapon);
        PowerupSO damageUp = Load("DamageUpSO"), dashUp = Load("DashUpSO"), doubleProjectile = Load("DoubleProjectileSO"),
            hourglass = Load("HourglassSO"), buckler = Load("IronBucklerSO"), lodestone = Load("LodestoneHorseshoeSO"),
            maxHealth = Load("MaxHealthSO"), rabbitsFoot = Load("RabbitsFootSO"), speedUp = Load("SpeedUpSO"), goblet = Load("BloodGobletSO");
        foreach (PowerupSO passive in new[] { damageUp, dashUp, doubleProjectile, hourglass, buckler, lodestone, maxHealth, rabbitsFoot, speedUp, goblet })
            SetCategory(passive, PowerupCategory.Passive);

        Sprite star = ItemSprite("Star2"), crystal = ItemSprite("Crystal1"), holyWater = ItemSprite("HolyWater"),
            blade = ItemSprite("Equip/Set/LightBlade3");

        // ---- New weapons --------------------------------------------------------------------------
        PowerupSO wand = Make(POWERUPS, "ArcaneWandSO", "Arcane Wand", PowerupCategory.Weapon, ItemSprite("Equip/Weapon/Wand4"),
            L("Fires a homing star-bolt at the nearest enemy.", W(PowerupEffectType.ArcaneWand, 1, 22, 7f, 1.4f, star)),
            L("Two bolts per volley.", W(PowerupEffectType.ArcaneWand, 2, 24, 7f, 1.3f, star)),
            L("Bolts hit harder and fire faster.", W(PowerupEffectType.ArcaneWand, 2, 32, 7.5f, 1.2f, star)),
            L("Three bolts per volley.", W(PowerupEffectType.ArcaneWand, 3, 36, 8f, 1.1f, star)),
            L("Four bolts, faster volleys.", W(PowerupEffectType.ArcaneWand, 4, 42, 8f, 1f, star)));

        PowerupSO holy = Make(POWERUPS, "HolyWaterSO", "Holy Water", PowerupCategory.Weapon, holyWater,
            L("Lob a flask that leaves a burning puddle of holy water.", W(PowerupEffectType.HolyWater, 1, 8, 0.9f, 4f, holyWater)),
            L("Two flasks per throw.", W(PowerupEffectType.HolyWater, 2, 9, 0.95f, 3.8f, holyWater)),
            L("Wider puddles that burn hotter.", W(PowerupEffectType.HolyWater, 2, 12, 1.1f, 3.6f, holyWater)),
            L("Three flasks per throw.", W(PowerupEffectType.HolyWater, 3, 14, 1.15f, 3.4f, holyWater)),
            L("Four flasks, thrown more often.", W(PowerupEffectType.HolyWater, 4, 17, 1.3f, 3f, holyWater)));

        PowerupSO frost = Make(POWERUPS, "FrostRuneSO", "Frost Rune", PowerupCategory.Weapon, IconSprite("FrostRune"),
            L("A nova of piercing ice shards bursts out around you; they can freeze.", W(PowerupEffectType.FrostRune, 6, 18, 3.5f, 2.6f, crystal)),
            L("More shards, more often.", W(PowerupEffectType.FrostRune, 8, 20, 3.8f, 2.4f, crystal)),
            L("Sharper shards fly farther.", W(PowerupEffectType.FrostRune, 10, 24, 4f, 2.2f, crystal)),
            L("More shards, more often.", W(PowerupEffectType.FrostRune, 12, 28, 4.3f, 2f, crystal)),
            L("A storm of fourteen shards.", W(PowerupEffectType.FrostRune, 14, 34, 4.6f, 1.8f, crystal)));

        PowerupSO phantom = Make(POWERUPS, "PhantomBladeSO", "Phantom Blade", PowerupCategory.Weapon, blade,
            L("A spectral sword darts out to slash nearby enemies.", W(PowerupEffectType.PhantomBlade, 1, 26, 5f, 0.9f, blade)),
            L("A second blade.", W(PowerupEffectType.PhantomBlade, 2, 28, 5f, 0.85f, blade)),
            L("Blades cut deeper and strike faster.", W(PowerupEffectType.PhantomBlade, 2, 36, 5.5f, 0.75f, blade)),
            L("A third blade.", W(PowerupEffectType.PhantomBlade, 3, 40, 5.5f, 0.7f, blade)),
            L("Four blades with longer reach.", W(PowerupEffectType.PhantomBlade, 4, 46, 6f, 0.6f, blade)));

        // ---- New passives -------------------------------------------------------------------------
        PowerupSO crystalBall = Make(POWERUPS, "CrystalBallSO", "Crystal Ball", PowerupCategory.Passive, ItemSprite("CrystalBall1"),
            Repeat(5, "Weapon areas are 10% larger.", S(StatType.Area, ModifierKind.PercentAdd, 0.1f)));
        PowerupSO vitalRoot = Make(POWERUPS, "VitalRootSO", "Vital Root", PowerupCategory.Passive, ItemSprite("Root1"),
            Repeat(5, "Regenerate 0.3 HP every second.", S(StatType.HealthRegen, ModifierKind.Flat, 0.3f)));
        PowerupSO medal = Make(POWERUPS, "ScholarsMedalSO", "Scholar's Medal", PowerupCategory.Passive, ItemSprite("Medal0"),
            Repeat(5, "Gain 10% more experience.", S(StatType.ExperienceMultiplier, ModifierKind.PercentAdd, 0.1f)));
        PowerupSO clover = Make(POWERUPS, "FourLeafCloverSO", "Four-Leaf Clover", PowerupCategory.Passive, ItemSprite("Clover"),
            Repeat(5, "+5% chance for any hit to crit for double damage.", S(StatType.CritChance, ModifierKind.Flat, 0.05f)));

        // ---- Fallback rewards ---------------------------------------------------------------------
        PowerupSO goldPouch = Make(POWERUPS, "GoldPouchSO", "Gold Pouch", PowerupCategory.Fallback, ItemSprite("CoinsGold3"),
            L("Take 25 gold.", new PowerupEffect { type = PowerupEffectType.GainGold, count = 25 }));
        PowerupSO draught = Make(POWERUPS, "HealingDraughtSO", "Healing Draught", PowerupCategory.Fallback, ItemSprite("Consume/Potion/PotionRed"),
            L("Heal 30% of your max HP.", new PowerupEffect { type = PowerupEffectType.HealPercent, amount = 0.3f }));

        // ---- Evolutions ---------------------------------------------------------------------------
        GameObject hammerPrefab = hammer != null && hammer.levels.Count > 0 && hammer.levels[0].effects.Count > 0 ? hammer.levels[0].effects[0].prefab : null;
        var evolutions = new List<PowerupSO>
        {
            Evolution("MagnetarHammersSO", "Magnetar Hammers", hammer, lodestone,
                L("Six huge hammers spin faster and drag enemies into the ring.",
                    new PowerupEffect { type = PowerupEffectType.Orbital, prefab = hammerPrefab, count = 6, damage = 110, radius = 2.2f },
                    E(EvolutionKind.MagnetarHammers))),
            Evolution("EternalTempestSO", "Eternal Tempest", storm, hourglass,
                L("Lightning strikes twice as often, forks into a second chain and leaves static fields.",
                    W(PowerupEffectType.ChainLightning, 7, 75, 4.5f, 1.5f, null), E(EvolutionKind.EternalTempest))),
            Evolution("SanguineLanternSO", "Sanguine Lantern", lantern, goblet,
                L("A wider blood-red aura. Enemies that die inside it heal you.",
                    new PowerupEffect { type = PowerupEffectType.Aura, damage = 34, radius = 3.2f, amount = 0.45f }, E(EvolutionKind.SanguineLantern))),
            Evolution("CataclysmCodexSO", "Cataclysm Codex", meteor, damageUp,
                L("Six bigger meteors per volley, and every impact leaves the ground burning.",
                    W(PowerupEffectType.MeteorStrike, 6, 140, 2f, 3.2f, null), E(EvolutionKind.CataclysmCodex))),
            Evolution("BrambleBastionSO", "Bramble Bastion", thorn, maxHealth,
                L("Thorn bursts add half your max HP as damage and erupt on their own every few seconds.",
                    new PowerupEffect { type = PowerupEffectType.Thorns, damage = 150, radius = 2.8f, amount = 8f }, E(EvolutionKind.BrambleBastion))),
            Evolution("GlacierVolleySO", "Glacier Volley", iceBow, doubleProjectile,
                L("+25% freeze chance. Enemies that die frozen shatter into a ring of ice shards.",
                    new PowerupEffect { type = PowerupEffectType.Evolve, evolution = EvolutionKind.GlacierVolley, count = 8, damage = 45, sprite = crystal })),
            Evolution("ArchmageScepterSO", "Archmage's Scepter", wand, medal,
                L("Five bolts per volley that burst in arcane blasts.",
                    W(PowerupEffectType.ArcaneWand, 5, 50, 9f, 0.9f, star), E(EvolutionKind.ArchmageScepter))),
            Evolution("FontOfRenewalSO", "Font of Renewal", holy, vitalRoot,
                L("Bigger, longer-lasting puddles (one always at your feet) that heal you while you stand in them.",
                    W(PowerupEffectType.HolyWater, 4, 20, 1.3f, 2.8f, holyWater), E(EvolutionKind.FontOfRenewal))),
            Evolution("BlizzardSigilSO", "Blizzard Sigil", frost, crystalBall,
                L("Every nova is followed by a second one; shards pierce five enemies and freeze far more often.",
                    W(PowerupEffectType.FrostRune, 16, 40, 5f, 1.7f, crystal), E(EvolutionKind.BlizzardSigil))),
            Evolution("FatesEdgeSO", "Fate's Edge", phantom, clover,
                L("Six golden blades, faster, with +50% chance to crit.",
                    W(PowerupEffectType.PhantomBlade, 6, 52, 6.5f, 0.5f, blade), E(EvolutionKind.FatesEdge))),

            Ascension("BerserkersReturnSO", "Berserker's Return", "Orc with shadows/OrcSO", dashUp,
                L("Thrown axes ricochet to 3 more enemies, and Axe Rush lasts twice as long.", E(EvolutionKind.BerserkersReturn))),
            Ascension("VanguardSO", "Vanguard", "Soldier with shadows/SoldierSO", buckler,
                L("Sword waves fire on the 2nd and 3rd swings, 50% bigger, and the Finisher briefly makes you invulnerable.", E(EvolutionKind.Vanguard))),
            Ascension("GrimHarvestSO", "Grim Harvest", "Reaper/ReaperSO", rabbitsFoot,
                L("Double soul chance; souls hit 50% harder and hunt from twice as far.", E(EvolutionKind.GrimHarvest))),
            Ascension("ClusterWorksSO", "Cluster Works", "Tinkerer/TinkererSO", doubleProjectile,
                L("Bombs burst into 3 bomblets, and turrets fire 50% faster.", E(EvolutionKind.ClusterWorks))),
        };

        // ---- Catalog ------------------------------------------------------------------------------
        var catalog = AssetDatabase.LoadAssetAtPath<PowerupCatalogSO>(CATALOG);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<PowerupCatalogSO>();
            AssetDatabase.CreateAsset(catalog, CATALOG);
        }
        // The originals stay in each scene's PowerupMenu list; the catalog adds the new ones everywhere.
        catalog.pool = new[] { wand, holy, frost, phantom, crystalBall, vitalRoot, medal, clover };
        catalog.evolutions = evolutions.FindAll(e => e != null).ToArray();
        catalog.fallbacks = new[] { goldPouch, draught };
        EditorUtility.SetDirty(catalog);

        AssetDatabase.SaveAssets();
        Debug.Log($"EvolutionBuilder: {catalog.pool.Length} new powerups, {catalog.evolutions.Length} evolutions, {catalog.fallbacks.Length} fallbacks.");
    }

    #region Assets

    static PowerupSO Load(string name)
    {
        var so = AssetDatabase.LoadAssetAtPath<PowerupSO>(POWERUPS + name + ".asset");
        if (so == null) Debug.LogWarning("EvolutionBuilder: missing " + name);
        return so;
    }

    static void SetCategory(PowerupSO so, PowerupCategory category)
    {
        if (so == null || so.category == category) return;
        so.category = category;
        EditorUtility.SetDirty(so);
    }

    /// <summary>Creates the asset if missing; an existing one keeps its levels (it may have been tuned).</summary>
    static PowerupSO Make(string folder, string file, string displayName, PowerupCategory category, Sprite sprite, params PowerupLevel[] levels)
    {
        string path = folder + file + ".asset";
        var so = AssetDatabase.LoadAssetAtPath<PowerupSO>(path);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<PowerupSO>();
            so.powerupName = displayName;
            so.levels = new List<PowerupLevel>(levels);
            AssetDatabase.CreateAsset(so, path);
        }
        so.category = category;
        if (sprite != null) so.sprite = sprite;
        EditorUtility.SetDirty(so);
        return so;
    }

    static PowerupSO Evolution(string file, string displayName, PowerupSO weapon, PowerupSO passive, PowerupLevel level)
    {
        if (weapon == null || passive == null) return null;
        PowerupSO so = Make(EVOLUTIONS, file, displayName, PowerupCategory.Evolution, IconSprite(file.Replace("SO", "")), level);
        so.evolvesFrom = weapon;
        so.requires = passive;
        so.requiresMaxedPassive = false;
        // Class-only weapons (Ice Bow) make class-only evolutions.
        so.classSpecific = weapon.classSpecific;
        so.usableClasses = weapon.usableClasses;
        return so;
    }

    static PowerupSO Ascension(string file, string displayName, string classAsset, PowerupSO passive, PowerupLevel level)
    {
        var playerClass = AssetDatabase.LoadAssetAtPath<ClassSO>("Assets/Player/Classes/" + classAsset + ".asset");
        if (playerClass == null || passive == null)
        {
            Debug.LogWarning("EvolutionBuilder: can't build " + displayName);
            return null;
        }
        PowerupSO so = Make(EVOLUTIONS, file, displayName, PowerupCategory.Evolution, IconSprite(file.Replace("SO", "")), level);
        so.evolvesFrom = null;
        so.requires = passive;
        so.requiresMaxedPassive = true;
        so.classSpecific = true;
        so.usableClasses = new[] { playerClass };
        return so;
    }

    static PowerupLevel L(string description, params PowerupEffect[] effects) =>
        new PowerupLevel { description = description, effects = new List<PowerupEffect>(effects) };

    static PowerupLevel[] Repeat(int count, string description, PowerupEffect effect)
    {
        var levels = new PowerupLevel[count];
        for (int i = 0; i < count; i++)
            levels[i] = L(description, new PowerupEffect { type = effect.type, stat = effect.stat, modifierKind = effect.modifierKind, amount = effect.amount });
        return levels;
    }

    static PowerupEffect S(StatType stat, ModifierKind kind, float amount) =>
        new PowerupEffect { type = PowerupEffectType.StatModifier, stat = stat, modifierKind = kind, amount = amount };

    /// <summary>A weapon effect: count, damage, radius/range, amount = seconds between attacks.</summary>
    static PowerupEffect W(PowerupEffectType type, int count, int damage, float radius, float seconds, Sprite sprite) =>
        new PowerupEffect { type = type, count = count, damage = damage, radius = radius, amount = seconds, sprite = sprite };

    static PowerupEffect E(EvolutionKind kind) => new PowerupEffect { type = PowerupEffectType.Evolve, evolution = kind };

    static Sprite ItemSprite(string relative)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ITEMS + relative + ".png");
        if (sprite == null) Debug.LogWarning("EvolutionBuilder: missing sprite " + relative);
        return sprite;
    }

    static Sprite IconSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(ICONS + name + ".png");

    #endregion

    #region Icons

    struct Meld
    {
        public string name, baseArt, overlay;
        public float hueShift, hueMin, hueMax;
        public bool outline;
    }

    /// <param name="hueShift">Hue turn (0..1) applied to saturated pixels whose hue is within [hueMin, hueMax].</param>
    static Meld M(string name, string baseArt, string overlay = null, float hueShift = 0f, bool outline = true,
        float hueMin = 0f, float hueMax = 1f) =>
        new Meld { name = name, baseArt = baseArt, overlay = overlay, hueShift = hueShift, outline = outline, hueMin = hueMin, hueMax = hueMax };

    static readonly Meld[] Melds =
    {
        // Base weapon icon: an ember rune turned to ice.
        M("FrostRune", "RuneStone/RuneStone0", null, 0.5f, outline: false, hueMin: 0f, hueMax: 0.17f), // only the glowing glyph

        M("MagnetarHammers", "Hammer", "Horseshoe"),
        M("EternalTempest", "ScrollLightning", "Hourglass"),
        M("SanguineLantern", "Equip/Light/LargeLanternRed"),
        M("CataclysmCodex", "Book/Book3", "ScrollFire"),
        M("BrambleBastion", "Equip/Set/PoisonChest", "Heart"),
        M("GlacierVolley", "Equip/Set/IcyBow", "CrystalLarge1"),
        M("ArchmageScepter", "Equip/Weapon/Wand6", "Medal0"),
        M("FontOfRenewal", "HolyWater", "Root1"),
        M("BlizzardSigil", "@FrostRune", "CrystalBall1"),
        M("FatesEdge", "Equip/Set/LightBlade3", "Clover", -0.45f, hueMin: 0.45f, hueMax: 0.8f),
        M("BerserkersReturn", "Equip/Set/VolcanicAxe"),
        M("Vanguard", "Equip/Set/CrusaderBlade5", "Equip/Set/CrusaderShield"),
        M("GrimHarvest", "Equip/Weapon/Scythe", "Skull"),
        M("ClusterWorks", "Bomb", "Grenade2"),
    };

    static void BuildIcons()
    {
        var made = new Dictionary<string, Color32[]>();
        foreach (Meld meld in Melds)
        {
            Color32[] pixels = meld.baseArt.StartsWith("@") ? (Color32[])made[meld.baseArt.Substring(1)].Clone() : ReadArt(meld.baseArt);
            if (pixels == null) continue;
            if (meld.hueShift != 0f) HueShift(pixels, meld.hueShift, meld.hueMin, meld.hueMax);
            if (meld.overlay != null)
            {
                Color32[] overlay = ReadArt(meld.overlay);
                if (overlay != null) Overlay(pixels, overlay);
            }
            if (meld.outline) Outline(pixels, Gold);
            made[meld.name] = pixels;
            WriteIcon(meld.name, pixels);
        }
    }

    static Color32[] ReadArt(string relative)
    {
        string path = ITEMS + relative + ".png";
        if (!File.Exists(path))
        {
            Debug.LogWarning("EvolutionBuilder: missing art " + path);
            return null;
        }
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(path));
        if (texture.width != ICON_SIZE || texture.height != ICON_SIZE)
        {
            Debug.LogWarning($"EvolutionBuilder: {relative} is {texture.width}x{texture.height}, expected 16x16");
            Object.DestroyImmediate(texture);
            return null;
        }
        Color32[] pixels = texture.GetPixels32();
        Object.DestroyImmediate(texture);
        return pixels;
    }

    static void HueShift(Color32[] pixels, float shift, float hueMin, float hueMax)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a == 0) continue;
            Color.RGBToHSV(pixels[i], out float h, out float s, out float v);
            if (s < 0.25f || h < hueMin || h > hueMax) continue;
            Color shifted = Color.HSVToRGB(Mathf.Repeat(h + shift, 1f), s, v);
            pixels[i] = new Color32((byte)(shifted.r * 255f), (byte)(shifted.g * 255f), (byte)(shifted.b * 255f), pixels[i].a);
        }
    }

    /// <summary>Shrinks <paramref name="overlay"/> to 10px and stamps it in the bottom-right corner with a dark edge.</summary>
    static void Overlay(Color32[] pixels, Color32[] overlay)
    {
        var small = new Color32[OVERLAY_SIZE * OVERLAY_SIZE];
        for (int y = 0; y < OVERLAY_SIZE; y++)
            for (int x = 0; x < OVERLAY_SIZE; x++)
            {
                int sx = Mathf.Min(ICON_SIZE - 1, Mathf.FloorToInt((x + 0.5f) * ICON_SIZE / OVERLAY_SIZE));
                int sy = Mathf.Min(ICON_SIZE - 1, Mathf.FloorToInt((y + 0.5f) * ICON_SIZE / OVERLAY_SIZE));
                small[y * OVERLAY_SIZE + x] = overlay[sy * ICON_SIZE + sx];
            }

        int ox = ICON_SIZE - OVERLAY_SIZE, oy = 0; // texture rows start at the bottom
        // Dark edge first so the overlay reads against the base art.
        for (int y = 0; y < OVERLAY_SIZE; y++)
            for (int x = 0; x < OVERLAY_SIZE; x++)
            {
                if (small[y * OVERLAY_SIZE + x].a < 128) continue;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int px = ox + x + dx, py = oy + y + dy;
                        if (px < 0 || py < 0 || px >= ICON_SIZE || py >= ICON_SIZE) continue;
                        pixels[py * ICON_SIZE + px] = OverlayEdge;
                    }
            }
        for (int y = 0; y < OVERLAY_SIZE; y++)
            for (int x = 0; x < OVERLAY_SIZE; x++)
            {
                Color32 c = small[y * OVERLAY_SIZE + x];
                if (c.a >= 128) pixels[(oy + y) * ICON_SIZE + ox + x] = new Color32(c.r, c.g, c.b, 255);
            }
    }

    /// <summary>
    /// Colours the empty pixels just outside the art's silhouette (4-neighbour) in <paramref name="color"/>.
    /// Gaps enclosed by the art stay empty: only space reachable from the icon's edge counts as outside.
    /// </summary>
    static void Outline(Color32[] pixels, Color32 color)
    {
        var copy = (Color32[])pixels.Clone();
        var outside = new bool[copy.Length];
        var queue = new Queue<int>();
        for (int i = 0; i < ICON_SIZE; i++)
        {
            foreach (int edge in new[] { i, (ICON_SIZE - 1) * ICON_SIZE + i, i * ICON_SIZE, i * ICON_SIZE + ICON_SIZE - 1 })
                if (copy[edge].a == 0 && !outside[edge]) { outside[edge] = true; queue.Enqueue(edge); }
        }
        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            int x = index % ICON_SIZE, y = index / ICON_SIZE;
            foreach (int next in new[] { x > 0 ? index - 1 : -1, x < ICON_SIZE - 1 ? index + 1 : -1, y > 0 ? index - ICON_SIZE : -1, y < ICON_SIZE - 1 ? index + ICON_SIZE : -1 })
                if (next >= 0 && copy[next].a == 0 && !outside[next]) { outside[next] = true; queue.Enqueue(next); }
        }

        for (int y = 0; y < ICON_SIZE; y++)
            for (int x = 0; x < ICON_SIZE; x++)
            {
                if (!outside[y * ICON_SIZE + x]) continue;
                bool touches = (x > 0 && copy[y * ICON_SIZE + x - 1].a > 0) || (x < ICON_SIZE - 1 && copy[y * ICON_SIZE + x + 1].a > 0)
                               || (y > 0 && copy[(y - 1) * ICON_SIZE + x].a > 0) || (y < ICON_SIZE - 1 && copy[(y + 1) * ICON_SIZE + x].a > 0);
                if (touches) pixels[y * ICON_SIZE + x] = color;
            }
    }

    static void WriteIcon(string name, Color32[] pixels)
    {
        var texture = new Texture2D(ICON_SIZE, ICON_SIZE, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply();
        string path = ICONS + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    #endregion

    static void EnsureFolder(string path)
    {
        string trimmed = path.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(trimmed)) return;
        string parent = Path.GetDirectoryName(trimmed).Replace('\\', '/');
        EnsureFolder(parent + "/");
        AssetDatabase.CreateFolder(parent, Path.GetFileName(trimmed));
    }
}
