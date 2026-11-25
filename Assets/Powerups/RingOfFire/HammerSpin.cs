using UnityEngine;

/// <summary>Orbital ability: a ring of hammers circling the player. Configured by the Orbital powerup effect.</summary>
public class HammerSpin : MonoBehaviour
{
    [SerializeField] GameObject hammerPrefab;
    [SerializeField] float spinSpeed = 180f;

    GameObject[] hammers = new GameObject[0];

    /// <summary>(Re)builds the ring with the given number of hammers, damage and radius.</summary>
    public void Configure(IPlayer owner, int count, int damage, float radius)
    {
        foreach (GameObject hammer in hammers)
        {
            if (hammer != null) Destroy(hammer);
        }

        hammers = new GameObject[count];
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2 / count;
            Vector3 position = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;

            // Parent after spawning so the hammer keeps its prefab world size
            // (the player root is scaled, and Instantiate's parent overload would inherit that).
            GameObject hammer = Instantiate(hammerPrefab, position, Quaternion.identity);
            hammer.transform.SetParent(transform, worldPositionStays: true);
            hammer.GetComponent<Hammer>().Configure(owner, damage);
            hammers[i] = hammer;
        }
    }

    void Update()
    {
        foreach (GameObject hammer in hammers)
        {
            if (hammer != null) hammer.transform.RotateAround(transform.position, Vector3.forward, spinSpeed * Time.deltaTime);
        }
    }
}
