using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Spawner configuration for a level: which enemies spawn, how often, and how that ramps up over time.</summary>
[CreateAssetMenu(fileName = "MobSpawnerSO", menuName = "Scriptable Objects/MobSpawnerSO")]
public class MobSpawnerSO : ScriptableObject
{
    [SerializeField] List<SpawnTier> tiers = new List<SpawnTier>();

    [Tooltip("Spawn interval overrides by play time. The last stage whose start time has passed is used.")]
    [SerializeField] List<DifficultyStage> difficulty = new List<DifficultyStage>();

    [Tooltip("How enemy health and damage grow over the run. Empty = built-in defaults.")]
    [SerializeField] EnemyScalingSO scaling;

    [Tooltip("Seconds of play time before the boss phase starts (regular spawns stop and the boss arrives).")]
    [Min(1f)] [SerializeField] float bossSpawnTime = 900f;

    public IReadOnlyList<SpawnTier> Tiers => tiers;
    public EnemyScalingSO Scaling => scaling;
    public float BossSpawnTime => bossSpawnTime;
    public IReadOnlyList<DifficultyStage> Difficulty => difficulty;

    /// <summary>Index of the difficulty stage active at <paramref name="playTime"/>, or -1 if none has started.</summary>
    public int GetDifficultyStageIndex(float playTime)
    {
        int index = -1;
        for (int i = 0; i < difficulty.Count; i++)
        {
            if (playTime >= difficulty[i].startTime) index = i;
        }
        return index;
    }

    void OnValidate()
    {
        difficulty.Sort((a, b) => a.startTime.CompareTo(b.startTime));
    }
}

[Serializable]
public class SpawnTier
{
    public EnemyLevel level;
    public GameObject[] prefabs;
    [Min(0)] public int poolSizePerPrefab = 30;
    [Tooltip("Spawn this tier on a timer. Turn off for bosses, which spawn when the boss phase starts.")]
    public bool spawnOnTimer = true;
    [Tooltip("Seconds before the first spawn.")]
    public float initialDelay;
    [Tooltip("Seconds between spawns, until a difficulty stage overrides it.")]
    public float interval = 1f;
}

[Serializable]
public class DifficultyStage
{
    [Tooltip("Seconds of play time after which this stage applies.")]
    public float startTime;
    public List<TierInterval> intervals = new List<TierInterval>();
}

[Serializable]
public struct TierInterval
{
    public EnemyLevel level;
    public float interval;
}
