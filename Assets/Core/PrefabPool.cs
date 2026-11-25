using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Minimal shared pool for short-lived prefabs (bullets, souls, minions). An instance is free again once
/// it deactivates itself, so pooled objects just call SetActive(false) when done.
/// Instances belong to the current scene and are dropped when it unloads.
/// </summary>
public static class PrefabPool
{
    static readonly Dictionary<GameObject, List<GameObject>> pools = new Dictionary<GameObject, List<GameObject>>();

    public static GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (!pools.TryGetValue(prefab, out List<GameObject> instances))
        {
            instances = new List<GameObject>();
            pools[prefab] = instances;
        }

        for (int i = instances.Count - 1; i >= 0; i--)
        {
            GameObject instance = instances[i];
            if (instance == null) { instances.RemoveAt(i); continue; } // destroyed with its scene
            if (instance.activeSelf) continue;

            instance.transform.SetParent(null);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            return instance;
        }

        GameObject created = Object.Instantiate(prefab, position, rotation);
        instances.Add(created);
        return created;
    }

    public static T Get<T>(GameObject prefab, Vector3 position) where T : Component =>
        Get(prefab, position, Quaternion.identity).GetComponent<T>();

    /// <summary>Deactivates every live instance of a prefab (e.g. clearing bullets when a boss dies).</summary>
    public static void DeactivateAll(GameObject prefab)
    {
        if (prefab == null || !pools.TryGetValue(prefab, out List<GameObject> instances)) return;
        foreach (GameObject instance in instances)
        {
            if (instance != null) instance.SetActive(false);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => pools.Clear();
}
