using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Authors the default wave timelines for the three levels (Dark Forest, Heat, Crimson Crypt).
/// "Build" only fills spawner assets whose timeline is empty, so it never overwrites tuning;
/// "Rebuild (overwrite)" resets all three to these defaults.
/// </summary>
public static class WaveTimelineBuilder
{
    const string DIR = "Assets/Managers-Etc/Spawners/ScriptableObjects/";

    // Roster
    const string RED_MUSHROOM = "Assets/Enemies/Mushrooms/RedMushroom.prefab";
    const string PURPLE_MUSHROOM = "Assets/Enemies/Mushrooms/PurpleMushroom.prefab";
    const string BASIC_SLIME = "Assets/Enemies/Slime/RegularSlime/Prefabs/BasicSlime.prefab";
    const string ADVANCED_SLIME = "Assets/Enemies/Slime/RegularSlime/Prefabs/AdvancedSlime.prefab";
    const string BASIC_SKULL = "Assets/Enemies/Skull/Prefabs/BasicSkull.prefab";
    const string INTERMEDIATE_SKULL = "Assets/Enemies/Skull/Prefabs/IntermediateSkull.prefab";
    const string ADVANCED_SKULL = "Assets/Enemies/Skull/Prefabs/AdvancedSkull.prefab";
    const string WITCH = "Assets/Enemies/Witch/BasicWitchFixed.prefab";
    const string BAT = "Assets/Enemies/NewEnemies/VampireBat.prefab";
    const string CUBE_SLIME = "Assets/Enemies/NewEnemies/CubeSlime.prefab";
    const string FLAMING_SKULL = "Assets/Enemies/NewEnemies/FlamingSkull.prefab";
    const string GHAST = "Assets/Enemies/NewEnemies/Ghast.prefab";
    const string BRAINLING = "Assets/Enemies/NewEnemies/Brainling.prefab";

    const string MUSHROOM_BOSS = "Assets/Enemies/Bosses/MushroomBoss/PurpleMushroomBoss.prefab";
    const string AIR_BOSS = "Assets/Enemies/Bosses/AirBoss/AirBoss.prefab";
    const string VLADRIC = "Assets/Enemies/Bosses/VampireLord/CountVladric.prefab";

    [MenuItem("Tools/CODENAME/Build Wave Timelines")]
    static void Build() => Run(overwrite: false);

    [MenuItem("Tools/CODENAME/Rebuild Wave Timelines (overwrite)")]
    static void Rebuild()
    {
        if (EditorUtility.DisplayDialog("Rebuild wave timelines",
            "Reset the Dark Forest, Heat and Crypt spawn timelines to the defaults? Tuning in those assets is lost.", "Rebuild", "Cancel"))
            Run(overwrite: true);
    }

    public static void Run(bool overwrite)
    {
        int built = 0;
        built += Apply("DarkForestSpawner", overwrite, DarkForest);
        built += Apply("HeatSpawner", overwrite, Heat);
        built += Apply("CryptSpawner", overwrite, Crypt);
        AssetDatabase.SaveAssets();
        Debug.Log($"Wave timelines: built {built} (assets that already had a timeline were left alone{(overwrite ? "; overwrite on" : "")}).");
    }

    delegate GameObject[] Author(List<Wave> waves, List<SpawnEvent> events);

    static int Apply(string assetName, bool overwrite, Author author)
    {
        var so = AssetDatabase.LoadAssetAtPath<MobSpawnerSO>(DIR + assetName + ".asset");
        if (so == null) { Debug.LogWarning($"Wave timelines: {assetName} not found."); return 0; }
        if (!overwrite && so.Waves.Count > 0 && so.BossPrefabs.Count > 0) return 0;

        var waves = new List<Wave>();
        var events = new List<SpawnEvent>();
        GameObject[] bosses = author(waves, events);
        so.EditorSetTimeline(waves, events, bosses);
        EditorUtility.SetDirty(so);
        return 1;
    }

    // ---------------------------------------------------------------- Dark Forest: mushrooms and slimes

