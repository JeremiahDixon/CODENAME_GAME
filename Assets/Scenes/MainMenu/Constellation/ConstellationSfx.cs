using UnityEngine;

/// <summary>
/// Small synthesized UI sounds for the constellation screen (the project has no UI sound assets).
/// Clips are generated once on first use: soft bell chimes for lighting stars, a tick for hover,
/// a low buzz for "can't do that", a falling chime for respec and an airy swell for open/close.
/// </summary>
public static class ConstellationSfx
{
    const int RATE = 44100;

    static AudioClip hover, denied, respec, open, close;
    static AudioClip[] chimes; // by StarKind

    public static AudioClip Hover => hover != null ? hover : hover = Tone("cst_hover", 0.06f, t => Bell(t, 1567f, 40f) * 0.5f);

    public static AudioClip Denied => denied != null ? denied : denied = Tone("cst_denied", 0.22f, t =>
    {
        float f = t < 0.1f ? 196f : 147f;
        float env = Mathf.Exp(-t * 14f) * Mathf.Clamp01(t * 200f);
        return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 3f * t)) * env * 0.45f;
    });

    public static AudioClip Respec => respec != null ? respec : respec = Tone("cst_respec", 0.9f, t =>
    {
        // Four falling notes (E6 C6 A5 E5).
        float[] notes = { 1318.5f, 1046.5f, 880f, 659.3f };
        float sum = 0f;
        for (int i = 0; i < notes.Length; i++)
        {
            float start = i * 0.11f;
            if (t >= start) sum += Bell(t - start, notes[i], 5f) * 0.4f;
        }
        return sum;
    });

    public static AudioClip Open => open != null ? open : open = Swell("cst_open", rising: true);
    public static AudioClip Close => close != null ? close : close = Swell("cst_close", rising: false);

    /// <summary>Chime for lighting a star; bigger stars ring lower, longer and fuller.</summary>
    public static AudioClip Light(StarKind kind)
    {
        if (chimes == null) chimes = new AudioClip[System.Enum.GetValues(typeof(StarKind)).Length];
        int index = (int)kind;
        if (chimes[index] != null) return chimes[index];

        switch (kind)
        {
            case StarKind.Keystone:
            case StarKind.Mastery:
                // A rising major arpeggio over a low bell.
                chimes[index] = Tone("cst_light_" + kind, 1.6f, t =>
                {
                    float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                    float sum = Bell(t, 261.63f, 2.2f) * 0.35f;
                    for (int i = 0; i < notes.Length; i++)
                    {
                        float start = i * 0.07f;
                        if (t >= start) sum += Bell(t - start, notes[i], 3f) * 0.25f;
                    }
                    return sum;
                });
                break;
            case StarKind.Notable:
            case StarKind.Bridge:
                chimes[index] = Tone("cst_light_" + kind, 1.1f, t =>
                    Bell(t, 659.25f, 3.5f) * 0.45f + (t >= 0.06f ? Bell(t - 0.06f, 987.77f, 4f) * 0.3f : 0f));
                break;
            default:
                chimes[index] = Tone("cst_light_" + kind, 0.7f, t => Bell(t, 1046.5f, 6f) * 0.5f);
                break;
        }
        return chimes[index];
    }

    /// <summary>A struck bell: a few inharmonic partials with exponential decay.</summary>
    static float Bell(float t, float frequency, float decay)
    {
        float attack = Mathf.Clamp01(t * 400f);
        float env = Mathf.Exp(-t * decay) * attack;
        float w = 2f * Mathf.PI * frequency * t;
        return env * (Mathf.Sin(w) + 0.5f * Mathf.Sin(w * 2.01f) * Mathf.Exp(-t * decay) + 0.25f * Mathf.Sin(w * 3.98f) * Mathf.Exp(-t * decay * 2f));
    }

    /// <summary>Filtered noise swell with a soft tone, for opening/closing the screen.</summary>
    static AudioClip Swell(string name, bool rising)
    {
        var rng = new System.Random(rising ? 7 : 11);
        float low = 0f;
        return Tone(name, 0.45f, t =>
        {
            float k = t / 0.45f;
            float env = Mathf.Sin(Mathf.PI * k) * (rising ? k : 1f - k) * 2f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * 0.06f; // one-pole low-pass: an airy "whoosh"
            float f = rising ? Mathf.Lerp(330f, 660f, k) : Mathf.Lerp(660f, 330f, k);
            return (low * 0.9f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.12f) * env * 0.5f;
        });
    }

    static AudioClip Tone(string name, float seconds, System.Func<float, float> sample)
    {
        int length = Mathf.CeilToInt(seconds * RATE);
        var data = new float[length];
        int fade = Mathf.Min(length, RATE / 100); // 10 ms fade-out so nothing clicks
        for (int i = 0; i < length; i++)
        {
            float value = sample(i / (float)RATE);
            if (i > length - fade) value *= (length - i) / (float)fade;
            data[i] = Mathf.Clamp(value, -1f, 1f);
        }
        var clip = AudioClip.Create(name, length, 1, RATE, false);
        clip.SetData(data, 0);
        return clip;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        hover = denied = respec = open = close = null;
        chimes = null;
    }
}
