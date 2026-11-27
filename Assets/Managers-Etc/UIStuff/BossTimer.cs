using TMPro;
using UnityEngine;

/// <summary>
/// HUD countdown to the boss phase, read from the scene's MobSpawner. Holds no timer of its own,
/// so it stays in step with the spawner (including pauses and dev-tool time jumps).
/// Turns red and pulses in the final seconds, then hides once the boss phase starts (the boss
/// health bar takes over the top of the screen).
/// </summary>
public class BossTimer : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI timerText;
    [Tooltip("Hidden together with the text once the boss phase starts.")]
    [SerializeField] GameObject root;
    [SerializeField] string prefix = "BOSS IN ";
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color warningColor = new Color(1f, 0.3f, 0.25f);
    [Tooltip("Seconds left at which the timer turns red and starts pulsing.")]
    [SerializeField] float warningTime = 30f;
    [SerializeField] float pulseSpeed = 6f;
    [SerializeField] float pulseScale = 0.12f;

    MobSpawner spawner;
    int shownSeconds = -1;

    void OnEnable()
    {
        GameEvents.BossPhaseStarted += Hide;
    }

    void OnDisable()
    {
        GameEvents.BossPhaseStarted -= Hide;
    }

    void Start()
    {
        var context = GameplayContext.Current;
        spawner = context != null ? context.Spawner : null;
        if (spawner == null) spawner = FindAnyObjectByType<MobSpawner>();
        if (spawner == null || spawner.IsBossPhase) Hide();
        else Refresh();
    }

    void Update()
    {
        if (spawner == null) return;
        if (spawner.IsBossPhase)
        {
            Hide();
            return;
        }
        Refresh();
    }

    void Refresh()
    {
        float left = spawner.TimeUntilBoss;
        // Round up so it reads 0:01 until the boss actually arrives, never a premature 0:00.
        int seconds = Mathf.CeilToInt(left);
        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            timerText.text = $"{prefix}{seconds / 60}:{seconds % 60:00}";
        }

        bool warning = left <= warningTime;
        timerText.color = warning ? warningColor : normalColor;
        float scale = warning ? 1f + pulseScale * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed)) : 1f;
        timerText.rectTransform.localScale = Vector3.one * scale;
    }

    void Hide()
    {
        (root != null ? root : timerText.gameObject).SetActive(false);
        enabled = false;
    }
}
