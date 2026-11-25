using UnityEngine;

/// <summary>Fades a sprite out (optionally growing it) and destroys the object when done.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class TimedFade : MonoBehaviour
{
    SpriteRenderer spriteRenderer;
    float duration;
    float elapsed;
    float startAlpha;
    Vector3 startScale;
    Vector3 endScale;

    /// <param name="endWorldSize">Size to grow to; 0 keeps the current size.</param>
    public void Begin(float seconds, float endWorldSize = 0f)
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        duration = Mathf.Max(0.01f, seconds);
        startAlpha = spriteRenderer.color.a;
        startScale = transform.localScale;
        endScale = endWorldSize > 0f ? Vector3.one * endWorldSize : startScale;
        elapsed = 0f;
    }

    void Update()
    {
        if (spriteRenderer == null) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        Color color = spriteRenderer.color;
        color.a = startAlpha * (1f - t);
        spriteRenderer.color = color;
        transform.localScale = Vector3.Lerp(startScale, endScale, 1f - (1f - t) * (1f - t));
        if (t >= 1f) Destroy(gameObject);
    }
}