    static GameObject[] DarkForest(List<Wave> w, List<SpawnEvent> e)
    {
        w.Add(W("Sprouts", 0, 12, 0.8f, 40, RED_MUSHROOM, 1, BASIC_SLIME, 3));
        w.Add(W("Slime trickle", 45, 20, 0.7f, 50, BASIC_SLIME, 3, BASIC_SKULL, 1, RED_MUSHROOM, 1));
        w.Add(W("Purple patch", 90, 28, 0.6f, 60, PURPLE_MUSHROOM, 1, RED_MUSHROOM, 2, WITCH, 0.3f));
        w.Add(W("Ooze", 150, 36, 0.55f, 70, ADVANCED_SLIME, 1, BASIC_SLIME, 3));
        w.Add(W("Witching hour", 210, 44, 0.5f, 80, WITCH, 1, PURPLE_MUSHROOM, 2, BASIC_SKULL, 2));
        w.Add(W("Skull night", 270, 70, 0.3f, 110, BASIC_SKULL, 1));
        w.Add(W("Fungal bloom", 330, 60, 0.4f, 100, RED_MUSHROOM, 3, PURPLE_MUSHROOM, 3, ADVANCED_SLIME, 1));
        w.Add(W("The big ooze", 390, 68, 0.4f, 110, ADVANCED_SLIME, 3, PURPLE_MUSHROOM, 1));
        w.Add(W("Whole forest", 450, 76, 0.35f, 120, RED_MUSHROOM, 2, PURPLE_MUSHROOM, 2, BASIC_SLIME, 2, ADVANCED_SLIME, 1, BASIC_SKULL, 2, WITCH, 0.6f));
        w.Add(W("Purple tide", 510, 95, 0.3f, 140, PURPLE_MUSHROOM, 1));
        w.Add(W("Last stand", 555, 95, 0.3f, 140, PURPLE_MUSHROOM, 3, ADVANCED_SLIME, 2, WITCH, 1));

        e.Add(Rush("Mushroom rush", 75, RED_MUSHROOM, 12));
        e.Add(Swarm("Skull swarm", 120, BASIC_SKULL, 30, 4f, 5.5f));
        e.Add(Elite("Elite slime", 180, ADVANCED_SLIME));
        e.Add(Ring("Purple ring", 240, PURPLE_MUSHROOM, 20, 4f));
        e.Add(Swarm("Slime stampede", 300, BASIC_SLIME, 40, 4f, 5f));
        e.Add(Elite("Elite mushroom", 360, PURPLE_MUSHROOM));
        e.Add(Ring("Red ring", 405, RED_MUSHROOM, 28, 4f));
        e.Add(Rush("Ooze rush", 435, ADVANCED_SLIME, 8));
        e.Add(Swarm("Skull storm", 480, BASIC_SKULL, 50, 5f, 6f));
        e.Add(Elite("Elite witch", 525, WITCH));
        e.Add(Ring("Final ring", 570, PURPLE_MUSHROOM, 32, 4f));
        return Prefabs(MUSHROOM_BOSS);
    }

    // ---------------------------------------------------------------- Heat: skulls, slimes and fire

    static GameObject[] Heat(List<Wave> w, List<SpawnEvent> e)
    {
        w.Add(W("Warm-up", 0, 12, 0.8f, 40, BASIC_SLIME, 2, BASIC_SKULL, 2));
        w.Add(W("Bone dry", 45, 20, 0.7f, 50, BASIC_SKULL, 3, INTERMEDIATE_SKULL, 1));
        w.Add(W("Embers", 90, 28, 0.6f, 60, FLAMING_SKULL, 1, BASIC_SKULL, 3));
        w.Add(W("Hardened skulls", 150, 36, 0.55f, 70, INTERMEDIATE_SKULL, 1));
        w.Add(W("Melt", 210, 44, 0.5f, 80, ADVANCED_SLIME, 1, BASIC_SLIME, 2));
        w.Add(W("Wildfire", 270, 52, 0.45f, 90, FLAMING_SKULL, 1));
        w.Add(W("Kiln", 330, 60, 0.4f, 100, INTERMEDIATE_SKULL, 2, ADVANCED_SLIME, 1, BASIC_SKULL, 2));
        w.Add(W("Slime flood", 390, 85, 0.3f, 130, BASIC_SLIME, 1));
        w.Add(W("Furnace", 450, 76, 0.35f, 120, INTERMEDIATE_SKULL, 2, FLAMING_SKULL, 1, ADVANCED_SLIME, 1));
        w.Add(W("Inferno", 510, 85, 0.3f, 130, BASIC_SKULL, 2, INTERMEDIATE_SKULL, 2, FLAMING_SKULL, 1, BASIC_SLIME, 1, ADVANCED_SLIME, 1));
        w.Add(W("Last stand", 555, 95, 0.3f, 140, INTERMEDIATE_SKULL, 3, FLAMING_SKULL, 1));

        e.Add(Rush("Slime rush", 75, BASIC_SLIME, 14));
        e.Add(Swarm("Ember swarm", 120, FLAMING_SKULL, 24, 4f, 5.5f));
        e.Add(Elite("Elite skull", 180, INTERMEDIATE_SKULL));
        e.Add(Ring("Slime ring", 240, BASIC_SLIME, 24, 4f));
        e.Add(Swarm("Skull swarm", 300, BASIC_SKULL, 40, 4f, 6f));
        e.Add(Elite("Elite slime", 360, ADVANCED_SLIME));
        e.Add(Ring("Skull ring", 420, INTERMEDIATE_SKULL, 24, 4f));
        e.Add(Rush("Ooze rush", 450, ADVANCED_SLIME, 8));
        e.Add(Swarm("Firestorm", 480, FLAMING_SKULL, 40, 5f, 6f));
        e.Add(Elite("Elite skull", 525, INTERMEDIATE_SKULL));
        e.Add(Ring("Ring of fire", 570, FLAMING_SKULL, 24, 4.5f));
        return Prefabs(AIR_BOSS);
    }

