using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns pooled enemies just off-screen according to a MobSpawnerSO, ramps difficulty with play
/// time (spawn rates here, enemy health/damage through EnemyScaling), and starts the boss phase once
/// play time reaches the level's boss spawn time.
/// </summary>
public class MobSpawner : MonoBehaviour, IEnemyPool
{
    [SerializeField] MobSpawnerSO spawnerSo;
    [SerializeField] LayerMask enemyLayer;
    [Tooltip("Enemies won't spawn this close to another enemy.")]
    [SerializeField] float canSpawnRadius;

    class Tier
    {
        public SpawnTier Config;
        public readonly List<Enemy> Available = new List<Enemy>();
        public float Timer;
        public float Interval;
    }

    readonly Dictionary<EnemyLevel, Tier> tiers = new Dictionary<EnemyLevel, Tier>();
    readonly Dictionary<Enemy, Tier> owningTier = new Dictionary<Enemy, Tier>();
    readonly List<Enemy> spawned = new List<Enemy>();

    float playTime;
    int difficultyStage = -1;
    bool bossPhase;

    void OnEnable()
    {
        GameEvents.BossPhaseStarted += SpawnBoss;
    }

    void OnDisable()
    {
        GameEvents.BossPhaseStarted -= SpawnBoss;
    }

    void Awake()
    {
        EnemyScaling.Begin(spawnerSo.Scaling);
    }

    void Start()
    {
        IPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;

        // Instantiate under an inactive parent so pooled enemies don't run Awake/OnEnable until they
        // are actually spawned (bosses announce themselves in OnEnable).
        var warmup = new GameObject("Enemy pool warmup");
        warmup.SetActive(false);

        foreach (SpawnTier config in spawnerSo.Tiers)
        {
            if (tiers.ContainsKey(config.level))
            {
                Debug.LogWarning($"{spawnerSo.name} has more than one {config.level} tier; ignoring the extra one.", spawnerSo);
                continue;
            }

            var tier = new Tier { Config = config, Timer = config.initialDelay, Interval = config.interval / SpawnRate };
            tiers.Add(config.level, tier);

            GameObject[] prefabs = config.level == EnemyLevel.Legendary ? BossPrefabs(config.prefabs) : config.prefabs;
            foreach (GameObject prefab in prefabs)
            {
                for (int i = 0; i < config.poolSizePerPrefab; i++)
                {
                    GameObject instance = Instantiate(prefab, transform.position, transform.rotation, warmup.transform);
                    instance.SetActive(false);
                    instance.transform.SetParent(null, worldPositionStays: true);
                    Enemy enemy = instance.GetComponent<Enemy>();
                    enemy.Init(this, player);
                    owningTier.Add(enemy, tier);
                    tier.Available.Add(enemy);
                }
            }
        }

        Destroy(warmup);
    }

    void Update()
    {
        if (!GameManager.IsPlaying || bossPhase) return;

        playTime += Time.deltaTime;
        EnemyScaling.SetPlayTime(playTime);
        ApplyDifficulty();
        if (playTime >= BossSpawnTime)
        {
            // Listeners (this spawner's SpawnBoss, the camera lock, ...) react to the event.
            GameEvents.RaiseBossPhaseStarted();
            return;
        }
        if (DevCheats.SpawningPaused) return;

        foreach (Tier tier in tiers.Values)
        {
            if (!tier.Config.spawnOnTimer) continue;

            if (tier.Timer <= 0)
            {
                Enemy enemy = TakeRandom(tier);
                if (enemy != null) TrySpawn(enemy);
                tier.Timer = tier.Interval;
            }
            else
            {
                tier.Timer -= Time.deltaTime;
            }
        }
    }

    void ApplyDifficulty()
    {
        int stage = spawnerSo.GetDifficultyStageIndex(playTime);
        if (stage == difficultyStage) return;
        difficultyStage = stage;

        foreach (TierInterval entry in spawnerSo.Difficulty[stage].intervals)
        {
            if (tiers.TryGetValue(entry.level, out Tier tier)) tier.Interval = entry.interval / SpawnRate;
        }
    }

    /// <summary>Spawn rate from the run's candle (Hungry Wax): 1.4 = 40% more spawns.</summary>
    static float SpawnRate => Mathf.Max(0.1f, RunSession.Modifiers.spawnRate);

    /// <summary>
    /// The boss tier's prefabs, or with the Crossed Bell burning, one boss from another level
    /// (ReliquaryConfig.bossPool, minus this level's own bosses).
    /// </summary>
    static GameObject[] BossPrefabs(GameObject[] own)
    {
        if (!RunSession.Modifiers.bossSwap) return own;
        var choices = new List<GameObject>();
        foreach (GameObject prefab in Reliquary.Config.bossPool)
            if (prefab != null && System.Array.IndexOf(own, prefab) < 0 && prefab.GetComponent<Boss>() != null) choices.Add(prefab);
        if (choices.Count == 0) return own;
        return new[] { choices[Random.Range(0, choices.Count)] };
    }

