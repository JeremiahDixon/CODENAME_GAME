using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Player-facing audio and display settings, saved in PlayerPrefs and applied on startup.
/// Master volume drives AudioListener.volume; music and SFX volumes are read by SoundManager
/// (and anything else that plays sound) through <see cref="MusicVolume"/> / <see cref="SfxVolume"/>.
/// </summary>
public static class GameSettings
{
    public enum WindowMode { Fullscreen, Borderless, Windowed }

    /// <summary>Raised whenever any setting changes (after it has been applied).</summary>
    public static event Action Changed;

    const string MASTER_KEY = "Settings_MasterVolume";
    const string MUSIC_KEY = "Settings_MusicVolume";
    const string SFX_KEY = "Settings_SfxVolume";
    const string WINDOW_MODE_KEY = "Settings_WindowMode";
    const string RES_WIDTH_KEY = "Settings_ResWidth";
    const string RES_HEIGHT_KEY = "Settings_ResHeight";
    const string VSYNC_KEY = "Settings_VSync";
    const string FPS_CAP_KEY = "Settings_FpsCap";
    const string DAMAGE_NUMBERS_KEY = "Settings_DamageNumbers";
    const string SCREEN_SHAKE_KEY = "Settings_ScreenShake";
    const string TUTORIAL_HINTS_KEY = "Settings_TutorialHints";

    /// <summary>Frame-rate cap choices; 0 = unlimited. Only used while VSync is off.</summary>
    public static readonly int[] FpsCapOptions = { 30, 60, 120, 144, 165, 240, 0 };

    public static float MasterVolume { get; private set; } = 1f;
    public static float MusicVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;
    public static WindowMode Window { get; private set; } = WindowMode.Borderless;
    public static Vector2Int Resolution { get; private set; }
    public static bool VSync { get; private set; } = true;
    public static int FpsCap { get; private set; } = 0;
    public static bool DamageNumbers { get; private set; } = true;
    public static bool ScreenShake { get; private set; } = true;
    public static bool TutorialHints { get; private set; } = true;

    static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LoadOnStartup()
    {
        loaded = false;
        Load();
    }

    public static void Load()
    {
        if (loaded) return;
        loaded = true;

        MasterVolume = PlayerPrefs.GetFloat(MASTER_KEY, 1f);
        MusicVolume = PlayerPrefs.GetFloat(MUSIC_KEY, 1f);
        SfxVolume = PlayerPrefs.GetFloat(SFX_KEY, 1f);
        Window = (WindowMode)Mathf.Clamp(PlayerPrefs.GetInt(WINDOW_MODE_KEY, (int)ModeFromUnity(Screen.fullScreenMode)), 0, 2);
        Resolution = new Vector2Int(
            PlayerPrefs.GetInt(RES_WIDTH_KEY, Screen.currentResolution.width),
            PlayerPrefs.GetInt(RES_HEIGHT_KEY, Screen.currentResolution.height));
        VSync = PlayerPrefs.GetInt(VSYNC_KEY, 1) == 1;
        FpsCap = PlayerPrefs.GetInt(FPS_CAP_KEY, 0);
        DamageNumbers = PlayerPrefs.GetInt(DAMAGE_NUMBERS_KEY, 1) == 1;
        ScreenShake = PlayerPrefs.GetInt(SCREEN_SHAKE_KEY, 1) == 1;
        TutorialHints = PlayerPrefs.GetInt(TUTORIAL_HINTS_KEY, 1) == 1;

        ApplyAudio();
        ApplyFrameRate();
        // In the editor the Game view owns the window, so leave it alone.
        if (!Application.isEditor) ApplyScreen();
    }

    #region Audio

    public static void SetMasterVolume(float value) => SetVolume(MASTER_KEY, value, v => MasterVolume = v);
    public static void SetMusicVolume(float value) => SetVolume(MUSIC_KEY, value, v => MusicVolume = v);
    public static void SetSfxVolume(float value) => SetVolume(SFX_KEY, value, v => SfxVolume = v);