    // ---------------------------------------------------------------- Crimson Crypt: bats, ghasts and the dead

    static GameObject[] Crypt(List<Wave> w, List<SpawnEvent> e)
    {
        w.Add(W("Restless dead", 0, 12, 0.8f, 40, BASIC_SKULL, 3, CUBE_SLIME, 1));
        w.Add(W("Crawling things", 45, 20, 0.7f, 50, BASIC_SKULL, 2, CUBE_SLIME, 2, BRAINLING, 1));
        w.Add(W("Bat flight", 90, 40, 0.4f, 70, BAT, 1));
        w.Add(W("Coven", 150, 36, 0.55f, 70, WITCH, 1, BASIC_SKULL, 3));
        w.Add(W("Haunting", 210, 44, 0.5f, 80, GHAST, 2, CUBE_SLIME, 2));
        w.Add(W("Burning bones", 270, 52, 0.45f, 90, FLAMING_SKULL, 2, ADVANCED_SKULL, 1));
        w.Add(W("Night flyers", 330, 60, 0.4f, 100, BAT, 3, GHAST, 1));
        w.Add(W("Mind and bone", 390, 68, 0.4f, 110, BRAINLING, 2, ADVANCED_SKULL, 2, WITCH, 1));
        w.Add(W("Cube plague", 450, 65, 0.4f, 110, CUBE_SLIME, 1));
        w.Add(W("The whole crypt", 510, 85, 0.3f, 130, BAT, 2, GHAST, 2, BASIC_SKULL, 2, ADVANCED_SKULL, 1, FLAMING_SKULL, 1, BRAINLING, 1, WITCH, 0.6f));
        w.Add(W("Last stand", 555, 95, 0.3f, 140, BAT, 2, GHAST, 2, ADVANCED_SKULL, 2));

        e.Add(Rush("Skull rush", 60, BASIC_SKULL, 14));
        e.Add(Swarm("Bat swarm", 120, BAT, 40, 4f, 6.5f));
        e.Add(Elite("Elite skull", 180, ADVANCED_SKULL));
        e.Add(Ring("Ghast ring", 240, GHAST, 24, 4.5f));
        e.Add(Swarm("Flaming skulls", 300, FLAMING_SKULL, 30, 4f, 5.5f));
        e.Add(Elite("Elite ghast", 360, GHAST));
        e.Add(Ring("Cube ring", 390, CUBE_SLIME, 20, 4.5f));
        e.Add(Rush("Brainling rush", 435, BRAINLING, 10));
        e.Add(Swarm("Bat storm", 480, BAT, 60, 5f, 7f));
        e.Add(Elite("Elite skull", 525, ADVANCED_SKULL));
        e.Add(Ring("Final ring", 570, GHAST, 32, 4.5f));
        return Prefabs(VLADRIC);
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A wave; <paramref name="mix"/> is pairs of prefab path and weight.</summary>
    static Wave W(string name, float start, int minAlive, float interval, int maxAlive, params object[] mix)
    {
        var wave = new Wave { name = name, startTime = start, minAlive = minAlive, spawnInterval = interval, maxAlive = maxAlive };
        for (int i = 0; i + 1 < mix.Length; i += 2)
        {
            GameObject prefab = Load((string)mix[i]);
            if (prefab != null) wave.enemies.Add(new WaveEnemy(prefab, System.Convert.ToSingle(mix[i + 1])));
        }
        return wave;
    }

    static SpawnEvent Swarm(string name, float time, string prefab, int count, float duration, float speed) =>
        new SpawnEvent { name = name, type = SpawnEventType.Swarm, time = time, prefab = Load(prefab), count = count, duration = duration, speed = speed };

    static SpawnEvent Ring(string name, float time, string prefab, int count, float closeSeconds) =>
        new SpawnEvent { name = name, type = SpawnEventType.Ring, time = time, prefab = Load(prefab), count = count, duration = closeSeconds };

    static SpawnEvent Rush(string name, float time, string prefab, int count) =>
        new SpawnEvent { name = name, type = SpawnEventType.Rush, time = time, prefab = Load(prefab), count = count };

    static SpawnEvent Elite(string name, float time, string prefab) =>
        new SpawnEvent { name = name, type = SpawnEventType.Elite, time = time, prefab = Load(prefab), eliteHealth = 25f, eliteReward = 20f };

    static GameObject[] Prefabs(params string[] paths)
    {
        var list = new List<GameObject>();
        foreach (string path in paths) { GameObject prefab = Load(path); if (prefab != null) list.Add(prefab); }
        return list.ToArray();
    }

    static GameObject Load(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) Debug.LogWarning("Wave timelines: missing prefab " + path);
        return prefab;
    }
}
