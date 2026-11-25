using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss health bar across the top of the screen: name, health, a trailing "damage taken" bar, and
/// tick marks at each phase threshold. Built in code and shown automatically whenever a Boss spawns,
/// so scenes don't need any setup.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    const float BAR_WIDTH = 900f;
    const float BAR_HEIGHT = 26f;
    const float TOP_MARGIN = 48f;
    const float TRAIL_DELAY = 0.35f;     // seconds before the trailing bar starts catching up
    const float TRAIL_SPEED = 0.6f;      // fraction of the bar per second
    const float HIDE_DELAY = 1.5f;

    static readonly Color BackgroundColor = new Color(0f, 0f, 0f, 0.65f);
    static readonly Color FillColor = new Color(0.8f, 0.12f, 0.15f);
    static readonly Color TrailColor = new Color(1f, 0.85f, 0.6f);
    static readonly Color TickColor = new Color(1f, 1f, 1f, 0.7f);

    Boss boss;
    RectTransform fill;
    RectTransform trail;
    TextMeshProUGUI label;
    readonly List<GameObject> ticks = new List<GameObject>();
    float trailFraction = 1f;
    float trailHoldTime;
    float hideTimer = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        GameEvents.BossSpawned += Show;
    }

    static BossHealthBar instance;

    static void Show(Boss boss)
    {
        if (instance == null) instance = Build();
        instance.Track(boss);
    }

    void Track(Boss newBoss)
    {
        if (boss != null) boss.Changed -= OnBossChanged;
        boss = newBoss;
        boss.Changed += OnBossChanged;

        trailFraction = boss.HealthFraction;
        hideTimer = -1f;
        BuildTicks();
        gameObject.SetActive(true);
        OnBossChanged(boss);
    }

    void OnBossChanged(Boss changed)
    {
        SetAnchorFraction(fill, changed.HealthFraction);
        trailHoldTime = TRAIL_DELAY;
        label.text = changed.IsDefeated ? $"{changed.DisplayName} defeated" : changed.DisplayName;
        if (changed.IsDefeated) hideTimer = HIDE_DELAY;
    }

    void Update()
    {
        if (boss == null) return;

        // Unscaled so the bar still settles while the game is paused for a powerup choice.
        float dt = Time.unscaledDeltaTime;
        float target = boss.HealthFraction;
        if (trailHoldTime > 0f) trailHoldTime -= dt;
        else trailFraction = Mathf.MoveTowards(trailFraction, target, TRAIL_SPEED * dt);
        SetAnchorFraction(trail, Mathf.Max(trailFraction, target));

        if (hideTimer >= 0f)
        {
            hideTimer -= dt;
            if (hideTimer < 0f) gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (boss != null) boss.Changed -= OnBossChanged;
        if (instance == this) instance = null;
    }

    void BuildTicks()
    {
        foreach (GameObject tick in ticks) Destroy(tick);
        ticks.Clear();

        RectTransform bar = (RectTransform)fill.parent;
        foreach (float threshold in boss.PhaseThresholds)
        {
            RectTransform tick = CreateRect("Phase Tick", bar, TickColor);
            tick.anchorMin = new Vector2(threshold, 0f);
            tick.anchorMax = new Vector2(threshold, 1f);
            tick.sizeDelta = new Vector2(3f, 0f);
            ticks.Add(tick.gameObject);
        }
    }

    static void SetAnchorFraction(RectTransform rect, float fraction)
    {
        rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
    }

    static BossHealthBar Build()
    {
        var root = new GameObject("Boss Health Bar");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform bar = CreateRect("Bar", root.transform, BackgroundColor);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.sizeDelta = new Vector2(BAR_WIDTH, BAR_HEIGHT);
        bar.anchoredPosition = new Vector2(0f, -TOP_MARGIN);

        RectTransform trail = CreateRect("Trail", bar, TrailColor);
        Stretch(trail);
        RectTransform fill = CreateRect("Fill", bar, FillColor);
        Stretch(fill);

        var labelObject = new GameObject("Name", typeof(RectTransform));
        labelObject.transform.SetParent(bar, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.sizeDelta = new Vector2(0f, 34f);
        labelRect.anchoredPosition = new Vector2(0f, 4f);
        var label = labelObject.AddComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Bottom;
        label.fontSize = 28f;
        label.color = Color.white;
        label.raycastTarget = false;

        var healthBar = root.AddComponent<BossHealthBar>();
        healthBar.fill = fill;
        healthBar.trail = trail;
        healthBar.label = label;
        return healthBar;
    }

    static RectTransform CreateRect(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
