using UnityEngine;

public class HealthPod : MonoBehaviour
{
    const string PLAYER_TAG = "Player";

    [SerializeField] int healAmount;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(PLAYER_TAG) || !other.TryGetComponent(out IPlayer player)) return;

        int before = player.Health.Current;
        player.Heal(healAmount);
        Juice.Healed(player.transform.position, player.Health.Current - before);
        GameEvents.RaiseHealthPodCollected();
        Destroy(gameObject);
    }
}
