using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Experience bar UI. Displays PlaySystemManager's experience via GameEvents.ExperienceChanged;
/// holds no experience state of its own. The fill is driven by the fill rect's right anchor,
/// so it needs no special sprite.
/// </summary>
public class ExperienceBar : MonoBehaviour
{
    [SerializeField] RectTransform fill;
    [SerializeField] Image fillImage;
    [SerializeField] TextMeshProUGUI levelText;
    [Tooltip("How fast the bar catches up to the real value (fraction per second).")]
    [SerializeField] float fillSpeed = 3f;
    [SerializeField] Color fillColor = new Color(0.35f, 0.75f, 1f);
    [SerializeField] Color levelUpFlashColor = Color.white;
    [SerializeField] float flashDuration = 0.35f;

    float shown;
    float target;
    float flashTimeLeft;

    void OnEnable()
    {
        GameEvents.ExperienceChanged += OnExperienceChanged;
        GameEvents.LevelUp += OnLevelUp;

        var context = GameplayContext.Current;
        if (context != null && context.PlaySystem != null)
        {
            var system = context.PlaySystem;
            OnExperienceChanged(system.ExperienceIntoLevel, system.ExperienceForLevel, system.Level);
            shown = target;
        }
        Apply();
    }

    void OnDisable()
    {
        GameEvents.ExperienceChanged -= OnExperienceChanged;
        GameEvents.LevelUp -= OnLevelUp;
    }

    void OnExperienceChanged(int intoLevel, int needed, int level)
    {
        target = needed > 0 ? Mathf.Clamp01((float)intoLevel / needed) : 1f;
        if (levelText != null) levelText.text = needed > 0 ? $"LV {level}" : $"LV {level}  MAX";
    }

    void OnLevelUp(int level)
    {
        shown = 0f; // Restart the fill so overflow into the new level is visible.
        flashTimeLeft = flashDuration;
    }

    void Update()
    {
        // Unscaled: the powerup menu pauses time right after a level up.
        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, target, fillSpeed * dt);
        if (flashTimeLeft > 0f) flashTimeLeft -= dt;
        Apply();
    }

    void Apply()
    {
        if (fill != null) fill.anchorMax = new Vector2(shown, fill.anchorMax.y);
        if (fillImage != null)
        {
            float flash = flashDuration > 0f ? Mathf.Clamp01(flashTimeLeft / flashDuration) : 0f;
            fillImage.color = Color.Lerp(fillColor, levelUpFlashColor, flash);
        }
    }
}
