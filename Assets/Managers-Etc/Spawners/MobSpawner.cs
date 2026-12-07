using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs a level's spawn timeline (MobSpawnerSO): the current wave keeps the screen topped up with its
/// enemies, scheduled events (swarms, rings, rushes, elites) fire on top, and the boss phase starts at
/// the level's boss time. Enemies are pooled per prefab and spawn just off-screen.
/// </summary>
public class MobSpawner : MonoBehaviour, IEnemyPool
{
    /// <summary>Seconds between spawns while below a wave's minimum (fast top-up).</summary>
    const float REFILL_INTERVAL = 0.05f;
    const int MAX_SPAWNS_PER_FRAME = 4;
    /// <summary>How long before a swarm or ring the warning appears.</summary>
    const float WARNING_LEAD = 2.5f;
    /// <summary>Elites are this much bigger.</summary>
    const float ELITE_SIZE = 1.6f;
    /// <summary>A ring closes to this fraction of its radius before its enemies start chasing normally.</summary>
    const float RING_CLOSE_TO = 0.3f;
    const float RUSH_STAGGER = 0.6f;

    [SerializeField] MobSpawnerSO spawnerSo;
    [SerializeField] LayerMask enemyLayer;
    [Tooltip("Regular spawns avoid points this close to another enemy.")]
    [SerializeField] float canSpawnRadius;

    class Pool
    {
        public GameObject Prefab;
        public readonly List<Enemy> Available = new List<Enemy>();
    }

    class EventState
    {
        public SpawnEvent Config;
        public bool Decided;   // chance rolled (and warning shown, for warned types)
        public bool Happens;
        public bool Done;
        public SpawnSide Side;
    }

    readonly Dictionary<GameObject, Pool> pools = new Dictionary<GameObject, Pool>();
    readonly Dictionary<Enemy, Pool> owningPool = new Dictionary<Enemy, Pool>();
    readonly List<Enemy> spawned = new List<Enemy>();
    readonly List<EventState> events = new List<EventState>();

    IPlayer player;
    GameObject bossPrefab;
    Transform holder;   // inactive parent new instances are created under, so they don't Awake early
    float playTime;
    int waveIndex = -1;
    float streamTimer;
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
        player = GameManager.Instance != null ? GameManager.Instance.Player : null;

        var holderGo = new GameObject("Enemy pool (inactive)");
        holderGo.SetActive(false);
        holder = holderGo.transform;

        foreach (GameObject prefab in spawnerSo.RegularPrefabs()) Prewarm(prefab, spawnerSo.PoolPrewarm);

        bossPrefab = PickBoss();
        if (bossPrefab != null) Prewarm(bossPrefab, 1);

