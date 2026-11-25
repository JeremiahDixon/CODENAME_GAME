using UnityEngine;

/// <summary>Scene transition trigger (used by the old TownScene).</summary>
public class EntryPoints : MonoBehaviour
{
    public GameObject[] spawnPoints;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && gameObject.name == "ToForest")
        {
            SceneLoader.Instance.LoadScene("Scene2");
        }
    }
}
