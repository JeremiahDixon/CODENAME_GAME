using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Expanding rings of mushrooms that pop up and shrink away. Mushrooms are pooled.</summary>
public class Shockwave : MonoBehaviour
{
    public GameObject mushroomPrefab;
    public int mushroomsPerRing = 8;
    public int totalRings = 3;
    public float initialRadius = 2f;
    public float radiusIncrement = 2f;
    public float growthDuration = 1f;
    public float shrinkDuration = 1f;
    public float delayBetweenRings = 0.5f;

    readonly Queue<GameObject> pool = new Queue<GameObject>();
    readonly List<GameObject> created = new List<GameObject>();

    /// <summary>Triggers the shockwave at this object's position.</summary>
    /// <param name="rings">Number of rings, or -1 for <see cref="totalRings"/>.</param>
    public void TriggerShockwave(int rings = -1)
    {
        StartCoroutine(SpawnMushroomRings(transform.position, rings < 0 ? totalRings : rings));
    }

    IEnumerator SpawnMushroomRings(Vector3 center, int rings)
    {
        for (int ring = 0; ring < rings; ring++)
        {
            float radius = initialRadius + ring * radiusIncrement;
            for (int i = 0; i < mushroomsPerRing; i++)
            {
                float angle = i * Mathf.PI * 2f / mushroomsPerRing;
                Vector3 position = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                StartCoroutine(AnimateMushroom(Get(position)));
            }
            yield return new WaitForSeconds(delayBetweenRings);
        }
    }

    GameObject Get(Vector3 position)
    {
        GameObject mushroom;
        if (pool.Count > 0)
        {
            mushroom = pool.Dequeue();
        }
        else
        {
            mushroom = Instantiate(mushroomPrefab);
            created.Add(mushroom);
        }
        mushroom.transform.position = position;
        mushroom.transform.localScale = Vector3.zero;
        mushroom.SetActive(true);
        return mushroom;
    }

    IEnumerator AnimateMushroom(GameObject mushroom)
    {
        Transform mushroomTransform = mushroom.transform;

        float elapsed = 0f;
        while (elapsed < growthDuration)
        {
            elapsed += Time.deltaTime;
            mushroomTransform.localScale = Vector3.one * Mathf.Lerp(0f, 1f, elapsed / growthDuration);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < shrinkDuration)
        {
            elapsed += Time.deltaTime;
            mushroomTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0f, elapsed / shrinkDuration);
            yield return null;
        }

        mushroom.SetActive(false);
        pool.Enqueue(mushroom);
    }

    void OnDisable()
    {
        // Coroutines stop when the boss is disabled; put every mushroom (including mid-animation ones) back.
        pool.Clear();
        foreach (GameObject mushroom in created)
        {
            if (mushroom == null) continue;
            mushroom.SetActive(false);
            pool.Enqueue(mushroom);
        }
    }

    void OnDestroy()
    {
        foreach (GameObject mushroom in created) if (mushroom != null) Destroy(mushroom);
    }
}
