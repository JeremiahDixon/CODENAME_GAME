using UnityEngine;

/// <summary>Makes a dropped item fly toward the player once they get close.</summary>
public class ItemCollectScript : MonoBehaviour
{
    public float attractionRadius = 3f;
    public float attractionSpeed = 5f;

    IPlayer owner;
    Transform player;
    bool isAttracted;

    // OnEnable rather than Start so pooled items (e.g. experience orbs) reset each time they're reused.
    void OnEnable()
    {
        isAttracted = false;
        if (GameManager.Instance != null && GameManager.Instance.Player != null)
        {
            owner = GameManager.Instance.Player;
            player = owner.transform;
        }
    }

    void Update()
    {
        if (player == null) return;

        if (!isAttracted)
        {
            float radius = attractionRadius * owner.Stats.Get(StatType.PickupRadiusMultiplier);
            isAttracted = Vector3.Distance(transform.position, player.position) <= radius;
            return;
        }

        Vector3 direction = (player.position - transform.position).normalized;
        transform.position += direction * attractionSpeed * Time.deltaTime;
    }
}
