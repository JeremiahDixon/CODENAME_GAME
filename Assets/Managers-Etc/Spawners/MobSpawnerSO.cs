using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A level's spawn timeline. Waves set the steady stream of enemies (who, how many on screen, how fast);
/// each wave lasts until the next one starts. Events are one-off set pieces layered on top (swarms,
/// rings, rushes, elites). The boss arrives at <see cref="BossSpawnTime"/>.
/// </summary>
[CreateAssetMenu(fileName = "MobSpawnerSO", menuName = "Scriptable Objects/MobSpawnerSO")]
public class MobSpawnerSO : ScriptableObject
{
    [Tooltip("The steady stream, in start-time order. Each wave runs until the next one starts.")]
    [SerializeField] List<Wave> waves = new List<Wave>();

    [Tooltip("One-off set pieces on top of the waves.")]
    [SerializeField] List<SpawnEvent> events = new List<SpawnEvent>();

    [Tooltip("This level's boss. The Crossed Bell candle can swap in another level's.")]
    [SerializeField] GameObject[] bossPrefabs = new GameObject[0];

    [Tooltip("How enemy health and damage grow over the run. Empty = built-in defaults.")]
    [SerializeField] EnemyScalingSO scaling;

    [Tooltip("Seconds of play time before the boss phase starts (regular spawns stop and the boss arrives).")]
    [Min(1f)] [SerializeField] float bossSpawnTime = 600f;

    [Tooltip("Copies of each enemy made when the level loads. Pools grow past this if needed.")]
    [Min(0)] [SerializeField] int poolPrewarm = 20;

    public IReadOnlyList<Wave> Waves => waves;
    public IReadOnlyList<SpawnEvent> Events => events;
    public IReadOnlyList<GameObject> BossPrefabs => bossPrefabs;
    public EnemyScalingSO Scaling => scaling;
    public float BossSpawnTime => bossSpawnTime;
    public int PoolPrewarm => poolPrewarm;

    /// <summary>Index of the wave running at <paramref name="playTime"/>, or -1 before the first.</summary>
    public int GetWaveIndex(float playTime)
    {
        int index = -1;
        for (int i = 0; i < waves.Count; i++)
        {
            if (playTime >= waves[i].startTime) index = i;
        }
        return index;
    }

    /// <summary>Every enemy prefab this level can spawn outside the boss phase.</summary>
    public IEnumerable<GameObject> RegularPrefabs()
    {
        var seen = new HashSet<GameObject>();
        foreach (Wave wave in waves)
            foreach (WaveEnemy entry in wave.enemies)
                if (entry.prefab != null && seen.Add(entry.prefab)) yield return entry.prefab;
        foreach (SpawnEvent ev in events)
            if (ev.prefab != null && seen.Add(ev.prefab)) yield return ev.prefab;
    }

    void OnValidate()
    {
        waves.Sort((a, b) => a.startTime.CompareTo(b.startTime));
        events.Sort((a, b) => a.time.CompareTo(b.time));
    }

#if UNITY_EDITOR
    /// <summary>Editor only: replaces the timeline (used by the Wave Timeline builder).</summary>
    public void EditorSetTimeline(List<Wave> newWaves, List<SpawnEvent> newEvents, GameObject[] bosses)
    {
        waves = newWaves;
        events = newEvents;
        if (bosses != null) bossPrefabs = bosses;
        OnValidate();
    }
#endif
}

[Serializable]
public class Wave
{
    [Tooltip("Shown in the F1 dev overlay only.")]
    public string name;
    [Tooltip("Seconds of play time when this wave takes over.")]
    public float startTime;
    public List<WaveEnemy> enemies = new List<WaveEnemy>();
    [Tooltip("If fewer enemies than this are alive, the spawner refills quickly. Killing fast doesn't empty the screen.")]
    [Min(0)] public int minAlive = 15;
    [Tooltip("Seconds between extra spawns once the minimum is met.")]
    [Min(0.05f)] public float spawnInterval = 1f;
    [Tooltip("No regular spawns while this many enemies are alive.")]
    [Min(1)] public int maxAlive = 120;
}

[Serializable]
public class WaveEnemy
{
    public GameObject prefab;
    [Min(0f)] public float weight = 1f;

    public WaveEnemy() { }
    public WaveEnemy(GameObject prefab, float weight = 1f) { this.prefab = prefab; this.weight = weight; }
}

public enum SpawnEventType
{
    /// <summary>A fast stream of one enemy type crossing the screen in a straight line. Warned.</summary>
    Swarm = 0,
    /// <summary>A circle of enemies around the player that closes in. Warned.</summary>
    Ring = 1,
    /// <summary>A burst of one enemy type from one side, which then chases normally.</summary>
    Rush = 2,
    /// <summary>One big, tough enemy that pays out a lot of XP and a guaranteed drop.</summary>
    Elite = 3,
}

public enum SpawnSide { Random = 0, Left = 1, Right = 2, Top = 3, Bottom = 4 }

[Serializable]
public class SpawnEvent
{
    [Tooltip("Shown in the F1 dev overlay only.")]
    public string name;
    public SpawnEventType type;
    [Tooltip("Seconds of play time when it happens. Swarms and rings are announced a couple of seconds earlier.")]
    public float time;
    [Range(0f, 1f)] [Tooltip("Chance it happens at all, rolled once per run.")]
    public float chance = 1f;
    public GameObject prefab;
    [Tooltip("Enemies in the swarm, ring or rush (ignored by Elite).")]
    [Min(1)] public int count = 20;
    [Tooltip("Where swarms and rushes come from.")]
    public SpawnSide side = SpawnSide.Random;
    [Tooltip("Swarm: seconds the stream lasts. Ring: seconds the circle takes to close.")]
    [Min(0.1f)] public float duration = 3f;
    [Tooltip("Swarm: movement speed in units/second.")]
    [Min(0.1f)] public float speed = 6f;
    [Tooltip("Elite: health multiplier on top of normal scaling.")]
    [Min(1f)] public float eliteHealth = 25f;
    [Tooltip("Elite: XP and score multiplier.")]
    [Min(1f)] public float eliteReward = 20f;
}
