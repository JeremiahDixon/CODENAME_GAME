using UnityEngine;
using UnityEngine.SceneManagement;

public class HealthPod : MonoBehaviour
{
    const string PLAYER_TAG = "Player";

    // Drop pacing. A plain per-kill chance floods the arena once the horde is big (kills per second
    // climb all run), so pods are rate limited: an enemy's loot roll only becomes a pod a share of the
    // time, and never more often than the minimum gap.
    // The opening is more generous (few kills, no defensive powerups yet), easing to the late values
    // by EARLY_TAPER_END seconds of play time.
    const float DROP_SHARE = 0.5f;               // of the enemy's 15% loot roll: ~7.5% per kill
    const float EARLY_DROP_SHARE = 1f;
    const float MIN_SECONDS_BETWEEN_DROPS = 20f;
    const float EARLY_MIN_SECONDS_BETWEEN_DROPS = 10f;
    const float EARLY_TAPER_END = 240f;

    static float lastDropTime = float.NegativeInfinity;

    [SerializeField] int healAmount;

    /// <summary>Called when an enemy's loot roll lands on a health pod. True = drop it (and start the cooldown).</summary>
    public static bool TryClaimDrop()
    {
        float early = 1f - Mathf.Clamp01(PlayTime() / EARLY_TAPER_END);
        float minGap = Mathf.Lerp(MIN_SECONDS_BETWEEN_DROPS, EARLY_MIN_SECONDS_BETWEEN_DROPS, early);
        float share = Mathf.Lerp(DROP_SHARE, EARLY_DROP_SHARE, early);
        if (Time.time - lastDropTime < minGap) return false;
        if (Random.value > share) return false;
        lastDropTime = Time.time;
        return true;
    }

    static float PlayTime()
    {
        GameplayContext ctx = GameplayContext.Current;
        return ctx != null && ctx.Spawner != null ? ctx.Spawner.PlayTime : float.MaxValue;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        lastDropTime = float.NegativeInfinity;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        lastDropTime = float.NegativeInfinity;
    }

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
