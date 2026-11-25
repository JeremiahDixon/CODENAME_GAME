#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Generates the content pack: Reaper & Tinkerer classes, Thorn Mail / Sacred Lantern / Meteor Tome
/// powerups, five new enemies, the Count Vladric boss, the Crimson Crypt level (VS 3) and the level
/// select menu. Safe to re-run: assets are overwritten in place (GUIDs kept) and scene edits are idempotent.
/// </summary>
public static class NewContentBuilder
{
    const string MOB_SPRITES = "Assets/AssetPacks/PixelMobs/Visual/Sprite/Resources/Mob/";
    const string ITEM_SPRITES = "Assets/AssetPacks/PixelItems/Sprite/Item/";
    const string PLAYER_ROOT = "Assets/Player/Classes/";
    const string ENEMY_ROOT = "Assets/Enemies/NewEnemies/";
    const string BOSS_ROOT = "Assets/Enemies/Bosses/VampireLord/";
    const string POWERUP_ROOT = "Assets/Powerups/ScriptableObjects/";
    const string SOLDIER_PREFAB = "Assets/Player/Classes/Soldier with shadows/PlayerSoldier.prefab";
    const string TEMPLATE_ENEMY = "Assets/Enemies/Skull/Prefabs/BasicSkull.prefab";
    const string LOOT_SOURCE = "Assets/Enemies/Mushrooms/ScriptableObjects/RedMushroom.asset";
    const string WITCH_PREFAB = "Assets/Enemies/Witch/BasicWitchFixed.prefab";
    const string ADVANCED_SKULL_PREFAB = "Assets/Enemies/Skull/Prefabs/AdvancedSkull.prefab";
    const string BASIC_SKULL_PREFAB = "Assets/Enemies/Skull/Prefabs/BasicSkull.prefab";
    const string MAIN_MENU_SCENE = "Assets/Scenes/MainMenu/MainMenu.unity";
    const string LEVEL1_SCENE = "Assets/Scenes/VS.unity";
    const string LEVEL2_SCENE = "Assets/Scenes/VS 2.unity";
    const string LEVEL3_SCENE = "Assets/Scenes/VS 3.unity";
    const string SPAWNER_ROOT = "Assets/Managers-Etc/Spawners/ScriptableObjects/";

    const int ENEMY_LAYER = 6;
    const int PLAYER_LAYER = 3;
    const int PROJECTILE_LAYER = 8;
    const string ENEMY_TAG = "Enemy";