    Enemy TakeRandom(Tier tier)
    {
        if (tier.Available.Count == 0) return null;

        int index = Random.Range(0, tier.Available.Count);
        Enemy enemy = tier.Available[index];
        tier.Available.RemoveAt(index);
        spawned.Add(enemy);
        return enemy;
    }

    void TrySpawn(Enemy enemy)
    {
        Vector3 position = RandomPointJustOffscreen();
        if (Physics2D.OverlapCircle(position, canSpawnRadius, enemyLayer) != null)
        {
            Release(enemy);
            return;
        }
        enemy.transform.position = position;
        enemy.gameObject.SetActive(true);
    }

    static Vector3 RandomPointJustOffscreen()
    {
        Vector3 viewport;
        switch (Random.Range(0, 4))
        {
            case 0: viewport = new Vector3(Random.Range(0f, 1f), Random.Range(1.01f, 1.05f), 0); break;   // top
            case 1: viewport = new Vector3(Random.Range(1.01f, 1.05f), Random.Range(0f, 1f), 0); break;   // right
            case 2: viewport = new Vector3(Random.Range(0f, 1f), Random.Range(-0.05f, 0f), 0); break;     // bottom
            default: viewport = new Vector3(Random.Range(-0.05f, 0f), Random.Range(0f, 1f), 0); break;   // left
        }
        Vector3 world = Camera.main.ViewportToWorldPoint(viewport);
        world.z = 0;
        return world;
    }

    public void Release(Enemy enemy)
    {
        enemy.gameObject.SetActive(false);
        spawned.Remove(enemy);

        if (owningTier.TryGetValue(enemy, out Tier tier))
        {
            if (!tier.Available.Contains(enemy)) tier.Available.Add(enemy);
        }
        else
        {
            Debug.LogWarning($"{enemy.name} was released to a spawner that doesn't own it.", enemy);
        }
    }

    public void Respawn(Enemy enemy) => TrySpawn(enemy);

    #region Dev tools

    /// <summary>Seconds of play time this run (drives spawn rates and enemy scaling).</summary>
    public float PlayTime => playTime;
    public bool IsBossPhase => bossPhase;
    /// <summary>Play time at which the boss phase starts.</summary>
    public float BossSpawnTime => RunSession.Modifiers.bossTime > 0f ? RunSession.Modifiers.bossTime : spawnerSo.BossSpawnTime;
    /// <summary>Seconds of play time left before the boss phase (0 once it has started).</summary>
    public float TimeUntilBoss => bossPhase ? 0f : Mathf.Max(0f, BossSpawnTime - playTime);
    public int ActiveEnemyCount => spawned.Count;

    /// <summary>Jumps play time forward (or back), updating spawn rates and enemy scaling immediately.
    /// Jumping to or past the boss time starts the boss phase on the next frame.</summary>
    public void DevAddPlayTime(float seconds)
    {
        if (bossPhase) return;
        playTime = Mathf.Max(0f, playTime + seconds);
        EnemyScaling.SetPlayTime(playTime);
        ApplyDifficulty();
    }

    /// <summary>Spawns one enemy from the given tier right away (ignores its timer).</summary>
    public bool DevSpawn(EnemyLevel level)
    {
        if (bossPhase || !tiers.TryGetValue(level, out Tier tier)) return false;
        Enemy enemy = TakeRandom(tier);
        if (enemy == null) return false;
        TrySpawn(enemy);
        return enemy.gameObject.activeSelf;
    }

    public IEnumerable<EnemyLevel> DevTierLevels => tiers.Keys;

    #endregion

    void SpawnBoss()
    {
        if (bossPhase) return;
        bossPhase = true;
        EnemyScaling.EnterBossPhase();
        DespawnAll();

        if (!tiers.TryGetValue(EnemyLevel.Legendary, out Tier bossTier) || bossTier.Available.Count == 0)
        {
            Debug.LogWarning("Boss phase started but there is no legendary enemy to spawn.", this);
            return;
        }

        Enemy boss = bossTier.Available[0];
        bossTier.Available.RemoveAt(0);
        spawned.Add(boss);
        Vector3 position = Camera.main.ViewportToWorldPoint(new Vector3(Random.Range(0.75f, 1f), Random.Range(1.01f, 1.05f), 0));
        position.z = 0;
        boss.transform.position = position;
        boss.gameObject.SetActive(true);
    }

    void DespawnAll()
    {
        foreach (Enemy enemy in spawned.ToArray()) Release(enemy);
    }
}