        foreach (SpawnEvent ev in spawnerSo.Events)
            if (ev.prefab != null) events.Add(new EventState { Config = ev });
    }

    void Update()
    {
        if (!GameManager.IsPlaying || bossPhase) return;

        playTime += Time.deltaTime;
        EnemyScaling.SetPlayTime(playTime);
        waveIndex = spawnerSo.GetWaveIndex(playTime);
        if (playTime >= BossSpawnTime)
        {
            // Listeners (this spawner's SpawnBoss, the camera lock, ...) react to the event.
            GameEvents.RaiseBossPhaseStarted();
            return;
        }
        if (DevCheats.SpawningPaused) return;

        UpdateStream();
        UpdateEvents();
    }

    /// <summary>Spawn rate from the run's candle (Hungry Wax): 1.4 = 40% more enemies.</summary>
    static float SpawnRate => Mathf.Max(0.1f, RunSession.Modifiers.spawnRate);

    Wave CurrentWave => waveIndex >= 0 ? spawnerSo.Waves[waveIndex] : null;

    #region Waves

    void UpdateStream()
    {
        Wave wave = CurrentWave;
        if (wave == null || wave.enemies.Count == 0) return;

        int min = Mathf.RoundToInt(wave.minAlive * SpawnRate);
        int max = Mathf.Max(min, Mathf.RoundToInt(wave.maxAlive * SpawnRate));

        streamTimer -= Time.deltaTime;
        for (int i = 0; i < MAX_SPAWNS_PER_FRAME && streamTimer <= 0f; i++)
        {
            int alive = spawned.Count;
            if (alive >= max) { streamTimer = 0f; return; }
            SpawnStream(PickWeighted(wave));
            streamTimer += alive + 1 < min ? REFILL_INTERVAL : wave.spawnInterval / SpawnRate;
        }
        if (streamTimer < -1f) streamTimer = 0f; // don't bank a backlog after a hitch
    }

    static GameObject PickWeighted(Wave wave)
    {
        float total = 0f;
        foreach (WaveEnemy entry in wave.enemies) if (entry.prefab != null) total += entry.weight;
        float roll = Random.value * total;
        foreach (WaveEnemy entry in wave.enemies)
        {
            if (entry.prefab == null) continue;
            roll -= entry.weight;
            if (roll <= 0f) return entry.prefab;
        }
        return wave.enemies[wave.enemies.Count - 1].prefab;
    }

    void SpawnStream(GameObject prefab)
    {
        if (prefab == null) return;
        Enemy enemy = Take(prefab);
        if (enemy == null) return;
        if (!TryFindClearSpot(out Vector3 position)) { Release(enemy); return; }
        Activate(enemy, position);
    }

    bool TryFindClearSpot(out Vector3 position)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            position = RandomPointJustOffscreen(SpawnSide.Random);
            if (Physics2D.OverlapCircle(position, canSpawnRadius, enemyLayer) == null) return true;
        }
        position = Vector3.zero;
        return false;
    }

    #endregion

    #region Events

    void UpdateEvents()
    {
        foreach (EventState state in events)
        {
            if (state.Done) continue;
            SpawnEvent ev = state.Config;
            bool warned = IsWarned(ev.type);

            if (!state.Decided && playTime >= ev.time - (warned ? WARNING_LEAD : 0f))
            {
                state.Decided = true;
                state.Happens = Random.value <= ev.chance;
                state.Side = ev.side == SpawnSide.Random ? (SpawnSide)Random.Range(1, 5) : ev.side;
                if (state.Happens && warned) Warn(ev.type, state.Side);
            }
            if (state.Decided && playTime >= ev.time)
            {
                state.Done = true;
                if (state.Happens) Run(ev, state.Side);
            }
        }
    }

    static bool IsWarned(SpawnEventType type) => type == SpawnEventType.Swarm || type == SpawnEventType.Ring;

    static void Warn(SpawnEventType type, SpawnSide side)
    {
        if (type == SpawnEventType.Ring) SpawnWarning.Show("SURROUNDED!", SpawnSide.Random, WARNING_LEAD);
        else SpawnWarning.Show("SWARM INCOMING", side, WARNING_LEAD);
    }

    void Run(SpawnEvent ev, SpawnSide side)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(ev.count * SpawnRate));
        switch (ev.type)
        {
            case SpawnEventType.Swarm: StartCoroutine(SwarmRoutine(ev, side, count)); break;
            case SpawnEventType.Ring: SpawnRing(ev, count); break;
            case SpawnEventType.Rush: StartCoroutine(RushRoutine(ev, side, count)); break;
            case SpawnEventType.Elite: SpawnElite(ev); break;
        }
    }

    IEnumerator SwarmRoutine(SpawnEvent ev, SpawnSide side, int count)
    {
        Vector2 heading = -SideNormal(side);
        float gap = ev.duration / count;
        for (int i = 0; i < count; i++)
        {
            Enemy enemy = Take(ev.prefab);
            if (enemy != null)
            {
                Activate(enemy, RandomPointJustOffscreen(side));
                Vector2 dir = Quaternion.Euler(0f, 0f, Random.Range(-8f, 8f)) * heading;
                // Long enough to cross the screen; the enemy is released once it leaves it.
                enemy.BeginForcedMove(dir, ev.speed, 30f, leavesScreen: true);
            }
            yield return new WaitForSeconds(gap);
        }
    }

    void SpawnRing(SpawnEvent ev, int count)
    {
        Camera cam = Camera.main;
        if (cam == null || player == null) return;
        Vector2 center = PlayerQuery.Center;
        // Just inside the shorter screen half, so the whole ring is visible.
        float radius = cam.orthographicSize * Mathf.Min(1f, cam.aspect) * 0.92f;
        float closeSpeed = radius * (1f - RING_CLOSE_TO) / ev.duration;
        float offset = Random.value * 360f;
        for (int i = 0; i < count; i++)
        {
            Enemy enemy = Take(ev.prefab);
            if (enemy == null) break;
            float angle = (offset + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Activate(enemy, center + dir * radius);
            enemy.BeginForcedMove(-dir, closeSpeed, ev.duration, leavesScreen: false);
        }
    }

    IEnumerator RushRoutine(SpawnEvent ev, SpawnSide side, int count)
    {
        // A pack from one stretch of one edge.
        float lane = Random.Range(0.25f, 0.75f);
        float gap = RUSH_STAGGER / count;
        for (int i = 0; i < count; i++)
        {
            Enemy enemy = Take(ev.prefab);
            if (enemy != null) Activate(enemy, PointOnSide(side, Mathf.Clamp01(lane + Random.Range(-0.2f, 0.2f))));
            yield return new WaitForSeconds(gap);
        }
    }

    void SpawnElite(SpawnEvent ev)
    {
        Enemy enemy = Take(ev.prefab);
        if (enemy == null) return;
        Activate(enemy, RandomPointJustOffscreen(SpawnSide.Random));
        enemy.MakeElite(ev.eliteHealth, ev.eliteReward, ELITE_SIZE);
    }

    #endregion

    #region Pooling and placement

    void Prewarm(GameObject prefab, int count)
    {
        if (!pools.ContainsKey(prefab)) pools.Add(prefab, new Pool { Prefab = prefab });
        Pool pool = pools[prefab];
        for (int i = 0; i < count; i++) pool.Available.Add(Create(pool));
    }

    Enemy Create(Pool pool)
    {
        GameObject instance = Instantiate(pool.Prefab, transform.position, Quaternion.identity, holder);
        instance.SetActive(false);
        instance.transform.SetParent(null, worldPositionStays: true);
        Enemy enemy = instance.GetComponent<Enemy>();
        enemy.Init(this, player);
        owningPool.Add(enemy, pool);
        return enemy;
    }

    /// <summary>A pooled (inactive) enemy of this prefab, made if the pool is empty. Counts as spawned.</summary>
    Enemy Take(GameObject prefab)
    {
        if (prefab == null) return null;
        if (!pools.TryGetValue(prefab, out Pool pool)) { Prewarm(prefab, 0); pool = pools[prefab]; }

        Enemy enemy;
        if (pool.Available.Count > 0)
        {
            int last = pool.Available.Count - 1;
            enemy = pool.Available[last];
            pool.Available.RemoveAt(last);
        }
        else
        {
            enemy = Create(pool);
        }
        spawned.Add(enemy);
        return enemy;
    }

    static void Activate(Enemy enemy, Vector3 position)
    {
        position.z = 0f;
        enemy.transform.position = position;
        enemy.gameObject.SetActive(true);
    }

    /// <summary>Outward direction of a screen side.</summary>
    static Vector2 SideNormal(SpawnSide side)
    {
        switch (side)
        {
            case SpawnSide.Left: return Vector2.left;
            case SpawnSide.Right: return Vector2.right;
            case SpawnSide.Top: return Vector2.up;
            default: return Vector2.down;
        }
    }

    static Vector3 RandomPointJustOffscreen(SpawnSide side)
    {
        if (side == SpawnSide.Random) side = (SpawnSide)Random.Range(1, 5);
        return PointOnSide(side, Random.value);
    }

    /// <summary>A point just past <paramref name="side"/> of the screen; <paramref name="along"/> 0..1 runs along that edge.</summary>
    static Vector3 PointOnSide(SpawnSide side, float along)
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector3.zero;
        float past = Random.Range(0.01f, 0.05f);
        Vector3 viewport;
        switch (side)
        {
            case SpawnSide.Top: viewport = new Vector3(along, 1f + past, 0f); break;
            case SpawnSide.Right: viewport = new Vector3(1f + past, along, 0f); break;
            case SpawnSide.Bottom: viewport = new Vector3(along, -past, 0f); break;
            default: viewport = new Vector3(-past, along, 0f); break;
        }
        Vector3 world = cam.ViewportToWorldPoint(viewport);
        world.z = 0f;
        return world;
    }

    public void Release(Enemy enemy)
    {
        enemy.gameObject.SetActive(false);
        spawned.Remove(enemy);

        if (owningPool.TryGetValue(enemy, out Pool pool))
        {
            if (!pool.Available.Contains(enemy)) pool.Available.Add(enemy);
        }
        else
        {
            Debug.LogWarning($"{enemy.name} was released to a spawner that doesn't own it.", enemy);
        }
    }

    /// <summary>An enemy wandered off-screen: bring it back at the screen edge (elites included).</summary>
    public void Respawn(Enemy enemy)
    {
        if (!TryFindClearSpot(out Vector3 position)) position = RandomPointJustOffscreen(SpawnSide.Random);
        position.z = 0f;
        enemy.transform.position = position;
    }

    #endregion

    #region Boss

    /// <summary>The level's boss, or with the Crossed Bell burning, one boss from another level
    /// (ReliquaryConfig.bossPool, minus this level's own bosses).</summary>
    GameObject PickBoss()
    {
        var own = new List<GameObject>();
        foreach (GameObject prefab in spawnerSo.BossPrefabs) if (prefab != null) own.Add(prefab);

        if (RunSession.Modifiers.bossSwap)
        {
            var choices = new List<GameObject>();
            foreach (GameObject prefab in Reliquary.Config.bossPool)
                if (prefab != null && !own.Contains(prefab) && prefab.GetComponent<Boss>() != null) choices.Add(prefab);
            if (choices.Count > 0) return choices[Random.Range(0, choices.Count)];
        }
        return own.Count > 0 ? own[Random.Range(0, own.Count)] : null;
    }

    void SpawnBoss()
    {
        if (bossPhase) return;
        bossPhase = true;
        StopAllCoroutines();
        EnemyScaling.EnterBossPhase();
        DespawnAll();

        if (bossPrefab == null)
        {
            Debug.LogWarning("Boss phase started but this level has no boss prefab.", this);
            return;
        }

        Enemy boss = Take(bossPrefab);
        Vector3 position = Camera.main.ViewportToWorldPoint(new Vector3(Random.Range(0.75f, 1f), Random.Range(1.01f, 1.05f), 0));
        Activate(boss, position);
    }

    void DespawnAll()
    {
        foreach (Enemy enemy in spawned.ToArray()) Release(enemy);
    }

    #endregion

    #region Dev tools

    /// <summary>Seconds of play time this run (drives the timeline and enemy scaling).</summary>
    public float PlayTime => playTime;
    public bool IsBossPhase => bossPhase;
    /// <summary>Play time at which the boss phase starts.</summary>
    public float BossSpawnTime => RunSession.Modifiers.bossTime > 0f ? RunSession.Modifiers.bossTime : spawnerSo.BossSpawnTime;
    /// <summary>Seconds of play time left before the boss phase (0 once it has started).</summary>
    public float TimeUntilBoss => bossPhase ? 0f : Mathf.Max(0f, BossSpawnTime - playTime);
    public int ActiveEnemyCount => spawned.Count;

    /// <summary>"3/11 Bat minute (min 40, max 140)" for the dev overlay.</summary>
    public string DevWaveInfo
    {
        get
        {
            Wave wave = CurrentWave;
            if (wave == null) return "no wave";
            return $"{waveIndex + 1}/{spawnerSo.Waves.Count} {wave.name} (min {Mathf.RoundToInt(wave.minAlive * SpawnRate)}, max {Mathf.RoundToInt(wave.maxAlive * SpawnRate)})";
        }
    }

    /// <summary>The next scheduled event, e.g. "Ring of Ghasts @ 4:00", or "none".</summary>
    public string DevNextEvent
    {
        get
        {
            foreach (EventState state in events)
            {
                if (state.Done) continue;
                var t = System.TimeSpan.FromSeconds(state.Config.time);
                return $"{state.Config.name} @ {(int)t.TotalMinutes}:{t.Seconds:00}";
            }
            return "none";
        }
    }

    /// <summary>Jumps play time forward (or back), updating the wave and enemy scaling immediately.
    /// Events skipped over don't fire. Jumping to or past the boss time starts the boss phase on the next frame.</summary>
    public void DevAddPlayTime(float seconds)
    {
        if (bossPhase) return;
        playTime = Mathf.Max(0f, playTime + seconds);
        EnemyScaling.SetPlayTime(playTime);
        waveIndex = spawnerSo.GetWaveIndex(playTime);
        foreach (EventState state in events)
        {
            bool past = state.Config.time <= playTime;
            state.Done = past;
            state.Decided = past;
        }
    }

    /// <summary>Jumps to the start of the next wave.</summary>
    public void DevNextWave()
    {
        int next = spawnerSo.GetWaveIndex(playTime) + 1;
        if (next < spawnerSo.Waves.Count) DevAddPlayTime(spawnerSo.Waves[next].startTime - playTime);
    }

    /// <summary>Runs this level's first event of <paramref name="type"/> now (with its warning), or a
    /// default one using the current wave's first enemy.</summary>
    public void DevTriggerEvent(SpawnEventType type)
    {
        if (bossPhase) return;
        SpawnEvent ev = null;
        foreach (SpawnEvent candidate in spawnerSo.Events)
            if (candidate.type == type && candidate.prefab != null) { ev = candidate; break; }
        if (ev == null)
        {
            Wave wave = CurrentWave ?? (spawnerSo.Waves.Count > 0 ? spawnerSo.Waves[0] : null);
            if (wave == null || wave.enemies.Count == 0) return;
            ev = new SpawnEvent { type = type, prefab = wave.enemies[0].prefab, count = type == SpawnEventType.Ring ? 24 : 20 };
        }
        StartCoroutine(DevEventRoutine(ev));
    }

    IEnumerator DevEventRoutine(SpawnEvent ev)
    {
        SpawnSide side = ev.side == SpawnSide.Random ? (SpawnSide)Random.Range(1, 5) : ev.side;
        if (IsWarned(ev.type))
        {
            Warn(ev.type, side);
            yield return new WaitForSeconds(WARNING_LEAD);
        }
        Run(ev, side);
    }

    /// <summary>Spawns one enemy from the current wave right away.</summary>
    public bool DevSpawnFromWave()
    {
        Wave wave = CurrentWave;
        if (bossPhase || wave == null || wave.enemies.Count == 0) return false;
        Enemy enemy = Take(PickWeighted(wave));
        if (enemy == null) return false;
        Activate(enemy, RandomPointJustOffscreen(SpawnSide.Random));
        return true;
    }

    /// <summary>Spawns one enemy of the given level (Basic, Advanced, ...) from this level's roster.</summary>
    public bool DevSpawn(EnemyLevel level)
    {
        if (bossPhase) return false;
        foreach (GameObject prefab in spawnerSo.RegularPrefabs())
        {
            Enemy template = prefab.GetComponent<Enemy>();
            if (template == null || template.Data == null || template.Data.Level != level) continue;
            Enemy enemy = Take(prefab);
            Activate(enemy, RandomPointJustOffscreen(SpawnSide.Random));
            return true;
        }
        return false;
    }

    #endregion
}
