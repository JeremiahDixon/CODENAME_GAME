using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Persistent audio manager. Plays one-shot sound effects from a pool of AudioSources (instead of
/// creating and destroying one per sound), and plays menu music only while in the main menu.
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Tooltip("Template AudioSource copied for each pooled sound-effect voice.")]
    [SerializeField] AudioSource soundEffectObject;
    [Tooltip("Maximum simultaneous sound effects. When all are busy, the oldest is reused.")]
    [SerializeField] int maxVoices = 24;

    readonly List<AudioSource> voices = new List<AudioSource>();
    int nextVoiceToSteal;
    AudioSource music;
    float musicBaseVolume = 1f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        music = GetComponent<AudioSource>();
        if (music != null) musicBaseVolume = music.volume;
        ApplyMusicVolume();
    }

    void OnEnable()
    {
        if (Instance != this) return;
        GameEvents.StateChanged += OnStateChanged;
        GameSettings.Changed += ApplyMusicVolume;
    }

    void OnDisable()
    {
        GameEvents.StateChanged -= OnStateChanged;
        GameSettings.Changed -= ApplyMusicVolume;
    }

    void ApplyMusicVolume()
    {
        if (music != null) music.volume = musicBaseVolume * GameSettings.MusicVolume;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlaySoundEffect(AudioClip clip, Transform spawnTransform, float volume) =>
        PlaySoundEffect(clip, spawnTransform != null ? spawnTransform.position : Vector3.zero, volume, 1f);

    public void PlaySoundEffect(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        if (clip == null) return;

        AudioSource voice = GetFreeVoice();
        voice.transform.position = position;
        voice.clip = clip;
        voice.volume = volume * GameSettings.SfxVolume;
        voice.pitch = pitch;
        voice.Play();
    }

    AudioSource GetFreeVoice()
    {
        foreach (AudioSource voice in voices)
        {
            if (!voice.isPlaying) return voice;
        }

        if (voices.Count < maxVoices)
        {
            AudioSource voice = Instantiate(soundEffectObject, transform);
            voices.Add(voice);
            return voice;
        }

        AudioSource stolen = voices[nextVoiceToSteal];
        nextVoiceToSteal = (nextVoiceToSteal + 1) % voices.Count;
        stolen.Stop();
        return stolen;
    }

    void OnStateChanged(GameManager.GameState previous, GameManager.GameState current)
    {
        if (music == null) return;
        bool inMenu = current == GameManager.GameState.MainMenu;
        if (music.enabled != inMenu) music.enabled = inMenu;
    }
}