    static void SetVolume(string key, float value, Action<float> assign)
    {
        value = Mathf.Clamp01(value);
        assign(value);
        PlayerPrefs.SetFloat(key, value);
        ApplyAudio();
        Changed?.Invoke();
    }

    static void ApplyAudio() => AudioListener.volume = MasterVolume;

    #endregion

    #region Gameplay

    public static void SetDamageNumbers(bool on)
    {
        DamageNumbers = on;
        PlayerPrefs.SetInt(DAMAGE_NUMBERS_KEY, on ? 1 : 0);
        Changed?.Invoke();
    }

    public static void SetScreenShake(bool on)
    {
        ScreenShake = on;
        PlayerPrefs.SetInt(SCREEN_SHAKE_KEY, on ? 1 : 0);
        Changed?.Invoke();
    }

    /// <summary>Turning hints back on replays them from the start (see OnboardingHints).</summary>
    public static void SetTutorialHints(bool on)
    {
        if (on && !TutorialHints) OnboardingHints.ResetSeen();
        TutorialHints = on;
        PlayerPrefs.SetInt(TUTORIAL_HINTS_KEY, on ? 1 : 0);
        Changed?.Invoke();
    }

    #endregion

    #region Display

    /// <summary>Distinct resolutions the main display supports, smallest first.</summary>
    public static List<Vector2Int> AvailableResolutions()
    {
        var list = new List<Vector2Int>();
        foreach (UnityEngine.Resolution r in Screen.resolutions)
        {
            var size = new Vector2Int(r.width, r.height);
            if (!list.Contains(size)) list.Add(size);
        }
        if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    public static void SetWindowMode(WindowMode mode)
    {
        Window = mode;
        PlayerPrefs.SetInt(WINDOW_MODE_KEY, (int)mode);
        ApplyScreen();
        Changed?.Invoke();
    }

    public static void SetResolution(Vector2Int size)
    {
        Resolution = size;
        PlayerPrefs.SetInt(RES_WIDTH_KEY, size.x);
        PlayerPrefs.SetInt(RES_HEIGHT_KEY, size.y);
        ApplyScreen();
        Changed?.Invoke();
    }

    public static void SetVSync(bool on)
    {
        VSync = on;
        PlayerPrefs.SetInt(VSYNC_KEY, on ? 1 : 0);
        ApplyFrameRate();
        Changed?.Invoke();
    }

    public static void SetFpsCap(int cap)
    {
        FpsCap = Mathf.Max(0, cap);
        PlayerPrefs.SetInt(FPS_CAP_KEY, FpsCap);
        ApplyFrameRate();
        Changed?.Invoke();
    }

    /// <summary>
    /// False on WebGL: the browser page owns the canvas size, and calling Screen.SetResolution there
    /// desyncs the backbuffer from the canvas (the game renders into a corner of the frame).
    /// </summary>
    public static bool SupportsDisplaySettings => Application.platform != RuntimePlatform.WebGLPlayer;

    static void ApplyScreen()
    {
        if (!SupportsDisplaySettings) return;
        Vector2Int size = Resolution;
        // Borderless always runs at the desktop resolution.
        if (Window == WindowMode.Borderless || size.x <= 0 || size.y <= 0)
            size = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
        Screen.SetResolution(size.x, size.y, ModeToUnity(Window));
    }

    static void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = VSync || FpsCap <= 0 ? -1 : FpsCap;
    }

    static FullScreenMode ModeToUnity(WindowMode mode) => mode switch
    {
        WindowMode.Fullscreen => FullScreenMode.ExclusiveFullScreen,
        WindowMode.Windowed => FullScreenMode.Windowed,
        _ => FullScreenMode.FullScreenWindow,
    };

    static WindowMode ModeFromUnity(FullScreenMode mode) => mode switch
    {
        FullScreenMode.ExclusiveFullScreen => WindowMode.Fullscreen,
        FullScreenMode.Windowed => WindowMode.Windowed,
        FullScreenMode.MaximizedWindow => WindowMode.Windowed,
        _ => WindowMode.Borderless,
    };

    #endregion

    public static void Save() => PlayerPrefs.Save();
}
