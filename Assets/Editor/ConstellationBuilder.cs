using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the constellation skill tree: writes Resources/Constellation.asset (layout, costs, effects)
/// and adds the Constellation button + screen to the MainMenu scene.
/// Re-running regenerates the asset's stars (overwriting inspector tweaks to them); scene objects are only created if missing.
/// </summary>
public static class ConstellationBuilder
{
    const string ASSET_PATH = "Assets/Resources/Constellation.asset";
    const string MAIN_MENU_PATH = "Assets/Scenes/MainMenu/MainMenu.unity";
    const string ICONS = "Assets/AssetPacks/PixelItems/Sprite/Item/";
    const string POWERUPS = "Assets/Powerups/ScriptableObjects/";

    // Layout: each branch is drawn in local (forward, side) units, then rotated to its angle.
    const float UNIT = 115f;

    // Costs by ring (distance from the core).
    const int RING1 = 40, RING2 = 90, RING3 = 180, RING4 = 300;
    const int NOTABLE_NEAR = 350, NOTABLE_FAR = 600, BRIDGE = 600, KEYSTONE = 1200;
    const int ARM_NOTABLE = 900; // ends of the diagonal arms: run-shaping effects (revive, reroll, extra choice...)
    const int SLOT_STAR = 1500;  // Bottomless Pack, past Tactician: extra weapon + passive slot

    [MenuItem("Tools/CODENAME/Build Constellation")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Stop play mode before building the constellation.");
            return;
        }

