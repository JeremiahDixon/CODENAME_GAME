using UnityEngine;
using UnityEngine.UI;

/// <summary>Health bar UI. Displays the player's Health; holds no health state of its own.</summary>
public class HealthManager : MonoBehaviour
{
    [SerializeField] Image healthBar;

    const string LEGACY_HEALTH_BAR_TAG = "HealthBar";

    Health observed;

    void Awake()
    {
        if (healthBar == null)
        {
            var tagged = GameObject.FindGameObjectWithTag(LEGACY_HEALTH_BAR_TAG);
            if (tagged != null) healthBar = tagged.GetComponent<Image>();
            Debug.LogWarning("HealthManager.healthBar is not assigned; found it by tag. Assign it in the inspector.", this);
        }
    }

    void OnEnable()
    {
        GameEvents.PlayerSpawned += Observe;
        // The player may already exist if this UI was enabled after spawning.
        if (GameManager.Instance != null && GameManager.Instance.Player != null)
        {
            Observe(GameManager.Instance.Player);
        }
    }

    void OnDisable()
    {
        GameEvents.PlayerSpawned -= Observe;
        Observe(null);
    }

    void Observe(IPlayer player)
    {
        if (observed != null) observed.Changed -= Refresh;
        observed = player?.Health;
        if (observed == null) return;

        observed.Changed += Refresh;
        Refresh(observed.Current, observed.Max);
    }

    void Refresh(int current, int max)
    {
        healthBar.fillAmount = max > 0 ? (float)current / max : 0f;
    }
}
