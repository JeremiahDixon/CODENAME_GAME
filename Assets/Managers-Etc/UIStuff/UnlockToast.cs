using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "UNLOCKED!" banner that slides in at the top-right. Creates itself on first use and survives scene loads.
/// Runs on unscaled time so it also shows over the pause / game over / win screens.
/// </summary>
public class UnlockToast : MonoBehaviour
{
    const float SHOW_SECONDS = 4f;
    const float SLIDE_SECONDS = 0.3f;

    static UnlockToast instance;

    readonly Queue<string> queue = new Queue<string>();
    RectTransform panel;
    TextMeshProUGUI text;
    float timer = -1f;

    public static void Show(string message)
    {
        if (instance == null) Create();
        instance.queue.Enqueue(message);
    }

    static void Create()
    {
        var root = new GameObject("UnlockToast", typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(root.transform, false);
        var panel = (RectTransform)panelGo.transform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
        panel.sizeDelta = new Vector2(520f, 130f);
        var image = panelGo.GetComponent<Image>();
        image.color = new Color(0.12f, 0.08f, 0.05f, 0.92f);
        image.raycastTarget = false;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(panel, false);
        var textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(20f, 10f);
        textRect.offsetMax = new Vector2(-20f, -10f);
        var text = textGo.GetComponent<TextMeshProUGUI>();
        text.fontSize = 34f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.95f, 0.85f);
        text.raycastTarget = false;

        instance = root.AddComponent<UnlockToast>();
        instance.panel = panel;
        instance.text = text;
        instance.SetSlide(0f);
    }

    void Update()
    {
        if (timer < 0f)
        {
            if (queue.Count == 0) return;
            text.text = $"<color=#FFD54A><b>UNLOCKED!</b></color>\n{queue.Dequeue()}";
            timer = 0f;
        }

        timer += Time.unscaledDeltaTime;
        float t = Mathf.Min(timer / SLIDE_SECONDS, 1f, (SHOW_SECONDS - timer) / SLIDE_SECONDS);
        SetSlide(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
        if (timer >= SHOW_SECONDS) timer = -1f;
    }

    /// <summary>0 = hidden off the right edge, 1 = fully shown.</summary>
    void SetSlide(float shown)
    {
        panel.anchoredPosition = new Vector2(Mathf.Lerp(panel.sizeDelta.x + 20f, -30f, shown), -200f);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
