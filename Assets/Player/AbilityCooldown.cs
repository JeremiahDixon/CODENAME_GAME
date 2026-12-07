using System;
using UnityEngine;

/// <summary>
/// One ability shown on the cooldown HUD (AbilityHud). The owner registers it with
/// <see cref="VSPlayer.AddCooldown"/> and keeps its own timer; the HUD only reads it.
/// </summary>
public sealed class AbilityCooldown
{
    /// <summary>HUD slot order: lower is further left.</summary>
    public const int ORDER_SPECIAL = 0, ORDER_DASH = 10;

    public string Label;
    /// <summary>Input action that triggers it, for the key prompt (e.g. "SwordAttack", "Dash").</summary>
    public string Action;
    public Sprite Icon;
    public Color Color = Color.white;
    public int Order;
    /// <summary>Seconds until ready (0 or less = ready).</summary>
    public Func<float> Remaining;
    /// <summary>Length of the current cooldown, for the sweep.</summary>
    public Func<float> Duration;

    public float RemainingSeconds => Remaining != null ? Mathf.Max(0f, Remaining()) : 0f;
    public bool Ready => RemainingSeconds <= 0f;

    /// <summary>1 right after use, 0 when ready.</summary>
    public float Fraction
    {
        get
        {
            float duration = Duration != null ? Duration() : 0f;
            return duration > 0f ? Mathf.Clamp01(RemainingSeconds / duration) : 0f;
        }
    }
}
