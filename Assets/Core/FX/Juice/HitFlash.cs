using UnityEngine;

/// <summary>
/// Briefly paints a sprite a solid colour (the classic "got hit" flash) by swapping in the
/// JuiceSolid material, then restores the sprite's own material. Added on demand by
/// <see cref="Flash"/>; safe on pooled objects (restores itself when disabled).
/// </summary>
[DisallowMultipleComponent]
public class HitFlash : MonoBehaviour
{
    SpriteRenderer target;
    Material baseMaterial;
    float timeLeft;
    bool flashing;

    /// <summary>Flashes <paramref name="renderer"/> in <paramref name="color"/> for <paramref name="seconds"/>.</summary>
    public static void Flash(SpriteRenderer renderer, Color color, float seconds)
    {
        if (renderer == null || !renderer.gameObject.activeInHierarchy) return;
        if (!renderer.TryGetComponent(out HitFlash flash)) flash = renderer.gameObject.AddComponent<HitFlash>();
        flash.Begin(renderer, color, seconds);
    }

    void Begin(SpriteRenderer renderer, Color color, float seconds)
    {
        if (!flashing)
        {
            target = renderer;
            baseMaterial = renderer.sharedMaterial;
        }
        Material flashMaterial = Juice.FlashMaterial(color);
        if (flashMaterial == null) return;

        target.sharedMaterial = flashMaterial;
        timeLeft = Mathf.Max(timeLeft, seconds);
        flashing = true;
        enabled = true;
    }

    void Update()
    {
        if (!flashing) { enabled = false; return; }
        // Unscaled, so a flash that starts just before the level-up menu pauses time doesn't stay stuck on.
        timeLeft -= Time.unscaledDeltaTime;
        if (timeLeft <= 0f) Restore();
    }

    void OnDisable() => Restore();

    void Restore()
    {
        if (flashing && target != null) target.sharedMaterial = baseMaterial;
        flashing = false;
        timeLeft = 0f;
        enabled = false;
    }
}