    [MenuItem("Tools/CODENAME/Build New Content (all)")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string startScene = EditorSceneManager.GetActiveScene().path;

        // Design rule: enemy bodies never block the player (hits are detected with queries, not collisions).
        Physics2D.IgnoreLayerCollision(PLAYER_LAYER, ENEMY_LAYER, true);

        BuildPrefabs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildScenes();
        if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene);
        AssetDatabase.SaveAssets();
        Debug.Log("NewContentBuilder: done. Classes, enemies, boss, powerups, Crimson Crypt (VS 3) and level select are in place.");
    }

    [MenuItem("Tools/CODENAME/Build New Content (assets only)")]
    public static void BuildAssetsOnly()
    {
        BuildPrefabs();
        AssetDatabase.SaveAssets();
    }

    class Built
    {
        public ClassSO reaper, tinkerer;
        public PowerupSO thorns, lantern, meteor;
        public MobSpawnerSO cryptSpawner;
    }

    static Built BuildPrefabs()
    {
        var built = new Built();

        // ---------- Shared projectiles & effects ----------
        GameObject bloodBolt = BuildEnemyBullet(BOSS_ROOT + "BloodBolt.prefab", "OrbA", 0, 4, new Color(1f, 0.55f, 0.6f), 3.5f, true, 0.15f);
        GameObject batBullet = BuildEnemyBullet(BOSS_ROOT + "SwarmBat.prefab", "BatA", 0, 3, new Color(0.85f, 0.45f, 0.55f), 3f, false, 0.18f);

        // ---------- Enemies ----------
        EnemySO batSo = EnemyData(ENEMY_ROOT + "Data/VampireBatSO.asset", "Vampire Bat", EnemyLevel.Basic, 35, 10, 6, 1.6f, 2.2f, true);
        EnemySO skullSo = EnemyData(ENEMY_ROOT + "Data/FlamingSkullSO.asset", "Flaming Skull", EnemyLevel.Intermediate, 50, 25, 10, 2.2f, 2.8f, true);
        EnemySO cubeSo = EnemyData(ENEMY_ROOT + "Data/CubeSlimeSO.asset", "Cube Slime", EnemyLevel.Basic, 70, 12, 6, 0.8f, 1.2f, true);
        EnemySO miniCubeSo = EnemyData(ENEMY_ROOT + "Data/MiniCubeSlimeSO.asset", "Mini Cube Slime", EnemyLevel.Basic, 25, 6, 2, 1f, 1.4f, true, noLoot: true);
        EnemySO ghastSo = EnemyData(ENEMY_ROOT + "Data/GhastSO.asset", "Ghast", EnemyLevel.Intermediate, 90, 18, 12, 1.2f, 1.6f, true);
        EnemySO brainSo = EnemyData(ENEMY_ROOT + "Data/BrainlingSO.asset", "Brainling", EnemyLevel.Advanced, 60, 8, 20, 1.4f, 1.8f, true);

        GameObject bat = BuildEnemy<VampireBat>(ENEMY_ROOT + "VampireBat.prefab", "VampireBat", batSo, "BatA", 0, 3, 10f, 4f);
        GameObject skull = BuildEnemy<FlamingSkull>(ENEMY_ROOT + "FlamingSkull.prefab", "FlamingSkull", skullSo, "SkullFlamingA", 0, 4, 10f, 4f);
        GameObject miniCube = BuildEnemy<CubeSlime>(ENEMY_ROOT + "MiniCubeSlime.prefab", "MiniCubeSlime", miniCubeSo, "SlimeSquareSmallA", 0, 5, 8f, 3f);
        GameObject cube = BuildEnemy<CubeSlime>(ENEMY_ROOT + "CubeSlime.prefab", "CubeSlime", cubeSo, "SlimeSquareA", 0, 5, 8f, 4.5f,
            so => so.FindProperty("splitPrefab").objectReferenceValue = miniCube);
        GameObject ghast = BuildEnemy<Ghast>(ENEMY_ROOT + "Ghast.prefab", "Ghast", ghastSo, "GhastA", 0, 4, 8f, 4f);
        GameObject brain = BuildEnemy<Brainling>(ENEMY_ROOT + "Brainling.prefab", "Brainling", brainSo, "BrainA", 0, 12, 10f, 3.5f);

        // ---------- Boss ----------
        GameObject coffin = BuildCoffin(BOSS_ROOT + "WardCoffin.prefab", bat);
        EnemySO bossSo = EnemyData(BOSS_ROOT + "CountVladricSO.asset", "Count Vladric, the Crimson Lord", EnemyLevel.Legendary, 9000, 20, 500, 2.2f, 2.2f, false, noLoot: true);
        GameObject boss = BuildBoss(BOSS_ROOT + "CountVladric.prefab", bossSo, bloodBolt, batBullet, coffin);

        // ---------- Player classes ----------
        GameObject scythe = BuildPlayerProjectile<SpectralScythe>(PLAYER_ROOT + "Reaper/SpectralScythe.prefab", "SpectralScythe",
            Sprite(ITEM_SPRITES + "Equip/Weapon/Scythe.png"), 0.55f, new Color(0.75f, 0.95f, 1f), 30);
        GameObject soul = BuildFlipbookObject<WanderingSoul>(PLAYER_ROOT + "Reaper/WanderingSoul.prefab", "WanderingSoul", "GhastA", 0, 4, 10f, 2.5f,
            new Color(0.6f, 0.95f, 1f, 0.8f), "Player", 4);
        GameObject bomb = BuildPlayerProjectile<TinkerBomb>(PLAYER_ROOT + "Tinkerer/TinkerBomb.prefab", "TinkerBomb",
            Sprite(ITEM_SPRITES + "Bomb.png"), 0.45f, Color.white, 45);
        GameObject bolt = BuildFlipbookObject<PlayerBolt>(PLAYER_ROOT + "Tinkerer/TurretBolt.prefab", "TurretBolt", "OrbA", 0, 4, 12f, 2f,
            new Color(1f, 0.9f, 0.45f), "Player", 4);
        GameObject turret = BuildFlipbookObject<Turret>(PLAYER_ROOT + "Tinkerer/Turret.prefab", "Turret", "SentryA", 0, 4, 6f, 4f,
            Color.white, "Player", -1, so => so.FindProperty("boltPrefab").objectReferenceValue = bolt);

        built.reaper = BuildClass("Reaper", PLAYER_ROOT + "Reaper/", "ReaperA", 0, 4, 8f, (hp: 90, speed: 2.2f, dashSpeed: 3.5f, dashLength: 0.45f, dashCooldown: 2f),
            weaponRoot => ConfigureWeapon<ScytheThrow>(weaponRoot, "ScytheThrower", scythe, 0.6f, 0f),
            player => SetRef(player.AddComponent<ReaperClass>(), "soulPrefab", soul),
            new Vector2(0.1f, 0.13f), new Vector2(0f, -0.01f));

        built.tinkerer = BuildClass("Tinkerer", PLAYER_ROOT + "Tinkerer/", "GnomeA", 0, 4, 8f, (hp: 110, speed: 1.9f, dashSpeed: 2.5f, dashLength: 0.5f, dashCooldown: 2.5f),
            weaponRoot => ConfigureWeapon<BombLobber>(weaponRoot, "BombLobber", bomb, 0.85f, 0f),
            player => SetRef(player.AddComponent<TinkererClass>(), "turretPrefab", turret),
            new Vector2(0.1f, 0.16f), new Vector2(0f, -0.05f));

        // ---------- Powerups ----------
        built.thorns = BuildPowerup(POWERUP_ROOT + "ThornMailSO.asset", "Thorn Mail", Sprite(ITEM_SPRITES + "Equip/Set/DarkChest.png"),
            new[] { (40, 1.6f, 4f, "Getting hit releases a burst of thorns around you."),
                    (60, 1.8f, 5f, "Thorns hit harder and reach further."),
                    (85, 2.1f, 6f, "Thorns hit harder and reach further."),
                    (120, 2.5f, 7f, "Barbed to the hilt: huge thorn bursts.") },
            (effect, level) => { effect.type = PowerupEffectType.Thorns; effect.damage = level.Item1; effect.radius = level.Item2; effect.amount = level.Item3; });

        built.lantern = BuildPowerup(POWERUP_ROOT + "SacredLanternSO.asset", "Sacred Lantern", Sprite(ITEM_SPRITES + "Equip/Light/LanternOrange.png"),
            new[] { (8, 1.4f, 0.8f, "A holy light scorches enemies close to you."),
                    (11, 1.7f, 0.75f, "The light burns brighter and wider."),
                    (14, 2f, 0.7f, "The light burns brighter and wider."),
                    (18, 2.3f, 0.6f, "The light burns brighter and wider."),
                    (24, 2.7f, 0.5f, "Radiant: a blazing halo of holy fire.") },
            (effect, level) => { effect.type = PowerupEffectType.Aura; effect.damage = level.Item1; effect.radius = level.Item2; effect.amount = level.Item3; });

        built.meteor = BuildPowerup(POWERUP_ROOT + "MeteorTomeSO.asset", "Meteor Tome", Sprite(ITEM_SPRITES + "Book/Book3.png"),
            new[] { (1, 60, 1.2f, 5f, "Every few seconds a meteor crashes onto a nearby enemy."),
                    (2, 70, 1.3f, 4.5f, "Two meteors per volley."),
                    (3, 85, 1.4f, 4f, "Three meteors, bigger blasts."),
                    (4, 100, 1.5f, 3.5f, "Four meteors, more often."),
                    (6, 120, 1.7f, 3f, "Armageddon: a storm of six meteors.") },
            (effect, level) => { effect.type = PowerupEffectType.MeteorStrike; effect.count = level.Item1; effect.damage = level.Item2; effect.radius = level.Item3; effect.amount = level.Item4; });

        // ---------- Crimson Crypt spawner ----------
        built.cryptSpawner = BuildCryptSpawner(bat, cube, skull, ghast, brain, boss);

        AssetDatabase.SaveAssets();
        return built;
    }

    #region Asset helpers

    static void EnsureFolder(string assetPath) => CreateFolder(System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/'));

    static void CreateFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        CreateFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
    }

    static Sprite Sprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (sprite == null) Debug.LogWarning("NewContentBuilder: sprite not found at " + path);
        return sprite;
    }

    static Sprite[] MobFrames(string sheet, int first, int count)
    {
        var all = AssetDatabase.LoadAllAssetsAtPath(MOB_SPRITES + sheet + ".png").OfType<Sprite>()
            .OrderBy(s => int.Parse(Regex.Match(s.name, @"(\d+)$").Value)).ToList();
        if (count < 0) count = all.Count - first;
        return all.Skip(first).Take(count).ToArray();
    }

    static T SaveAsset<T>(T asset, string path) where T : Object
    {
        EnsureFolder(path);
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(asset, existing);
            existing.name = System.IO.Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        EnsureFolder(path);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void SetRef(Object target, string property, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ConfigureFlipbook(SpriteFlipbook flipbook, string sheet, int first, int count, float fps)
    {
        var so = new SerializedObject(flipbook);
        Sprite[] frames = MobFrames(sheet, first, count);
        SerializedProperty framesProp = so.FindProperty("frames");
        framesProp.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        so.FindProperty("mobSheet").stringValue = sheet;
        so.FindProperty("firstFrame").intValue = first;
        so.FindProperty("frameCount").intValue = count;
        so.FindProperty("framesPerSecond").floatValue = fps;
        so.ApplyModifiedPropertiesWithoutUndo();
        flipbook.GetComponent<SpriteRenderer>().sprite = frames.Length > 0 ? frames[0] : null;
    }

    static Material SpriteMaterial()
    {
        var soldier = AssetDatabase.LoadAssetAtPath<GameObject>(SOLDIER_PREFAB);
        return soldier.GetComponent<SpriteRenderer>().sharedMaterial;
    }

    static SpriteRenderer AddRenderer(GameObject go, string sortingLayer, int order, Color color)
    {
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sharedMaterial = SpriteMaterial();
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;
        renderer.color = color;
        return renderer;
    }

    #endregion

    #region Enemies & boss

    static EnemySO EnemyData(string path, string displayName, EnemyLevel level, int hp, int strength, int score, float minSpeed, float maxSpeed,
        bool freezable, bool noLoot = false)
    {
        var data = ScriptableObject.CreateInstance<EnemySO>();
        var so = new SerializedObject(data);
        so.FindProperty("enemyName").stringValue = displayName;
        so.FindProperty("enemyLevel").enumValueIndex = (int)level;
        so.FindProperty("maxHp").intValue = hp;
        so.FindProperty("strength").intValue = strength;
        so.FindProperty("scoreValue").intValue = score;
        so.FindProperty("isFreezable").boolValue = freezable;
        so.FindProperty("minSpeed").floatValue = minSpeed;
        so.FindProperty("maxSpeed").floatValue = maxSpeed;
        SerializedProperty loot = so.FindProperty("loot");
        GameObject[] lootSource = noLoot ? new GameObject[0] : AssetDatabase.LoadAssetAtPath<EnemySO>(LOOT_SOURCE).Loot;
        loot.arraySize = lootSource.Length;
        for (int i = 0; i < lootSource.Length; i++) loot.GetArrayElementAtIndex(i).objectReferenceValue = lootSource[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        return SaveAsset(data, path);
    }

    static void ConfigureEnemyBase(Enemy enemy, EnemySO data)
    {
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(TEMPLATE_ENEMY).GetComponent<Enemy>();
        var templateSo = new SerializedObject(template);
        var so = new SerializedObject(enemy);
        so.FindProperty("enemySo").objectReferenceValue = data;
        so.CopyFromSerializedProperty(templateSo.FindProperty("damagedClips"));
        so.FindProperty("whatIsPlayer").intValue = 1 << PLAYER_LAYER;
        so.FindProperty("detectionRadius").floatValue = 0.2f;
        so.FindProperty("separationStrength").floatValue = 1f;
        so.FindProperty("enemyLayer").intValue = 1 << ENEMY_LAYER;
        so.FindProperty("canBeKnockedBack").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject BuildEnemy<T>(string path, string name, EnemySO data, string sheet, int first, int count, float fps, float scale,
        Action<SerializedObject> configure = null) where T : Enemy
    {
        var go = new GameObject(name) { layer = ENEMY_LAYER, tag = ENEMY_TAG };
        go.transform.localScale = Vector3.one * scale;
        AddRenderer(go, "Enemy", 0, Color.white);
        ConfigureFlipbook(go.AddComponent<SpriteFlipbook>(), sheet, first, count, fps);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.11f, 0.11f);
        T enemy = go.AddComponent<T>();
        ConfigureEnemyBase(enemy, data);
        if (configure != null)
        {
            var so = new SerializedObject(enemy);
            configure(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return SavePrefab(go, path);
    }

    static GameObject BuildEnemyBullet(string path, string sheet, int first, int count, Color color, float scale, bool rotate, float hitRadius)
    {
        var go = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path)); // Default layer: hits are checked in code.
        go.transform.localScale = Vector3.one * scale;
        AddRenderer(go, "Player", 6, color);
        ConfigureFlipbook(go.AddComponent<SpriteFlipbook>(), sheet, first, count, 12f);
        var bullet = go.AddComponent<EnemyBullet>();
        var so = new SerializedObject(bullet);
        so.FindProperty("rotateToVelocity").boolValue = rotate;
        so.FindProperty("hitRadius").floatValue = hitRadius;
        so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(go, path);
    }

    static GameObject BuildCoffin(string path, GameObject minion)
    {
        var go = new GameObject("WardCoffin") { layer = ENEMY_LAYER, tag = ENEMY_TAG };
        go.transform.localScale = Vector3.one * 5f;
        AddRenderer(go, "Enemy", -1, Color.white).sprite = MobFrames("CoffinA", 1, 1)[0];
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.1f, 0.14f);
        SetRef(go.AddComponent<WardCoffin>(), "minionPrefab", minion);
        return SavePrefab(go, path);
    }

    static GameObject BuildBoss(string path, EnemySO data, GameObject bolt, GameObject bat, GameObject coffin)
    {
        var go = new GameObject("CountVladric") { layer = ENEMY_LAYER, tag = ENEMY_TAG };
        go.transform.localScale = Vector3.one * 12f;
        AddRenderer(go, "Enemy", 2, Color.white);
        ConfigureFlipbook(go.AddComponent<SpriteFlipbook>(), "CountA", 1, 4, 6f);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(0.1f, 0.14f);
        go.AddComponent<Unity.Cinemachine.CinemachineImpulseSource>();

        var cast = new GameObject("CastPoint") { layer = ENEMY_LAYER };
        cast.transform.SetParent(go.transform, false);
        cast.transform.localPosition = new Vector3(0f, 0.02f, 0f);

        var lord = go.AddComponent<VampireLord>();
        ConfigureEnemyBase(lord, data);
        var so = new SerializedObject(lord);
        so.FindProperty("canBeKnockedBack").boolValue = false;
        so.FindProperty("boltPrefab").objectReferenceValue = bolt;
        so.FindProperty("batPrefab").objectReferenceValue = bat;
        so.FindProperty("coffinPrefab").objectReferenceValue = coffin;
        so.FindProperty("castPoint").objectReferenceValue = cast.transform;
        SerializedProperty thresholds = so.FindProperty("phaseThresholds");
        thresholds.arraySize = 2;
        thresholds.GetArrayElementAtIndex(0).floatValue = 0.66f;
        thresholds.GetArrayElementAtIndex(1).floatValue = 0.33f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(go, path);
    }

    static MobSpawnerSO BuildCryptSpawner(GameObject bat, GameObject cube, GameObject skull, GameObject ghast, GameObject brain, GameObject boss)
    {
        var spawner = ScriptableObject.CreateInstance<MobSpawnerSO>();
        var so = new SerializedObject(spawner);
        SerializedProperty tiers = so.FindProperty("tiers");
        var basicSkull = AssetDatabase.LoadAssetAtPath<GameObject>(BASIC_SKULL_PREFAB);
        var advancedSkull = AssetDatabase.LoadAssetAtPath<GameObject>(ADVANCED_SKULL_PREFAB);
        var witch = AssetDatabase.LoadAssetAtPath<GameObject>(WITCH_PREFAB);

        var tierData = new (EnemyLevel level, GameObject[] prefabs, int pool, bool timer, float delay, float interval)[]
        {
            (EnemyLevel.Basic, new[] { bat, cube, basicSkull }, 25, true, 0f, 0.9f),
            (EnemyLevel.Intermediate, new[] { skull, ghast }, 20, true, 12f, 6f),
            (EnemyLevel.Advanced, new[] { brain, advancedSkull }, 12, true, 25f, 15f),
            (EnemyLevel.Legendary, new[] { boss }, 1, false, 0f, 999f),
            (EnemyLevel.Shooter, new[] { witch }, 10, true, 20f, 18f),
        };
        tiers.arraySize = tierData.Length;
        for (int i = 0; i < tierData.Length; i++)
        {
            SerializedProperty tier = tiers.GetArrayElementAtIndex(i);
            tier.FindPropertyRelative("level").enumValueIndex = (int)tierData[i].level;
            SerializedProperty prefabs = tier.FindPropertyRelative("prefabs");
            prefabs.arraySize = tierData[i].prefabs.Length;
            for (int p = 0; p < tierData[i].prefabs.Length; p++) prefabs.GetArrayElementAtIndex(p).objectReferenceValue = tierData[i].prefabs[p];
            tier.FindPropertyRelative("poolSizePerPrefab").intValue = tierData[i].pool;
            tier.FindPropertyRelative("spawnOnTimer").boolValue = tierData[i].timer;
            tier.FindPropertyRelative("initialDelay").floatValue = tierData[i].delay;
            tier.FindPropertyRelative("interval").floatValue = tierData[i].interval;
        }

        var stages = new (float start, float basic, float intermediate, float advanced)[]
        {
            (30f, 0.75f, 5f, 12f), (60f, 0.6f, 4f, 9f), (120f, 0.5f, 2.5f, 6f), (180f, 0.4f, 1.2f, 3f), (300f, 0.35f, 0.7f, 1.5f),
        };
        SerializedProperty difficulty = so.FindProperty("difficulty");
        difficulty.arraySize = stages.Length;
        for (int i = 0; i < stages.Length; i++)
        {
            SerializedProperty stage = difficulty.GetArrayElementAtIndex(i);
            stage.FindPropertyRelative("startTime").floatValue = stages[i].start;
            SerializedProperty intervals = stage.FindPropertyRelative("intervals");
            intervals.arraySize = 3;
            SetInterval(intervals.GetArrayElementAtIndex(0), EnemyLevel.Basic, stages[i].basic);
            SetInterval(intervals.GetArrayElementAtIndex(1), EnemyLevel.Intermediate, stages[i].intermediate);
            SetInterval(intervals.GetArrayElementAtIndex(2), EnemyLevel.Advanced, stages[i].advanced);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return SaveAsset(spawner, SPAWNER_ROOT + "CryptSpawner.asset");
    }

    static void SetInterval(SerializedProperty entry, EnemyLevel level, float interval)
    {
        entry.FindPropertyRelative("level").enumValueIndex = (int)level;
        entry.FindPropertyRelative("interval").floatValue = interval;
    }

    #endregion

    #region Player

    static GameObject BuildPlayerProjectile<T>(string path, string name, Sprite sprite, float scale, Color color, int damage) where T : Projectile
    {
        var go = new GameObject(name) { layer = PROJECTILE_LAYER };
        go.transform.localScale = Vector3.one * scale;
        AddRenderer(go, "Player", 6, color).sprite = sprite;
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.bodyType = RigidbodyType2D.Kinematic;
        body.simulated = false; // These projectiles move themselves; RangedWeapon still sets a velocity on launch.
        T projectile = go.AddComponent<T>();
        var so = new SerializedObject(projectile);
        so.FindProperty("damage").intValue = damage;
        so.FindProperty("projectileName").stringValue = name;
        so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(go, path);
    }

    static GameObject BuildFlipbookObject<T>(string path, string name, string sheet, int first, int count, float fps, float scale, Color color,
        string sortingLayer, int order, Action<SerializedObject> configure = null) where T : Component
    {
        var go = new GameObject(name) { layer = PROJECTILE_LAYER };
        go.transform.localScale = Vector3.one * scale;
        AddRenderer(go, sortingLayer, order, color);
        ConfigureFlipbook(go.AddComponent<SpriteFlipbook>(), sheet, first, count, fps);
        T component = go.AddComponent<T>();
        if (configure != null)
        {
            var so = new SerializedObject(component);
            configure(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return SavePrefab(go, path);
    }

    static void ConfigureWeapon<T>(GameObject weaponRoot, string name, GameObject projectile, float cooldown, float launchForce) where T : RangedWeapon
    {
        weaponRoot.name = name;
        var firePoint = new GameObject("FirePoint") { layer = PLAYER_LAYER };
        firePoint.transform.SetParent(weaponRoot.transform, false);
        firePoint.transform.localPosition = new Vector3(0.1f, 0f, 0f);

        T weapon = weaponRoot.AddComponent<T>();
        var so = new SerializedObject(weapon);
        so.FindProperty("firePoint").objectReferenceValue = firePoint.transform;
        so.FindProperty("projectilePrefab").objectReferenceValue = projectile;
        so.FindProperty("launchForce").floatValue = launchForce;
        so.FindProperty("startTimeBtwAttack").floatValue = cooldown;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static ClassSO BuildClass(string className, string folder, string sheet, int first, int count, float walkFps,
        (int hp, float speed, float dashSpeed, float dashLength, float dashCooldown) stats,
        Action<GameObject> addWeapon, Action<GameObject> addPassive, Vector2 colliderSize, Vector2 colliderOffset)
    {
        string classPath = folder + className + "SO.asset";
        string prefabPath = folder + "Player" + className + ".prefab";
        Sprite[] frames = MobFrames(sheet, first, count);

        // The ClassSO and prefab reference each other: make sure the ClassSO asset exists first.
        var classSo = AssetDatabase.LoadAssetAtPath<ClassSO>(classPath);
        if (classSo == null)
        {
            EnsureFolder(classPath);
            classSo = ScriptableObject.CreateInstance<ClassSO>();
            AssetDatabase.CreateAsset(classSo, classPath);
        }

        RuntimeAnimatorController controller = BuildPlayerAnimator(folder + className + "Animator.controller", frames, walkFps);

        GameObject player = PrefabUtility.LoadPrefabContents(SOLDIER_PREFAB);
        try
        {
            player.name = "Player" + className;
            Object.DestroyImmediate(player.GetComponent<SoldierClass>());
            Bow bow = player.GetComponentInChildren<Bow>(true);
            if (bow != null) Object.DestroyImmediate(bow.gameObject);

            // Re-load after LoadPrefabContents, which can unload assets fetched earlier.
            frames = MobFrames(sheet, first, count);
            controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(folder + className + "Animator.controller");
            player.GetComponent<Animator>().runtimeAnimatorController = controller;
            var box = player.GetComponent<BoxCollider2D>();
            box.size = colliderSize;
            box.offset = colliderOffset;

            var vsPlayer = player.GetComponent<VSPlayer>();
            var so = new SerializedObject(vsPlayer);
            so.FindProperty("classSo").objectReferenceValue = classSo;
            so.FindProperty("hasMeleeCombo").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            var weaponRoot = new GameObject("Weapon") { layer = PLAYER_LAYER };
            weaponRoot.transform.SetParent(player.transform, false);
            addWeapon(weaponRoot);
            addPassive(player);

            // Set last: other edits (e.g. assigning the animator) can resample the renderer.
            var renderer = new SerializedObject(player.GetComponent<SpriteRenderer>());
            renderer.FindProperty("m_Sprite").objectReferenceValue = frames[0];
            renderer.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(prefabPath);
            PrefabUtility.SaveAsPrefabAsset(player, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(player);
        }

        classSo.className = className;
        classSo.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        classSo.sprite = frames[0];
        classSo.baseHp = stats.hp;
        classSo.moveSpeed = stats.speed;
        classSo.baseAttackStrength = 40;
        classSo.startTimeBtwAttack = 1f;
        classSo.dashSpeed = stats.dashSpeed;
        classSo.dashLength = stats.dashLength;
        classSo.dashCooldown = stats.dashCooldown;
        EditorUtility.SetDirty(classSo);
        return classSo;
    }

    static RuntimeAnimatorController BuildPlayerAnimator(string path, Sprite[] frames, float walkFps)
    {
        EnsureFolder(path);
        string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string baseName = System.IO.Path.GetFileNameWithoutExtension(path);
        AnimationClip idle = BuildClip(folder + "/" + baseName + "_Idle.anim", frames, walkFps * 0.5f, true);
        AnimationClip walk = BuildClip(folder + "/" + baseName + "_Walk.anim", frames, walkFps, true);
        AnimationClip death = BuildClip(folder + "/" + baseName + "_Death.anim", new[] { frames[0] }, 1f, false);

        AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        // VSPlayer drives these parameters; they must all exist even if unused by this class.
        controller.AddParameter("isIdle", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isWalking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isDead", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("isAttackingTrigger", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("isAttacking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("comboStep", AnimatorControllerParameterType.Int);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idleState = machine.AddState("Idle");
        idleState.motion = idle;
        AnimatorState walkState = machine.AddState("Walk");
        walkState.motion = walk;
        AnimatorState deathState = machine.AddState("Death");
        deathState.motion = death;
        machine.defaultState = idleState;

        AnimatorStateTransition toWalk = idleState.AddTransition(walkState);
        toWalk.hasExitTime = false;
        toWalk.duration = 0f;
        toWalk.AddCondition(AnimatorConditionMode.If, 0f, "isWalking");
        AnimatorStateTransition toIdle = walkState.AddTransition(idleState);
        toIdle.hasExitTime = false;
        toIdle.duration = 0f;
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isWalking");
        AnimatorStateTransition toDeath = machine.AddAnyStateTransition(deathState);
        toDeath.hasExitTime = false;
        toDeath.duration = 0f;
        toDeath.canTransitionToSelf = false;
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "isDead");
        return controller;
    }

    static AnimationClip BuildClip(string path, Sprite[] frames, float fps, bool loop)
    {
        var clip = new AnimationClip { frameRate = 60f };
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[0] };
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    #endregion

    #region Powerups

    static PowerupSO BuildPowerup<TLevel>(string path, string displayName, Sprite icon, TLevel[] levels, Action<PowerupEffect, TLevel> fill)
    {
        var powerup = ScriptableObject.CreateInstance<PowerupSO>();
        powerup.powerupName = displayName;
        powerup.sprite = icon;
        powerup.classSpecific = false;
        powerup.usableClasses = new ClassSO[0];
        foreach (TLevel level in levels)
        {
            var effect = new PowerupEffect();
            fill(effect, level);
            var description = (string)level.GetType().GetFields().Last().GetValue(level);
            powerup.levels.Add(new PowerupLevel { description = description, effects = new List<PowerupEffect> { effect } });
        }
        return SaveAsset(powerup, path);
    }

    #endregion

    #region Scenes

    /// <summary>Loads the generated assets by path (references held from the build step can go stale on reimport).</summary>
    static Built LoadBuilt()
    {
        var built = new Built
        {
            reaper = Load<ClassSO>(PLAYER_ROOT + "Reaper/ReaperSO.asset"),
            tinkerer = Load<ClassSO>(PLAYER_ROOT + "Tinkerer/TinkererSO.asset"),
            thorns = Load<PowerupSO>(POWERUP_ROOT + "ThornMailSO.asset"),
            lantern = Load<PowerupSO>(POWERUP_ROOT + "SacredLanternSO.asset"),
            meteor = Load<PowerupSO>(POWERUP_ROOT + "MeteorTomeSO.asset"),
            cryptSpawner = Load<MobSpawnerSO>(SPAWNER_ROOT + "CryptSpawner.asset"),
        };
        return built;
    }

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("NewContentBuilder: missing generated asset " + path + ". Run the asset step first.");
        return asset;
    }

    [MenuItem("Tools/CODENAME/Build New Content (scenes only)")]
    public static void BuildScenesOnly()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string startScene = EditorSceneManager.GetActiveScene().path;
        BuildScenes();
        if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene);
        AssetDatabase.SaveAssets();
        Debug.Log("NewContentBuilder: scenes updated.");
    }

    // Opening a scene in Single mode unloads unused assets, so each step loads what it needs after opening its scene.
    static void BuildScenes()
    {

        BuildCryptScene();

        foreach (string scenePath in new[] { LEVEL1_SCENE, LEVEL2_SCENE, LEVEL3_SCENE })
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Built built = LoadBuilt();
            AddPowerupsToMenu(new[] { built.thorns, built.lantern, built.meteor });
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        BuildMainMenu();
        AddScenesToBuild(LEVEL2_SCENE, LEVEL3_SCENE);
    }

    static void BuildCryptScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LEVEL3_SCENE) == null)
        {
            AssetDatabase.CopyAsset(LEVEL2_SCENE, LEVEL3_SCENE);
        }
        var scene = EditorSceneManager.OpenScene(LEVEL3_SCENE, OpenSceneMode.Single);
        Built built = LoadBuilt();

        var spawner = Object.FindAnyObjectByType<MobSpawner>(FindObjectsInactive.Include);
        SetRef(spawner, "spawnerSo", built.cryptSpawner);

        // A dungeon layout of its own (dungeon theme tiles, pillars, chambers, braziers and lights).
        CryptLayoutBuilder.Build();
        ApplyCryptGrading();
        var camera = Camera.main;
        if (camera != null)
        {
            camera.backgroundColor = new Color(0.08f, 0.06f, 0.12f);
            EditorUtility.SetDirty(camera);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    const string CRYPT_PROFILE = "Assets/Scenes/VS 3/Global Volume VS 3 Profile.asset";

    /// <summary>Gives the Crypt its own post-processing: slightly cooled and muted, with a violet vignette.</summary>
    static void ApplyCryptGrading()
    {
        var volume = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include);
        if (volume == null) return;
        volume.name = "Global Volume VS 3";

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(CRYPT_PROFILE) == null)
        {
            EnsureFolder(CRYPT_PROFILE);
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(volume.sharedProfile), CRYPT_PROFILE);
        }
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(CRYPT_PROFILE);
        volume.sharedProfile = profile;

        if (profile.TryGet(out Vignette vignette))
        {
            vignette.color.Override(new Color(0.35f, 0.05f, 0.45f));
            vignette.intensity.Override(0.42f);
        }
        if (!profile.TryGet(out ColorAdjustments color))
        {
            color = profile.Add<ColorAdjustments>(true);
            color.name = nameof(ColorAdjustments);
            AssetDatabase.AddObjectToAsset(color, profile); // Persist the new override inside the profile asset.
        }
        color.saturation.Override(-15f);
        color.colorFilter.Override(new Color(0.92f, 0.88f, 1f));
        color.postExposure.Override(0f);
        color.contrast.Override(12f);
        EditorUtility.SetDirty(profile);
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(CRYPT_PROFILE)) EditorUtility.SetDirty(sub);
        EditorUtility.SetDirty(volume);
    }

    static void AddPowerupsToMenu(PowerupSO[] newPowerups)
    {
        var menu = Object.FindAnyObjectByType<PowerupMenu>(FindObjectsInactive.Include);
        if (menu == null) return;
        var so = new SerializedObject(menu);
        SerializedProperty list = so.FindProperty("powerups");
        RemoveNullEntries(list);
        var existing = new HashSet<Object>();
        for (int i = 0; i < list.arraySize; i++) existing.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
        foreach (PowerupSO powerup in newPowerups)
        {
            if (existing.Contains(powerup)) continue;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = powerup;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void RemoveNullEntries(SerializedProperty array)
    {
        for (int i = array.arraySize - 1; i >= 0; i--)
        {
            if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) array.DeleteArrayElementAtIndex(i);
        }
    }

    static void AddScenesToBuild(params string[] scenePaths)
    {
        // Recreate every entry so GUIDs are re-resolved (a regenerated scene gets a new GUID at the same path).
        var scenes = EditorBuildSettings.scenes.Select(s => new EditorBuildSettingsScene(s.path, s.enabled)).ToList();
        foreach (string path in scenePaths)
        {
            if (scenes.Any(s => s.path == path)) continue;
            scenes.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    #endregion

    #region Main menu

    static readonly (string scene, string name, string description)[] Levels =
    {
        ("VS", "Dark Forest", "Mushroom-choked woods. Boss: the Mushroom Boss."),
        ("VS 2", "Heatwave Ruins", "Blistering heat and skulls. Boss: the Air Boss."),
        ("VS 3", "Crimson Crypt", "Bats, ghasts and worse. Boss: Count Vladric."),
    };

    static void BuildMainMenu()
    {
        var scene = EditorSceneManager.OpenScene(MAIN_MENU_SCENE, OpenSceneMode.Single);
        Built built = LoadBuilt();

        // Register the new classes.
        var gameManager = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
        var gmSo = new SerializedObject(gameManager);
        SerializedProperty classes = gmSo.FindProperty("availableClasses");
        RemoveNullEntries(classes);
        foreach (ClassSO classSo in new[] { built.reaper, built.tinkerer })
        {
            bool present = false;
            for (int i = 0; i < classes.arraySize; i++) present |= classes.GetArrayElementAtIndex(i).objectReferenceValue == classSo;
            if (present) continue;
            classes.arraySize++;
            classes.GetArrayElementAtIndex(classes.arraySize - 1).objectReferenceValue = classSo;
        }
        gmSo.ApplyModifiedPropertiesWithoutUndo();

        var classMenu = Object.FindAnyObjectByType<ClassSelectMenu>(FindObjectsInactive.Include);
        Transform classPanel = classMenu.transform;

        // Class buttons: four across.
        Transform soldierButton = classPanel.Find("Soliderbtn");
        Transform orcButton = classPanel.Find("Orcbtn");
        Transform reaperButton = CloneClassButton(orcButton, "Reaperbtn", "Reaper", built.reaper.sprite, classMenu);
        Transform tinkererButton = CloneClassButton(orcButton, "Tinkererbtn", "Tinkerer", built.tinkerer.sprite, classMenu);
        float y = ((RectTransform)orcButton).anchoredPosition.y;
        ((RectTransform)soldierButton).anchoredPosition = new Vector2(-600f, y);
        ((RectTransform)orcButton).anchoredPosition = new Vector2(-200f, y);
        ((RectTransform)reaperButton).anchoredPosition = new Vector2(200f, y);
        ((RectTransform)tinkererButton).anchoredPosition = new Vector2(600f, y);

        // "Selected: X" label.
        TextMeshProUGUI selectedLabel = FindOrCreateText(classPanel, "SelectedClassText", new Vector2(0f, -150f), new Vector2(900f, 80f), 48f);
        selectedLabel.text = "Pick a class";
        TextMeshProUGUI classTitle = FindOrCreateText(classPanel, "ClassTitle", new Vector2(0f, 380f), new Vector2(1200f, 120f), 80f);
        classTitle.text = "Choose your hero";

        // Level select panel: a sibling of the class panel with the same background.
        LevelSelectMenu levelSelect = BuildLevelSelect(classPanel);

        var menuSo = new SerializedObject(classMenu);
        menuSo.FindProperty("levelSelect").objectReferenceValue = levelSelect;
        menuSo.FindProperty("selectedClassText").objectReferenceValue = selectedLabel;
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static Transform CloneClassButton(Transform template, string name, string className, Sprite sprite, ClassSelectMenu menu)
    {
        Transform existing = template.parent.Find(name);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        GameObject clone = Object.Instantiate(template.gameObject, template.parent);
        clone.name = name;
        var image = clone.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        ((RectTransform)clone.transform).sizeDelta = new Vector2(20f, 20f);

        var label = clone.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) label.text = className;

        var button = clone.GetComponent<Button>();
        while (button.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(button.onClick, 0);
        UnityEventTools.AddStringPersistentListener(button.onClick, menu.SelectClass, className);
        return clone.transform;
    }

    static TextMeshProUGUI FindOrCreateText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.22f, 0.13f, 0.08f);
        text.raycastTarget = false;
        return text;
    }

    static LevelSelectMenu BuildLevelSelect(Transform classPanel)
    {
        Transform canvas = classPanel.parent;
        Transform old = canvas.Find("LevelSelectSubmenuBackground");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // Same paper background as the class panel.
        var panel = new GameObject("LevelSelectSubmenuBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.layer = classPanel.gameObject.layer;
        panel.transform.SetParent(canvas, false);
        var panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = panelRect.offsetMax = Vector2.zero;
        var classImage = classPanel.GetComponent<Image>();
        var panelImage = panel.GetComponent<Image>();
        panelImage.sprite = classImage.sprite;
        panelImage.type = classImage.type;
        panelImage.color = classImage.color;

        var title = FindOrCreateText(panel.transform, "Title", new Vector2(0f, 380f), new Vector2(1200f, 120f), 80f);
        title.text = "Choose a level";

        var menu = panel.AddComponent<LevelSelectMenu>();
        var menuSo = new SerializedObject(menu);
        SerializedProperty entries = menuSo.FindProperty("levels");
        entries.arraySize = Levels.Length;

        for (int i = 0; i < Levels.Length; i++)
        {
            Button button = CreateMenuButton(panel.transform, "Level" + (i + 1) + "btn", new Vector2(0f, 170f - i * 190f), new Vector2(1000f, 160f));
            UnityEventTools.AddIntPersistentListener(button.onClick, menu.PlayLevel, i);

            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("displayName").stringValue = Levels[i].name;
            entry.FindPropertyRelative("sceneName").stringValue = Levels[i].scene;
            entry.FindPropertyRelative("description").stringValue = Levels[i].description;
            entry.FindPropertyRelative("button").objectReferenceValue = button;
            button.GetComponentInChildren<TextMeshProUGUI>().text = Levels[i].name + "\n<size=70%>" + Levels[i].description + "</size>";
        }

        Button back = CreateMenuButton(panel.transform, "Backbtn", new Vector2(0f, -420f), new Vector2(400f, 110f));
        back.GetComponentInChildren<TextMeshProUGUI>().text = "Back";
        UnityEventTools.AddVoidPersistentListener(back.onClick, menu.Back);

        menuSo.FindProperty("classSelectPanel").objectReferenceValue = classPanel.gameObject;
        menuSo.FindProperty("backButton").objectReferenceValue = back.gameObject;
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        // Wire explicit vertical navigation for gamepads.
        var buttons = panel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            var navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i - 1 + buttons.Length) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };
            buttons[i].navigation = navigation;
        }

        panel.SetActive(false);
        return menu;
    }

    static Button CreateMenuButton(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.color = new Color(0.35f, 0.22f, 0.14f, 0.9f);
        var button = go.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.85f, 0.55f);
        colors.selectedColor = new Color(1f, 0.85f, 0.55f);
        colors.pressedColor = new Color(0.8f, 0.6f, 0.4f);
        button.colors = colors;

        var labelGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.layer = go.layer;
        labelGo.transform.SetParent(go.transform, false);
        var labelRect = (RectTransform)labelGo.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(20f, 10f);
        labelRect.offsetMax = new Vector2(-20f, -10f);
        var label = labelGo.GetComponent<TextMeshProUGUI>();
        label.fontSize = 48f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.95f, 0.85f);
        label.raycastTarget = false;
        return button;
    }

    #endregion
}
#endif
