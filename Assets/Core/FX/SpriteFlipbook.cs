using UnityEngine;

/// <summary>
/// Loops a sprite animation without an Animator. Frames can be assigned directly or loaded from a
/// PixelMobs sheet by name (e.g. "BatA") from Resources/Mob.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFlipbook : MonoBehaviour
{
    [SerializeField] Sprite[] frames;
    [Tooltip("PixelMobs sheet to load when no frames are assigned, e.g. \"BatA\".")]
    [SerializeField] string mobSheet;
    [Tooltip("First frame of the sheet to use, and how many (-1 = all).")]
    [SerializeField] int firstFrame;
    [SerializeField] int frameCount = -1;
    [SerializeField] float framesPerSecond = 8f;
    [Tooltip("Start each object on a random frame so groups don't animate in sync.")]
    [SerializeField] bool randomStart = true;

    SpriteRenderer spriteRenderer;
    float time;

    public float FramesPerSecond { get => framesPerSecond; set => framesPerSecond = value; }

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if ((frames == null || frames.Length == 0) && !string.IsNullOrEmpty(mobSheet))
        {
            frames = FxUtil.LoadMobFrames(mobSheet, firstFrame, frameCount);
        }
    }

    void OnEnable()
    {
        time = randomStart ? Random.value * 10f : 0f;
    }

    /// <summary>Switches to another set of frames (e.g. a different form).</summary>
    public void SetFrames(Sprite[] newFrames, float fps = -1f)
    {
        frames = newFrames;
        if (fps > 0f) framesPerSecond = fps;
        time = 0f;
        Refresh();
    }

    /// <summary>Loads frames from a PixelMobs sheet (used when building objects in code).</summary>
    public void Configure(string sheet, int first, int count, float fps)
    {
        mobSheet = sheet;
        firstFrame = first;
        frameCount = count;
        framesPerSecond = fps;
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        frames = FxUtil.LoadMobFrames(sheet, first, count);
        Refresh();
    }

    void Update()
    {
        time += Time.deltaTime;
        Refresh();
    }

    void Refresh()
    {
        if (frames == null || frames.Length == 0 || spriteRenderer == null) return;
        spriteRenderer.sprite = frames[(int)(time * framesPerSecond) % frames.Length];
    }
}
