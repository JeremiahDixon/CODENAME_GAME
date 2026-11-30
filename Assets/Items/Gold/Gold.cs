using UnityEngine;

public class Gold : MonoBehaviour
{
    const string PLAYER_TAG = "Player";

    [SerializeField] int goldAmount;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(PLAYER_TAG)) return;

        GameManager.Instance.GainRunGold(goldAmount);
        Juice.GoldPicked(transform.position);
        Destroy(gameObject);
    }
}
