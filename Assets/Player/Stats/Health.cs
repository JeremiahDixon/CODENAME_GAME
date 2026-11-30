using System;
using UnityEngine;

/// <summary>
/// The single source of truth for a character's hit points. UI and game flow listen to
/// its events instead of keeping their own copies.
/// </summary>
public class Health
{
    public int Current { get; private set; }
    public int Max { get; private set; }
    public bool IsDead { get; private set; }

    /// <summary>Raised whenever Current or Max changes. Args: current, max.</summary>
    public event Action<int, int> Changed;

    /// <summary>Raised once when health reaches zero.</summary>
    public event Action Died;

    public Health(int max)
    {
        Max = Mathf.Max(1, max);
        Current = Max;
    }

    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return;

        Current = Mathf.Max(0, Current - amount);
        Changed?.Invoke(Current, Max);

        if (Current == 0)
        {
            IsDead = true;
            Died?.Invoke();
        }
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;

        Current = Mathf.Min(Max, Current + amount);
        Changed?.Invoke(Current, Max);
    }

    /// <summary>Sets max health (either direction) and fills current health to it. Used when a run starts.</summary>
    public void SetMaxAndFill(int max)
    {
        if (IsDead) return;
        Max = Mathf.Max(1, max);
        Current = Max;
        Changed?.Invoke(Current, Max);
    }

    /// <summary>Lowers max health (never below 1); current health is capped to the new max.</summary>
    public void DecreaseMax(int amount)
    {
        if (amount <= 0 || IsDead) return;
        Max = Mathf.Max(1, Max - amount);
        Current = Mathf.Min(Current, Max);
        Changed?.Invoke(Current, Max);
    }

    /// <summary>Raises max health. If healByAmount, current health goes up by the same amount.</summary>
    public void IncreaseMax(int amount, bool healByAmount)
    {
        if (amount <= 0) return;

        Max += amount;
        if (healByAmount && !IsDead) Current = Mathf.Min(Max, Current + amount);
        Changed?.Invoke(Current, Max);
    }
}