        // Open the scene first: opening a scene unloads unused assets, which would null out references loaded earlier.
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != MAIN_MENU_PATH)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(MAIN_MENU_PATH, OpenSceneMode.Single);
        }

        ConstellationSO tree = BuildAsset();
        BuildScene(tree);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Constellation built: {tree.nodes.Count} stars.");
    }

    #region Asset

    static ConstellationSO BuildAsset()
    {
        var tree = AssetDatabase.LoadAssetAtPath<ConstellationSO>(ASSET_PATH);
        if (tree == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ASSET_PATH));
            tree = ScriptableObject.CreateInstance<ConstellationSO>();
            AssetDatabase.CreateAsset(tree, ASSET_PATH);
        }

        tree.goldIcon = Icon("CoinsGold2");
        tree.branches = new List<ConstellationSO.Branch>
        {
            NewBranch("fortune", "Fortune", new Color(1f, 0.8f, 0.3f), 0f),
            NewBranch("tempest", "Tempest", new Color(0.4f, 0.85f, 1f), 90f),
            NewBranch("ember", "Ember", new Color(1f, 0.42f, 0.25f), 180f),
            NewBranch("bastion", "Bastion", new Color(0.55f, 0.95f, 0.5f), 270f),
            ClassBranchStyle("Soldier", new Color(0.72f, 0.8f, 1f)),
            ClassBranchStyle("Orc", new Color(0.9f, 0.62f, 0.35f)),
            ClassBranchStyle("Reaper", new Color(0.75f, 0.52f, 1f)),
            ClassBranchStyle("Tinkerer", new Color(0.35f, 0.95f, 0.8f)),
        };

        var nodes = new List<StarNode>();
        nodes.Add(new StarNode
        {
            id = "core", displayName = "Wellspring", kind = StarKind.Core, branch = "",
            icon = Icon("Star4"), position = Vector2.zero, cost = 0,
            flavor = "Every journey across the night sky begins here.",
        });

        nodes.AddRange(Ember());
        nodes.AddRange(Bastion());
        nodes.AddRange(Tempest());
        nodes.AddRange(Fortune());
        nodes.AddRange(Bridges());
        nodes.AddRange(Arms());
        nodes.AddRange(ClassBranches());

        tree.nodes = nodes;
        EditorUtility.SetDirty(tree);
        AssetDatabase.SaveAssets();
        return tree;
    }

    static ConstellationSO.Branch NewBranch(string id, string name, Color color, float angle) => new ConstellationSO.Branch
    {
        id = id, displayName = name, color = color, labelPosition = Place(angle, 14.1f, 0f),
    };

    static ConstellationSO.Branch ClassBranchStyle(string className, Color color) => new ConstellationSO.Branch
    {
        id = ClassBranchId(className), displayName = className, color = color, showTitle = false,
    };

    static string ClassBranchId(string className) => "class_" + className.ToLowerInvariant();

    #region Class branches

    // Costs along a class spoke.
    const int CLASS_GATE = 100, CLASS_SECOND = 160, CLASS_SIGNATURE = 450, CLASS_SIDE = 300, MASTERY = 1500;

    /// <summary>
    /// One short spoke per class in the inner diagonals (core to just short of the bridges).
    /// Class stars only apply when playing that class and need the class unlocked to light.
    ///   core - gate - second - signature &lt; sideA &gt; mastery
    ///                                   &lt; sideB &gt;
    /// </summary>
    static IEnumerable<StarNode> ClassBranches()
    {
        IEnumerable<StarNode> Spoke(string className, float angle, StarNode gate, StarNode second, StarNode signature,
            StarNode sideA, StarNode sideB, StarNode mastery, StarNode extra = null, float extraSide = 1f)
        {
            string prefix = "class_" + className.ToLowerInvariant();
            void At(StarNode node, float forward, float side, int cost, params string[] links)
            {
                node.id = $"{prefix}_{node.id}";
                node.branch = ClassBranchId(className);
                node.requiredClass = className;
                node.position = Place(angle, forward, side);
                node.cost = cost;
                node.links = links.ToList();
            }

            gate.kind = StarKind.Notable;
            mastery.kind = StarKind.Mastery;
            At(gate, 1.8f, 0f, CLASS_GATE, "core");
            At(second, 2.75f, 0f, CLASS_SECOND, gate.id);
            At(signature, 3.7f, 0f, CLASS_SIGNATURE, second.id);
            At(sideA, 4.2f, 0.75f, CLASS_SIDE, signature.id);
            At(sideB, 4.2f, -0.75f, CLASS_SIDE, signature.id);
            At(mastery, 4.85f, 0f, MASTERY, sideA.id, sideB.id);
            if (extra == null) return new[] { gate, second, signature, sideA, sideB, mastery };
            // Optional extra branch off the second star (Soldier/Orc combo cooldown).
            At(extra, 3.05f, extraSide, CLASS_SIDE, second.id);
            return new[] { gate, second, signature, sideA, sideB, mastery, extra };
        }

        // Soldier: sword combo and bow.
        foreach (var star in Spoke("Soldier", 225f,
            Notable("gate", "Soldier", "SoldierBlade", "Discipline wins more fights than strength.",
                Stat(StatType.MeleeDamageMultiplier, 0.06f)),
            Minor("second", "Long Reach", "SoldierHelm", Stat(StatType.MeleeRangeMultiplier, 0.10f)),
            StartingPowerup("signature", "Quartermaster", "IceBowSO", "Requisitioned, signed for, and very cold."),
            Minor("sideA", "Shield Wall", "SoldierShield", Flat(StatType.Armor, 0.03f)),
            Minor("sideB", "Fletcher", "ArrowHead", Stat(StatType.AttackSpeed, 0.06f)),
            Notable("mastery", "Veteran", "Medal0", "Every scar is a lesson. You have many.",
                Flat(StatType.ProjectileCount, 1f), Stat(StatType.MeleeDamageMultiplier, 0.10f)),
            Minor("drill", "Drill Master", "Drum", Stat(StatType.ClassAbilityCooldown, -0.20f, "Combo Cooldown")),
            extraSide: -1f))
            yield return star;

        // Orc: heavy melee and the axe-catch rush.
        foreach (var star in Spoke("Orc", 315f,
            Notable("gate", "Orc", "BrassAxe", "Hit it until it stops moving.",
                Stat(StatType.MeleeDamageMultiplier, 0.06f)),
            Minor("second", "Thick Hide", "Hide2", StarEffect.MaxHealth(10)),
            Notable("signature", "Bloodrush", "Horn1", "Catch the axe. Feel the blood rise.",
                Stat(StatType.ClassAbilityDuration, 0.75f, "Axe Rush Duration"),
                Stat(StatType.ClassAbilityDamage, 0.20f, "Damage during Axe Rush")),
            Minor("sideA", "Cleaver", "CheapAxe", Stat(StatType.MeleeRangeMultiplier, 0.12f)),
            Minor("sideB", "Heavy Arms", "Bone0", Flat(StatType.AttackStrength, 2f)),
            Notable("mastery", "Warchief", "Equip/Head/CrownDark0", "Where the axe lands, the horde follows.",
                Stat(StatType.ClassAbilityDamage, 0.30f, "Damage during Axe Rush"),
                Stat(StatType.ClassAbilityDuration, 0.50f, "Axe Rush Duration"),
                Stat(StatType.MeleeDamageMultiplier, 0.08f)),
            Minor("rhythm", "War Rhythm", "Horn2", Stat(StatType.ClassAbilityCooldown, -0.20f, "Combo Cooldown")),
            extraSide: 1f))
            yield return star;

        // Reaper: souls.
        foreach (var star in Spoke("Reaper", 135f,
            Notable("gate", "Reaper", "Equip/Weapon/Scythe", "Every harvest begins with a single cut.",
                Stat(StatType.ClassAbilityDamage, 0.10f, "Soul Damage")),
            Minor("second", "Harvest", "Skull5", Flat(StatType.ClassProcChance, 0.05f, "Soul Chance on Kill")),
            Notable("signature", "Soul Storm", "Equip/Light/LanternBlue", "Let them all out at once.",
                Flat(StatType.ClassAbilityCount, 2f, "Souls per Soul Storm")),
            Minor("sideA", "Restless", "Hourglass", Stat(StatType.ClassAbilityCooldown, -0.15f, "Soul Storm Cooldown")),
            Minor("sideB", "Wide Reaping", "Equip/Light/LargeLanternBlue", Stat(StatType.ClassAbilityArea, 0.25f, "Soul Burst Radius")),
            Notable("mastery", "Lord of Souls", "Equip/Head/CrownDark1", "The dead answer to you now.",
                Stat(StatType.ClassAbilityDamage, 0.25f, "Soul Damage"),
                Flat(StatType.ClassProcChance, 0.10f, "Soul Chance on Kill"),
                Flat(StatType.ClassAbilityCount, 2f, "Souls per Soul Storm"))))
            yield return star;

        // Tinkerer: turrets and bombs.
        foreach (var star in Spoke("Tinkerer", 45f,
            Notable("gate", "Tinkerer", "Bomb", "Measure twice, detonate once.",
                Stat(StatType.ClassAbilityDamage, 0.10f, "Turret Damage")),
            Minor("second", "Blast Powder", "Powder", Stat(StatType.ClassAbilityArea, 0.15f, "Bomb Blast Radius")),
            Notable("signature", "Spare Parts", "Hammer", "There's always room for one more.",
                Flat(StatType.ClassAbilityCount, 1f, "Turret out at once")),
            Minor("sideA", "Overclock", "Tube1", Stat(StatType.ClassAbilityDuration, 0.30f, "Turret Lifetime")),
            Minor("sideB", "Quick Deploy", "Equip/Hands/Gloves3", Stat(StatType.ClassAbilityCooldown, -0.15f, "Turret Cooldown")),
            Notable("mastery", "Arsenal", "Grenade1", "A workshop's worth of bad news.",
                Flat(StatType.ClassAbilityCount, 1f, "Turret out at once"),
                Stat(StatType.ClassAbilityDamage, 0.25f, "Turret Damage"),
                Stat(StatType.ClassAbilityArea, 0.15f, "Bomb Blast Radius"))))
            yield return star;
    }

    #endregion

    /// <summary>The content of one branch, filled into the shared branch shape by <see cref="Shape"/>.</summary>
    class BranchContent
    {
        public string id;
        public float angle;
        public StarNode trunk1, trunk2;     // ring 1
        public StarNode gate;               // first notable (starting powerup)
        public StarNode a1, a2, a3, aEnd;   // side path towards the next branch counter-clockwise
        public StarNode b1, b2, b3, bEnd;   // side path towards the previous branch
        public StarNode c1, c2, c3;         // where the side paths rejoin
        public StarNode keystoneA, keystoneB;
        public StarNode keystoneC;          // optional third keystone, drawn straight out from c3
    }

    // Shape (forward, side), in UNITs:
    //                           a1 - a2 - a3 - aEnd
    //                          /                   \
    // core - t1 - t2 - gate  <                       c1 - c2 - c3 < K1
    //                          \                   /                 K2
    //                           b1 - b2 - b3 - bEnd
    static IEnumerable<StarNode> Shape(BranchContent c)
    {
        void At(StarNode node, float forward, float side, int cost, params StarNode[] links)
        {
            node.id = $"{c.id}_{node.id}";
            node.branch = c.id;
            node.position = Place(c.angle, forward, side);
            node.cost = cost;
            node.links = links.Select(l => l.id).ToList();
        }

        // Order matters: a star's links must already have their final ids.
        At(c.trunk1, 1.3f, 0f, RING1);
        c.trunk1.links.Add("core");
        At(c.trunk2, 2.3f, 0f, RING1, c.trunk1);
        At(c.gate, 3.35f, 0f, NOTABLE_NEAR, c.trunk2);
        At(c.a1, 4.15f, 1.05f, RING2, c.gate);
        At(c.a2, 5.05f, 1.5f, RING2, c.a1);
        At(c.a3, 6.0f, 1.5f, RING3, c.a2);
        At(c.aEnd, 7.05f, 1.45f, NOTABLE_FAR, c.a3);
        At(c.b1, 4.15f, -1.05f, RING2, c.gate);
        At(c.b2, 5.05f, -1.5f, RING2, c.b1);
        At(c.b3, 6.0f, -1.5f, RING3, c.b2);
        At(c.bEnd, 7.05f, -1.45f, NOTABLE_FAR, c.b3);
        At(c.c1, 7.75f, 0f, RING3, c.aEnd, c.bEnd);
        At(c.c2, 8.75f, 0f, RING4, c.c1);
        At(c.c3, 9.75f, 0f, RING4, c.c2);
        var result = new List<StarNode> { c.trunk1, c.trunk2, c.gate, c.a1, c.a2, c.a3, c.aEnd, c.b1, c.b2, c.b3, c.bEnd, c.c1, c.c2, c.c3, c.keystoneA, c.keystoneB };
        if (c.keystoneC == null)
        {
            At(c.keystoneA, 10.85f, 0.85f, KEYSTONE, c.c3);
            At(c.keystoneB, 10.85f, -0.85f, KEYSTONE, c.c3);
        }
        else
        {
            // Fan of three: two to the sides, one straight ahead.
            At(c.keystoneA, 10.7f, 1.35f, KEYSTONE, c.c3);
            At(c.keystoneB, 10.7f, -1.35f, KEYSTONE, c.c3);
            At(c.keystoneC, 11.35f, 0f, KEYSTONE, c.c3);
            c.keystoneC.exclusiveGroup = c.id + "_keystone";
            result.Add(c.keystoneC);
        }
        c.keystoneA.exclusiveGroup = c.keystoneB.exclusiveGroup = c.id + "_keystone";
        return result;
    }

    static IEnumerable<StarNode> Ember() => Shape(new BranchContent
    {
        id = "ember", angle = 180f,
        trunk1 = Minor("t1", "Keen Edge", "BurningBlade", Stat(StatType.DamageMultiplier, 0.04f)),
        trunk2 = Minor("t2", "Quick Hands", "Equip/Hands/Gloves1", Stat(StatType.AttackSpeed, 0.04f)),
        gate = StartingPowerup("gate", "Kindled", "DamageUpSO", "The first spark is the hardest to strike."),
        // Towards Bastion: heavy hits.
        a1 = Minor("a1", "Heavy Blows", "GiantBlade", Flat(StatType.AttackStrength, 1f)),
        a2 = Minor("a2", "Keen Edge", "BurningBlade", Stat(StatType.DamageMultiplier, 0.04f)),
        a3 = Minor("a3", "Heavy Blows", "GiantBlade", Flat(StatType.AttackStrength, 1f)),
        aEnd = StartingPowerup("aEnd", "Meteoric", "MeteorTomeSO", "Call the sky down on them."),
        // Towards Tempest: fast attacks.
        b1 = Minor("b1", "Quick Hands", "Equip/Hands/Gloves1", Stat(StatType.AttackSpeed, 0.04f)),
        b2 = Minor("b2", "Quick Hands", "Equip/Hands/Gloves1", Stat(StatType.AttackSpeed, 0.04f)),
        b3 = Minor("b3", "Keen Edge", "BurningBlade", Stat(StatType.DamageMultiplier, 0.04f)),
        bEnd = StartingPowerup("bEnd", "Storm Caller", "StormScrollSO", "Lightning answers those who strike first."),
        c1 = Minor("c1", "Searing Edge", "MoltenBlade", Stat(StatType.DamageMultiplier, 0.05f)),
        c2 = Minor("c2", "Flurry", "Equip/Hands/Gauntlets", Stat(StatType.AttackSpeed, 0.05f)),
        c3 = Minor("c3", "Searing Edge", "MoltenBlade", Stat(StatType.DamageMultiplier, 0.06f)),
        keystoneA = Keystone("ka", "Glass Cannon", "RuneStone/RuneStone4", "Hit harder than anything alive. Break just as easily.",
            Mult(StatType.DamageMultiplier, 0.30f), StarEffect.MaxHealthPercent(-0.25f)),
        keystoneB = Keystone("kb", "Frenzy", "RuneStone/RuneStone9", "Never stop swinging. Never stop running.",
            Mult(StatType.AttackSpeed, 0.25f), Stat(StatType.DashCooldown, 0.5f)),
    });

    static IEnumerable<StarNode> Bastion() => Shape(new BranchContent
    {
        id = "bastion", angle = 270f,
        trunk1 = Minor("t1", "Vigor", "Heart", StarEffect.MaxHealth(5)),
        trunk2 = Minor("t2", "Iron Skin", "Equip/Shield/Shield3", Flat(StatType.Armor, 0.02f)),
        gate = StartingPowerup("gate", "Buckled", "IronBucklerSO", "A good shield is a promise kept."),
        // Towards Fortune: raw toughness.
        a1 = Minor("a1", "Vigor", "Heart", StarEffect.MaxHealth(5)),
        a2 = Minor("a2", "Iron Skin", "Equip/Shield/Shield3", Flat(StatType.Armor, 0.02f)),
        a3 = Minor("a3", "Vigor", "Heart", StarEffect.MaxHealth(8)),
        aEnd = StartingPowerup("aEnd", "Thornskin", "ThornMailSO", "Let them learn what touching you costs."),
        // Towards Ember: sustain.
        b1 = Minor("b1", "Bloodthirst", "Goblet3", Flat(StatType.LifestealChance, 0.01f)),
        b2 = Minor("b2", "Vigor", "Heart", StarEffect.MaxHealth(5)),
        b3 = Minor("b3", "Bloodthirst", "Goblet3", Flat(StatType.LifestealChance, 0.01f)),
        bEnd = StartingPowerup("bEnd", "Bloodbound", "BloodGobletSO", "Drink deep from every fallen foe."),
        c1 = Minor("c1", "Iron Skin", "Equip/Shield/Shield3", Flat(StatType.Armor, 0.02f)),
        c2 = Minor("c2", "Stout Heart", "Heart", StarEffect.MaxHealth(10)),
        c3 = Minor("c3", "Fortitude", "Consume/Potion/LargePotionRed", StarEffect.MaxHealthPercent(0.05f)),
        keystoneA = Keystone("ka", "Juggernaut", "RuneStone/RuneStone14", "Slow to start, impossible to stop.",
            StarEffect.MaxHealthPercent(0.40f), Mult(StatType.MoveSpeed, -0.15f)),
        keystoneB = Keystone("kb", "Bulwark", "RuneStone/RuneStone19", "Become the wall. Let the wall do the killing.",
            Flat(StatType.Armor, 0.12f), Mult(StatType.DamageMultiplier, -0.15f)),
        keystoneC = WithStartingPowerup(Keystone("kc", "Spite", "RuneStone/RuneStone2", "Every scratch they give you, they get back tenfold.",
            Flat(StatType.Armor, 0.06f), Flat(StatType.ThornsArmorBonus, 3f), Mult(StatType.MoveSpeed, -0.10f)), "ThornMailSO"),
    });

    static IEnumerable<StarNode> Tempest() => Shape(new BranchContent
    {
        id = "tempest", angle = 90f,
        trunk1 = Minor("t1", "Swift Step", "Equip/Feet/BootsA0", Stat(StatType.MoveSpeed, 0.03f)),
        trunk2 = Minor("t2", "Quick Recovery", "Feather", Stat(StatType.DashCooldown, -0.05f)),
        gate = StartingPowerup("gate", "Light Feet", "SpeedUpSO", "The wind was never in a hurry. You are."),
        // Towards Ember: running fights.
        a1 = Minor("a1", "Swift Step", "Equip/Feet/BootsA0", Stat(StatType.MoveSpeed, 0.03f)),
        a2 = Minor("a2", "Quick Hands", "Equip/Hands/Gloves1", Stat(StatType.AttackSpeed, 0.03f)),
        a3 = Minor("a3", "Swift Step", "Equip/Feet/BootsA0", Stat(StatType.MoveSpeed, 0.03f)),
        aEnd = StartingPowerup("aEnd", "Stillness", "HourglassSO", "Between two heartbeats, the world can wait."),
        // Towards Fortune: dashing.
        b1 = Minor("b1", "Quick Recovery", "Feather", Stat(StatType.DashCooldown, -0.05f)),
        b2 = Minor("b2", "Long Stride", "Wing0", Stat(StatType.DashLength, 0.05f)),
        b3 = Minor("b3", "Quick Recovery", "Feather", Stat(StatType.DashCooldown, -0.05f)),
        bEnd = StartingPowerup("bEnd", "Fleetfoot", "DashUpSO", "Be somewhere else when the blow lands."),
        c1 = Minor("c1", "Gale Step", "Equip/Feet/BootsC1", Stat(StatType.MoveSpeed, 0.04f)),
        c2 = Minor("c2", "Long Stride", "Wing1", Stat(StatType.DashLength, 0.08f)),
        c3 = Minor("c3", "Gale Step", "Equip/Feet/BootsC1", Stat(StatType.MoveSpeed, 0.04f)),
        keystoneA = Keystone("ka", "Overdrive", "RuneStone/RuneStone24", "Faster in every way, including how fast you fall.",
            Mult(StatType.MoveSpeed, 0.20f), Mult(StatType.AttackSpeed, 0.20f), Stat(StatType.DamageTakenMultiplier, 0.15f)),
        keystoneB = Keystone("kb", "Phantom", "RuneStone/RuneStone29", "Here, then gone, then here again.",
            Stat(StatType.DashCooldown, -0.35f), Stat(StatType.DashLength, 0.25f), StarEffect.MaxHealthPercent(-0.15f)),
        keystoneC = Keystone("kc", "Windwalker", "RuneStone/RuneStone7", "Don't dodge through them. Cut through them.",
            Flat(StatType.DashDamage, 1.5f), Stat(StatType.DashCooldown, -0.10f), Mult(StatType.AttackSpeed, -0.10f)),
    });

    static IEnumerable<StarNode> Fortune() => Shape(new BranchContent
    {
        id = "fortune", angle = 0f,
        trunk1 = Minor("t1", "Pull", "Horseshoe", Stat(StatType.PickupRadiusMultiplier, 0.10f)),
        trunk2 = Minor("t2", "Fortune's Favor", "Clover", Stat(StatType.LootChanceMultiplier, 0.05f)),
        gate = StartingPowerup("gate", "Magnetized", "LodestoneHorseshoeSO", "What's yours finds its way to you."),
        // Towards Tempest: reach.
        a1 = Minor("a1", "Pull", "Horseshoe", Stat(StatType.PickupRadiusMultiplier, 0.10f)),
        a2 = Minor("a2", "Fortune's Favor", "Clover", Stat(StatType.LootChanceMultiplier, 0.05f)),
        a3 = Minor("a3", "Pull", "Horseshoe", Stat(StatType.PickupRadiusMultiplier, 0.10f)),
        aEnd = StartingPowerup("aEnd", "Lucky Charm", "RabbitsFootSO", "Not so lucky for the rabbit."),
        // Towards Bastion: plunder.
        b1 = Minor("b1", "Fortune's Favor", "Clover", Stat(StatType.LootChanceMultiplier, 0.05f)),
        b2 = Minor("b2", "Vigor", "Heart", StarEffect.MaxHealth(5)),
        b3 = Minor("b3", "Fortune's Favor", "Clover", Stat(StatType.LootChanceMultiplier, 0.05f)),
        bEnd = StartingPowerup("bEnd", "Hale", "MaxHealthSO", "Wealth means nothing to the dead."),
        c1 = Minor("c1", "Golden Touch", "CoinsGold3", Stat(StatType.LootChanceMultiplier, 0.06f)),
        c2 = Minor("c2", "Long Reach", "Compass", Stat(StatType.PickupRadiusMultiplier, 0.15f)),
        c3 = Minor("c3", "Golden Touch", "CoinsGold3", Stat(StatType.LootChanceMultiplier, 0.06f)),
        keystoneA = Keystone("ka", "Treasure Hunter", "RuneStone/RuneStone34", "Every fight is a chance to get paid.",
            Stat(StatType.LootChanceMultiplier, 0.50f), Mult(StatType.DamageMultiplier, -0.10f)),
        keystoneB = Keystone("kb", "Lodestar", "RuneStone/RuneStone39", "All things fall toward you. Including trouble.",
            Stat(StatType.PickupRadiusMultiplier, 1.0f), Stat(StatType.LootChanceMultiplier, 0.20f), StarEffect.MaxHealthPercent(-0.20f)),
        keystoneC = Keystone("kc", "Midas", "RuneStone/RuneStone12", "Everything you touch turns to gold. So do they, eventually.",
            Stat(StatType.GoldGainMultiplier, 0.50f), Stat(StatType.EnemyHealthMultiplier, 0.15f)),
    });

    /// <summary>Bridges join each branch's third side star to its neighbour's, so hybrids can cross over.</summary>
    static IEnumerable<StarNode> Bridges()
    {
        StarNode Bridge(string id, string name, string icon, string branch, float angle, string linkA, string linkB, string flavor, params StarEffect[] effects)
        {
            var node = new StarNode
            {
                id = "bridge_" + id, displayName = name, kind = StarKind.Bridge, branch = branch,
                icon = Icon(icon), position = Place(angle, 6.5f, 0f), cost = BRIDGE, flavor = flavor,
                links = new List<string> { linkA, linkB }, effects = effects.ToList(),
            };
            return node;
        }

        yield return Bridge("windfall", "Windfall", "Star1", "fortune", 45f, "fortune_a3", "tempest_b3",
            "Fortune favours the fast.",
            Stat(StatType.MoveSpeed, 0.04f), Stat(StatType.PickupRadiusMultiplier, 0.15f));
        yield return Bridge("skirmisher", "Skirmisher", "Star2", "ember", 135f, "tempest_a3", "ember_b3",
            "Strike, step, strike again.",
            Stat(StatType.AttackSpeed, 0.06f), Stat(StatType.MoveSpeed, 0.04f));
        yield return Bridge("bloodlust", "Bloodlust", "Star3", "ember", 225f, "ember_a3", "bastion_b3",
            "Every wound you deal closes one of yours.",
            Flat(StatType.LifestealChance, 0.02f), Stat(StatType.DamageMultiplier, 0.05f));
        yield return Bridge("scavenger", "Scavenger", "Star0", "bastion", 315f, "bastion_a3", "fortune_b3",
            "Survive long enough and the battlefield provides.",
            Stat(StatType.PickupRadiusMultiplier, 0.20f), StarEffect.MaxHealth(10));
    }

    /// <summary>
    /// Arms run outward from each bridge into the empty diagonals. They hold the run-shaping stars:
    /// gold/XP gain, banish, and notables for free level-ups, rerolls, a revive and an extra choice
    /// (plus Bottomless Pack past Tactician for extra powerup slots).
    /// </summary>
    static IEnumerable<StarNode> Arms()
    {
        IEnumerable<StarNode> Arm(string id, string bridgeId, string branch, float angle, StarNode first, StarNode second, StarNode end)
        {
            void At(StarNode node, float distance, int cost, string link)
            {
                node.id = $"arm_{id}_{node.id}";
                node.branch = branch;
                node.position = Place(angle, distance, 0f);
                node.cost = cost;
                node.links = new List<string> { link };
            }

            At(first, 7.7f, RING3, "bridge_" + bridgeId);
            At(second, 8.85f, RING4, first.id);
            At(end, 10.1f, ARM_NOTABLE, second.id);
            return new[] { first, second, end };
        }

        foreach (var star in Arm("insight", "windfall", "fortune", 45f,
            Minor("s1", "Insight", "CrystalMedium2", Stat(StatType.ExperienceMultiplier, 0.05f)),
            Minor("s2", "Insight", "CrystalMedium2", Stat(StatType.ExperienceMultiplier, 0.05f)),
            Notable("end", "Prodigy", "Book/Book5", "Some are born ahead. You simply started earlier.",
                Flat(StatType.StartingLevelUps, 2f))))
            yield return star;

        foreach (var star in Arm("tactician", "skirmisher", "ember", 135f,
            Minor("s1", "Quick Hands", "Equip/Hands/Gloves1", Stat(StatType.AttackSpeed, 0.04f)),
            Minor("s2", "Cull", "Skull3", Flat(StatType.Banishes, 1f)),
            Notable("end", "Tactician", "CrystalBall0", "A wider view of the board.",
                Flat(StatType.PowerupChoices, 1f))))
            yield return star;

        // One step past Tactician: room for a 5th weapon and a 5th passive.
        StarNode pack = Notable("arm_tactician_pack", "Bottomless Pack", "Backpack", "There's always room for one more.",
            Flat(StatType.WeaponSlots, 1f), Flat(StatType.PassiveSlots, 1f));
        pack.branch = "ember";
        pack.position = Place(135f, 11.4f, 0f);
        pack.cost = SLOT_STAR;
        pack.links = new List<string> { "arm_tactician_end" };
        yield return pack;

        foreach (var star in Arm("laststand", "bloodlust", "bastion", 225f,
            Minor("s1", "Stout Heart", "Heart", StarEffect.MaxHealth(10)),
            Minor("s2", "Bloodthirst", "Goblet3", Flat(StatType.LifestealChance, 0.01f)),
            Notable("end", "Second Wind", "Ankh", "Not today.",
                Flat(StatType.Revives, 1f))))
            yield return star;

        foreach (var star in Arm("plunder", "scavenger", "fortune", 315f,
            Minor("s1", "Plunder", "NuggetGold", Stat(StatType.GoldGainMultiplier, 0.05f)),
            Minor("s2", "Plunder", "NuggetGold", Stat(StatType.GoldGainMultiplier, 0.05f)),
            Notable("end", "Second Look", "Die", "Fate is just a first draft.",
                Flat(StatType.Rerolls, 2f))))
            yield return star;
    }

    static StarNode Notable(string id, string name, string icon, string flavor, params StarEffect[] effects) => new StarNode
    {
        id = id, displayName = name, kind = StarKind.Notable, icon = Icon(icon), flavor = flavor, effects = effects.ToList(),
    };

    static StarNode WithStartingPowerup(StarNode node, string powerupAsset)
    {
        node.startingPowerup = AssetDatabase.LoadAssetAtPath<PowerupSO>(POWERUPS + powerupAsset + ".asset");
        if (node.startingPowerup == null) Debug.LogError($"Constellation: no powerup at {POWERUPS}{powerupAsset}.asset");
        return node;
    }

    static StarNode Minor(string id, string name, string icon, params StarEffect[] effects) => new StarNode
    {
        id = id, displayName = name, kind = StarKind.Minor, icon = Icon(icon), effects = effects.ToList(),
    };

    static StarNode Keystone(string id, string name, string icon, string flavor, params StarEffect[] effects) => new StarNode
    {
        id = id, displayName = name, kind = StarKind.Keystone, icon = Icon(icon), flavor = flavor, effects = effects.ToList(),
    };

    static StarNode StartingPowerup(string id, string name, string powerupAsset, string flavor)
    {
        var powerup = AssetDatabase.LoadAssetAtPath<PowerupSO>(POWERUPS + powerupAsset + ".asset");
        if (powerup == null) Debug.LogError($"Constellation: no powerup at {POWERUPS}{powerupAsset}.asset");
        return new StarNode
        {
            id = id, displayName = name, kind = StarKind.Notable, flavor = flavor,
            icon = powerup != null ? powerup.sprite : null, startingPowerup = powerup,
        };
    }

    static StarEffect Stat(StatType stat, float amount, string label = null) => StarEffect.Stat(stat, ModifierKind.PercentAdd, amount, label);
    static StarEffect Flat(StatType stat, float amount, string label = null) => StarEffect.Stat(stat, ModifierKind.Flat, amount, label);
    static StarEffect Mult(StatType stat, float amount) => StarEffect.Stat(stat, ModifierKind.PercentMult, amount);

    static Vector2 Place(float angleDegrees, float forward, float side)
    {
        float rad = angleDegrees * Mathf.Deg2Rad;
        var fwd = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        var sideDir = new Vector2(-fwd.y, fwd.x);
        Vector2 p = (fwd * forward + sideDir * side) * UNIT;
        return new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
    }

    /// <summary>
    /// Loads a PixelItems sprite. Accepts "Heart", "Equip/Shield/Shield3", or a prefix like "FieryBlade"
    /// (searched for in Equip/Set when there's no exact match).
    /// </summary>
    static Sprite Icon(string name)
    {
        string exact = ICONS + name + ".png";
        if (File.Exists(exact)) return AssetDatabase.LoadAssetAtPath<Sprite>(exact);

        string folder = name.Contains("/") ? ICONS + Path.GetDirectoryName(name) : ICONS + "Equip/Set";
        string prefix = Path.GetFileName(name);
        string match = Directory.GetFiles(folder, prefix + "*.png").OrderBy(p => p).FirstOrDefault();
        if (match == null)
        {
            Debug.LogWarning($"Constellation: no icon matching '{name}'.");
            return null;
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(match.Replace('\\', '/'));
    }

    #endregion

    #region Scene

    static void BuildScene(ConstellationSO tree)
    {
        var canvas = GameObject.Find("MainMenuCanvas");
        var mainBackground = GameObject.Find("MainMenuCanvas/MainBackground");
        if (canvas == null || mainBackground == null)
        {
            Debug.LogError("Constellation: MainMenuCanvas/MainBackground not found in the MainMenu scene.");
            return;
        }

        // Pixel font for the screen and its menu button; falls back to the level select panel's font.
        TMP_FontAsset font = PixelFont();
        if (font == null)
        {
            Transform levelSelect = canvas.transform.Find("LevelSelectSubmenuBackground");
            font = levelSelect != null ? levelSelect.GetComponentInChildren<TextMeshProUGUI>(true)?.font : null;
        }
        PixelUIBuilder.EnsureStyle(); // shared pixel button sprites, used by the menu button and the screen's buttons

        // The screen (inactive until opened).
        Transform screenTransform = canvas.transform.Find("ConstellationScreen");
        if (screenTransform == null)
        {
            var go = new GameObject("ConstellationScreen", typeof(RectTransform));
            go.layer = canvas.layer;
            screenTransform = go.transform;
            screenTransform.SetParent(canvas.transform, false);
            var rt = (RectTransform)screenTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.AddComponent<ConstellationScreen>();
        }
        screenTransform.SetAsLastSibling();
        var screen = screenTransform.GetComponent<ConstellationScreen>();

        // The main menu button.
        Transform buttonTransform = mainBackground.transform.Find("Constellationbtn");
        if (buttonTransform == null)
        {
            var go = new GameObject("Constellationbtn", typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = canvas.layer;
            buttonTransform = go.transform;
            buttonTransform.SetParent(mainBackground.transform, false);
            var rt = (RectTransform)buttonTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-528f, -390f);
            rt.sizeDelta = new Vector2(380f, 104f);

            var label = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.layer = canvas.layer;
            label.transform.SetParent(go.transform, false);
            var labelRt = (RectTransform)label.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = labelRt.offsetMax = Vector2.zero;
            label.GetComponent<TextMeshProUGUI>().text = "Constellation";

            var button = go.GetComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, screen.Open);
        }
        StyleMenuButton(buttonTransform.gameObject);

        var so = new SerializedObject(screen);
        so.FindProperty("font").objectReferenceValue = font;
        so.FindProperty("returnSelection").objectReferenceValue = buttonTransform.gameObject;
        var hide = so.FindProperty("hideWhileOpen");
        hide.arraySize = 1;
        hide.GetArrayElementAtIndex(0).objectReferenceValue = mainBackground;
        so.ApplyModifiedPropertiesWithoutUndo();

        screenTransform.gameObject.SetActive(false);
    }

    /// <summary>The shared pixel button look for the main menu's Constellation button (re-applied on every build).</summary>
    static void StyleMenuButton(GameObject go)
    {
        var outline = go.GetComponent<Outline>();
        if (outline != null) Object.DestroyImmediate(outline); // the sprite has its own outline
        var button = go.GetComponent<Button>();
        if (!PixelUI.Style(button, PixelUI.Skin.Blue, ((RectTransform)go.transform).sizeDelta.y, 44f))
            Debug.LogWarning("Constellation: pixel UI style missing; run Tools/CODENAME/Build Pixel UI.");
        EditorUtility.SetDirty(go);
        var text = go.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null) EditorUtility.SetDirty(text);
    }

    #endregion

    #region Pixel assets

    const string FONT_TTF = "Assets/Fonts/Jersey10/Jersey10-Regular.ttf";
    const string FONT_ASSET = "Assets/Fonts/Jersey10/Jersey10 SDF.asset";
    const string PRELOAD_CHARACTERS =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·–—’";

    /// <summary>TextMeshPro font asset for Jersey 10 (SIL OFL, see OFL.txt beside it). Made once, then reused.</summary>
    public static TMP_FontAsset PixelFont()
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_ASSET);
        if (existing != null) return existing;

        var ttf = AssetDatabase.LoadAssetAtPath<Font>(FONT_TTF);
        if (ttf == null)
        {
            Debug.LogWarning($"Constellation: no pixel font at {FONT_TTF}; keeping the old font.");
            return null;
        }

        // SDF keeps the pixel glyphs' square corners sharp at every text size on the screen.
        var asset = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
            1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (asset == null)
        {
            Debug.LogWarning("Constellation: couldn't create the pixel font asset.");
            return null;
        }
        asset.name = "Jersey10 SDF";
        AssetDatabase.CreateAsset(asset, FONT_ASSET);
        asset.atlasTextures[0].name = "Jersey10 SDF Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
        asset.material.name = "Jersey10 SDF Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        // Bake the common characters in so text looks right even before the dynamic atlas fills up.
        asset.TryAddCharacters(PRELOAD_CHARACTERS, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.Log($"Constellation: pixel font has no glyphs for '{missing}' (TMP fallback fonts cover them).");
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    #endregion
}
