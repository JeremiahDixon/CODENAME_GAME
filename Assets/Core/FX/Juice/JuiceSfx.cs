using UnityEngine;

/// <summary>
/// Gameplay feedback sounds synthesized in code (same approach as ConstellationSfx: the project has
/// no audio assets for these). Each clip is generated once, on first use.
/// </summary>
public static class JuiceSfx
{
    const int RATE = 44100;

    static AudioClip pop, xp, coin, heal, levelUp, hurt, bossDown, warning;

    /// <summary>Enemy killed: a short soft "pop" (falling tone with a puff of noise).</summary>
    public static AudioClip Pop => pop != null ? pop : pop = Tone("juice_pop", 0.11f, Seed(3), (t, noise) =>
    {
        float f = Mathf.Lerp(560f, 170f, t / 0.11f);
        float env = Mathf.Exp(-t * 38f) * Mathf.Clamp01(t * 900f);
        return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + noise() * 0.35f) * env * 0.8f;
    });

    /// <summary>Experience picked up: a bright blip. Played at rising pitch while pickups chain.</summary>
    public static AudioClip Xp => xp != null ? xp : xp = Tone("juice_xp", 0.08f, null, (t, _) =>
    {
        float w = 2f * Mathf.PI * 1046.5f * t;
        float env = Mathf.Exp(-t * 45f) * Mathf.Clamp01(t * 1500f);
        return (Mathf.Sin(w) + 0.25f * Mathf.Sin(w * 3f)) * env * 0.5f;
    });

    /// <summary>Gold picked up: the two-note coin "ding-ding".</summary>
    public static AudioClip Coin => coin != null ? coin : coin = Tone("juice_coin", 0.35f, null, (t, _) =>
        t < 0.06f ? Square(t, 987.77f) * Mathf.Exp(-t * 20f) * 0.22f
                  : Square(t - 0.06f, 1318.5f) * Mathf.Exp(-(t - 0.06f) * 11f) * 0.22f);

    /// <summary>Healed: three soft rising notes.</summary>
    public static AudioClip Heal => heal != null ? heal : heal = Tone("juice_heal", 0.5f, null, (t, _) =>
        Arpeggio(t, new[] { 523.25f, 659.25f, 783.99f }, 0.06f, 7f) * 0.4f);

    /// <summary>Level up: a quick bright major arpeggio.</summary>
    public static AudioClip LevelUp => levelUp != null ? levelUp : levelUp = Tone("juice_levelup", 0.8f, null, (t, _) =>
        Arpeggio(t, new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.055f, 5f) * 0.33f
        + (t >= 0.22f ? Square(t - 0.22f, 1046.5f) * Mathf.Exp(-(t - 0.22f) * 6f) * 0.06f : 0f));

    /// <summary>Player hurt: a low thud with a crunch.</summary>
    public static AudioClip Hurt => hurt != null ? hurt : hurt = Tone("juice_hurt", 0.22f, Seed(5), (t, noise) =>
    {
        float f = Mathf.Lerp(190f, 70f, t / 0.22f);
        float env = Mathf.Exp(-t * 17f) * Mathf.Clamp01(t * 800f);
        float crunch = noise() * Mathf.Exp(-t * 40f);
        return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.8f + crunch * 0.5f) * env;
    });

    /// <summary>Boss defeated: a long, deep boom.</summary>
    public static AudioClip BossDown => bossDown != null ? bossDown : bossDown = Tone("juice_bossdown", 1.6f, Seed(9), (t, noise) =>
    {
        float env = Mathf.Exp(-t * 2.6f) * Mathf.Clamp01(t * 300f);
        float f = Mathf.Lerp(90f, 38f, Mathf.Clamp01(t / 1.2f));
        return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.75f + noise() * 0.45f * Mathf.Exp(-t * 3.5f)) * env;
    });

    /// <summary>Swarm/ring warning: two quick alarm blips.</summary>
    public static AudioClip Warning => warning != null ? warning : warning = Tone("juice_warning", 0.5f, null, (t, _) =>
    {
        float local = Mathf.Repeat(t, 0.22f);
        if (t > 0.44f || local > 0.16f) return 0f;
        float env = Mathf.Exp(-local * 9f) * Mathf.Clamp01(local * 600f);
        return Square(local, 740f) * env * 0.22f;
    });

    static float Square(float t, float frequency)
    {
        // Softened square: a few odd harmonics, so it's chiptune-ish without being harsh.
        float w = 2f * Mathf.PI * frequency * t;
        return Mathf.Sin(w) + Mathf.Sin(3f * w) / 3f + Mathf.Sin(5f * w) / 5f;
    }

    static float Arpeggio(float t, float[] notes, float step, float decay)
    {
        float sum = 0f;
        for (int i = 0; i < notes.Length; i++)
        {
            float start = i * step;
            if (t < start) break;
            float local = t - start;
            float w = 2f * Mathf.PI * notes[i] * local;
            sum += (Mathf.Sin(w) + 0.3f * Mathf.Sin(2f * w)) * Mathf.Exp(-local * decay) * Mathf.Clamp01(local * 600f);
        }
        return sum;
    }

    static System.Random Seed(int seed) => new System.Random(seed);

    /// <summary>Renders <paramref name="sample"/>(time, noise) into a clip. noise() is low-passed white noise.</summary>
    static AudioClip Tone(string name, float seconds, System.Random rng, System.Func<float, System.Func<float>, float> sample)
    {
        float low = 0f;
        System.Func<float> noise = () =>
        {
            if (rng == null) return 0f;
            low += ((float)(rng.NextDouble() * 2.0 - 1.0) - low) * 0.35f;
            return low;
        };

        int length = Mathf.CeilToInt(seconds * RATE);
        var data = new float[length];
        int fade = Mathf.Min(length, RATE / 200); // 5 ms fade-out so nothing clicks
        for (int i = 0; i < length; i++)
        {
            float value = sample(i / (float)RATE, noise);
            if (i > length - fade) value *= (length - i) / (float)fade;
            data[i] = Mathf.Clamp(value, -1f, 1f);
        }
        var clip = AudioClip.Create(name, length, 1, RATE, false);
        clip.SetData(data, 0);
        return clip;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => pop = xp = coin = heal = levelUp = hurt = bossDown = null;
}
