using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A patch of mushrooms (children) that periodically spawns enemies while any mushroom survives.
/// Acts as the pool for the enemies it spawns.
/// </summary>
public class MushroomGarden : MonoBehaviour, IEnemyPool
{
    public GameObject enemyPrefab;
    public Transform spawnPoint;
    [Tooltip("Time between each enemy spawned during a burst.")]
    public float spawnInterval = 0.5f;
    [Tooltip("Seconds of spawning per remaining mushroom.")]
    public float spawnDurationFactor = 1f;
    [Tooltip("Time between spawn bursts.")]
    public float spawnCycleInterval = 30f;

    const int INITIAL_POOL_SIZE = 15;
    const float CHILD_ACTIVATION_DELAY = 0.1f;
    const float BURST_WARMUP = 2f;

    readonly Queue<Enemy> pool = new Queue<Enemy>();
    readonly List<Enemy> activeEnemies = new List<Enemy>();

    void Start()
    {
        for (int i = 0; i < INITIAL_POOL_SIZE; i++)
        {
            pool.Enqueue(CreateEnemy());
        }
        StartCoroutine(ActivateChildrenAndStartSpawning());
    }

    IEnumerator ActivateChildrenAndStartSpawning()
    {
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(true);
            yield return new WaitForSeconds(CHILD_ACTIVATION_DELAY);
        }
        StartCoroutine(PeriodicSpawning());
    }

    IEnumerator PeriodicSpawning()
    {
        while (transform.childCount > 0)
        {
            yield return SpawnBurst();
            yield return new WaitForSeconds(spawnCycleInterval);
        }

        // No mushrooms left: remove the patch and every enemy it owns.
        foreach (Enemy enemy in activeEnemies) if (enemy != null) Destroy(enemy.gameObject);
        foreach (Enemy enemy in pool) if (enemy != null) Destroy(enemy.gameObject);
        activeEnemies.Clear();
        pool.Clear();
        Destroy(gameObject);
    }

    IEnumerator SpawnBurst()
    {
        yield return new WaitForSeconds(BURST_WARMUP);

        float spawnDuration = Mathf.Max(transform.childCount * spawnDurationFactor, 1f);
        float elapsed = 0f;
        while (elapsed < spawnDuration && transform.childCount > 0)
        {
            Enemy enemy = pool.Count > 0 ? pool.Dequeue() : CreateEnemy();
            enemy.transform.position = spawnPoint.position;
            enemy.gameObject.SetActive(true);
            activeEnemies.Add(enemy);

            elapsed += spawnInterval;
            yield return new WaitForSeconds(spawnInterval);
        }
    }

    Enemy CreateEnemy()
    {
        GameObject obj = Instantiate(enemyPrefab, spawnPoint.position, Quaternion.identity);
        obj.SetActive(false);
        Enemy enemy = obj.GetComponent<Enemy>();
        enemy.Init(this, GameManager.Instance != null ? GameManager.Instance.Player : null);
        return enemy;
    }

    public void Release(Enemy enemy)
    {
        enemy.gameObject.SetActive(false);
        activeEnemies.Remove(enemy);
        pool.Enqueue(enemy);
    }

    // Garden enemies that wander off-screen just go back into the garden's pool.
    public void Respawn(Enemy enemy) => Release(enemy);
}
