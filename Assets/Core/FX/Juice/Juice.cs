using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gameplay feedback ("juice"): damage numbers, pixel shards, screen shake, the red screen-edge
/// pulse when hurt, and the synthesized pickup / kill / level-up sounds.
/// Everything is generated in code. One persistent runner is created at startup; it listens to
/// GameEvents for kills, level ups and boss defeats, and gameplay code calls the static methods
/// (EnemyHit, PlayerHit, Healed, GoldPicked, XpPicked) for the rest.
/// Respects GameSettings.DamageNumbers and GameSettings.ScreenShake.
/// </summary>
public static class Juice
{
    public enum NumberKind { Normal, Big, Player, Heal }

    static JuiceRunner runner;
    static bool quitting;
    static Shader shader;
    static readonly Dictionary<Color, Material> flashMaterials = new Dictionary<Color, Material>();
    static Material particleMaterial;

    static JuiceRunner Runner
    {
        get
        {
            if (runner == null && !quitting && Application.isPlaying)
            {
                var go = new GameObject("Juice");
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<JuiceRunner>();
            }
            return runner;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        runner = null;
        quitting = false;
        flashMaterials.Clear();
        particleMaterial = null;
        Application.quitting -= OnQuit;
        Application.quitting += OnQuit;
    }

    static void OnQuit() => quitting = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStartup() => _ = Runner;

    static Shader Shader => shader != null ? shader : shader = Resources.Load<Shader>("Juice/JuiceSolid");

    /// <summary>Material that paints a sprite solid <paramref name="color"/> (for hit flashes). Null if the shader is missing.</summary>
    public static Material FlashMaterial(Color color)
    {
        if (flashMaterials.TryGetValue(color, out Material material) && material != null) return material;
        if (Shader == null) return null;
        material = new Material(Shader) { name = "JuiceFlash", hideFlags = HideFlags.DontSave };
        material.SetColor("_Color", color);
        material.SetFloat("_TintByVertex", 0f);
        flashMaterials[color] = material;
        return material;
    }

    internal static Material ParticleMaterial
    {
        get
        {
            if (particleMaterial != null) return particleMaterial;
            if (Shader == null) return null;
            particleMaterial = new Material(Shader) { name = "JuiceParticle", hideFlags = HideFlags.DontSave };
            particleMaterial.SetColor("_Color", Color.white);
            particleMaterial.SetFloat("_TintByVertex", 1f);
            return particleMaterial;
        }
    }

    // ---- Called from gameplay code ----

    /// <summary>An enemy took damage: white flash, hit sparks, damage number.</summary>
    public static void EnemyHit(Enemy enemy, SpriteRenderer sprite, int damage)
    {
        if (damage <= 0 || enemy == null) return;
        HitFlash.Flash(sprite, Color.white, 0.07f);
        Runner?.OnEnemyHit(enemy, damage);
    }

    /// <summary>The player lost health: flash, shake, red screen edge, number, sound.</summary>
    public static void PlayerHit(IPlayer player, SpriteRenderer sprite, int damage)
    {
        if (damage <= 0 || player == null) return;
        HitFlash.Flash(sprite, new Color(1f, 0.35f, 0.35f), 0.12f);
        Runner?.OnPlayerHit(player, damage);
    }

    public static void Healed(Vector3 position, int amount) => Runner?.OnHealed(position, amount);
    public static void GoldPicked(Vector3 position) => Runner?.OnGold(position);
    public static void XpPicked(Vector3 position) => Runner?.OnXp(position);

    /// <summary>Shakes the camera, if screen shake is on. ~0.1 = a bump, ~0.5 = a big boss slam.</summary>
    public static void Shake(float strength) => Runner?.Shake(strength);

    /// <summary>Square pixel shards bursting out of <paramref name="position"/>.</summary>
    public static void Shards(Vector3 position, Color color, int count, float speed = 3.5f, float size = 0.11f) =>
        Runner?.EmitShards(position, color, count, speed, size);
}

/// <summary>The scene-independent object that owns the pools and plays the effects for <see cref="Juice"/>.</summary>
public class JuiceRunner : MonoBehaviour
{
    // Damage numbers
    const int MAX_NUMBERS = 70;
    const float NUMBER_LIFE = 0.7f;
    const float NUMBER_STACK_WINDOW = 0.18f; // hits on the same target this close together add up
    const float NUMBER_FONT_SIZE = 3.6f;
    const string NUMBER_SORTING_LAYER = "Top terrain";

    // Sounds
    const float POP_VOLUME = 0.32f;
    const float POP_MIN_GAP = 0.035f;
    const float XP_VOLUME = 0.22f;
    const float XP_MIN_GAP = 0.03f;
    const float XP_CHAIN_RESET = 0.6f;
    static readonly int[] XpScale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 }; // major pentatonic, two octaves

    // Screen edge
    const float LOW_HEALTH_FRACTION = 0.3f;

    class Popup
    {
        public TextMeshPro text;
        public Transform transform;
        public object key;
        public Vector3 origin;
        public float age;
        public int amount;
        public float scale;
        public bool active;
    }

    readonly List<Popup> popups = new List<Popup>();
    Material numberMaterial;
    TMP_FontAsset numberFont;

    ParticleSystem shards;
    CinemachineImpulseSource impulse;

    Image edge;
    float hurtPulse;

    float lastPopTime = -1f, lastXpTime = -1f;
    int xpChain;
    float averageHit = 10f;

    IPlayer player;

    void OnEnable()
    {
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.LevelUp += OnLevelUp;
        GameEvents.BossDefeated += OnBossDefeated;
        GameEvents.PlayerSpawned += OnPlayerSpawned;
    }

    void OnDisable()
    {
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.LevelUp -= OnLevelUp;
        GameEvents.BossDefeated -= OnBossDefeated;
        GameEvents.PlayerSpawned -= OnPlayerSpawned;
    }

    void OnPlayerSpawned(IPlayer spawned)
    {
        player = spawned;
        hurtPulse = 0f;
    }

    // ---------------- Hits ----------------

    public void OnEnemyHit(Enemy enemy, int damage)
    {
        Vector3 position = enemy.transform.position;
        EmitShards(position, Color.white, 2, 2.5f, 0.07f);

        // "Big" = well above the recent average, so it reads like a crit whatever the build's damage.
        bool big = damage >= averageHit * 1.8f && damage >= 5;
        averageHit = Mathf.Lerp(averageHit, damage, 0.05f);
        ShowNumber(enemy, position, damage, big ? Juice.NumberKind.Big : Juice.NumberKind.Normal);
    }

    public void OnPlayerHit(IPlayer hit, int damage)
    {
        Vector3 position = hit.transform.position;
        ShowNumber(hit, position, damage, Juice.NumberKind.Player);
        Shake(0.14f);
        hurtPulse = 1f;
        Play(JuiceSfx.Hurt, position, 0.6f, Random.Range(0.92f, 1.06f));
    }

    public void OnHealed(Vector3 position, int amount)
    {
        if (amount > 0) ShowNumber(null, position, amount, Juice.NumberKind.Heal);
        EmitShards(position, new Color(0.45f, 1f, 0.5f), 8, 2.5f, 0.09f);
        Play(JuiceSfx.Heal, position, 0.4f, 1f);
    }

    public void OnGold(Vector3 position)
    {
        EmitShards(position, new Color(1f, 0.85f, 0.3f), 5, 2.2f, 0.08f);
        Play(JuiceSfx.Coin, position, 0.3f, Random.Range(0.97f, 1.03f));
    }

    public void OnXp(Vector3 position)
    {
        float now = Time.unscaledTime;
        if (now - lastXpTime < XP_MIN_GAP) return;
        xpChain = now - lastXpTime > XP_CHAIN_RESET ? 0 : Mathf.Min(xpChain + 1, XpScale.Length - 1);
        lastXpTime = now;
        Play(JuiceSfx.Xp, position, XP_VOLUME, Mathf.Pow(2f, XpScale[xpChain] / 12f));
    }

    void OnEnemyKilled(Enemy enemy)
    {
        if (enemy == null) return;
        Vector3 position = enemy.transform.position;
        bool boss = enemy is Boss;

        // A quick white flash particle, then shards in the enemy's colour.
        EmitParticle(position, Vector3.zero, Color.white, boss ? 2.5f : 0.75f, 0.07f);
        EmitShards(position, enemy.JuiceColor, boss ? 40 : 8, boss ? 7f : 4f, boss ? 0.2f : 0.12f);

        float now = Time.unscaledTime;
        if (now - lastPopTime >= POP_MIN_GAP)
        {
            lastPopTime = now;
            Play(JuiceSfx.Pop, position, POP_VOLUME, Random.Range(0.85f, 1.15f));
        }
    }

    void OnLevelUp(int level)
    {
        Play(JuiceSfx.LevelUp, Vector3.zero, 0.45f, 1f);
        if (player == null || player.transform == null) return;
        Vector3 position = player.transform.position;
        var gold = new Color(1f, 0.85f, 0.35f);
        FxUtil.Burst(position, 2.2f, new Color(gold.r, gold.g, gold.b, 0.8f), 0.5f, ringOnly: true);
        EmitShards(position, gold, 18, 5f, 0.1f);
    }

    void OnBossDefeated()
    {
        Shake(0.9f);
        Play(JuiceSfx.BossDown, Vector3.zero, 0.8f, 1f);
    }

    // ---------------- Damage numbers ----------------

    void ShowNumber(object key, Vector3 position, int amount, Juice.NumberKind kind)
    {
        if (!GameSettings.DamageNumbers) return;

        // Stack quick repeated hits on the same target into one growing number.
        if (key != null)
        {
            foreach (Popup existing in popups)
            {
                if (!existing.active || existing.key != key || existing.age > NUMBER_STACK_WINDOW) continue;
                existing.amount += amount;
                existing.text.SetText("{0}", existing.amount);
                if (kind == Juice.NumberKind.Big) Style(existing, kind);
                existing.age = Mathf.Min(existing.age, 0.03f); // re-punch
                return;
            }
        }

        Popup popup = GetPopup();
        popup.key = key;
        popup.amount = amount;
        popup.age = 0f;
        popup.origin = position + new Vector3(Random.Range(-0.25f, 0.25f), 0.45f, 0f);
        popup.text.SetText("{0}", amount);
        Style(popup, kind);
        popup.transform.position = popup.origin;
        popup.active = true;
        popup.text.gameObject.SetActive(true);
    }

    static void Style(Popup popup, Juice.NumberKind kind)
    {
        switch (kind)
        {
            case Juice.NumberKind.Big: popup.text.color = new Color(1f, 0.82f, 0.25f); popup.scale = 1.45f; break;
            case Juice.NumberKind.Player: popup.text.color = new Color(1f, 0.32f, 0.3f); popup.scale = 1.25f; break;
            case Juice.NumberKind.Heal: popup.text.color = new Color(0.45f, 1f, 0.5f); popup.scale = 1.15f; break;
            default: popup.text.color = Color.white; popup.scale = 1f; break;
        }
    }

    Popup GetPopup()
    {
        Popup oldest = null;
        foreach (Popup popup in popups)
        {
            if (!popup.active) return popup;
            if (oldest == null || popup.age > oldest.age) oldest = popup;
        }
        if (popups.Count >= MAX_NUMBERS) return oldest;

        var go = new GameObject("DamageNumber");
        go.transform.SetParent(transform, false);
        var text = go.AddComponent<TextMeshPro>();
        if (numberFont == null) numberFont = TMP_Settings.defaultFontAsset;
        text.font = numberFont;
        if (numberMaterial == null && numberFont != null)
        {
            // Own copy of the font material with a dark outline, so the shared font asset is untouched.
            numberMaterial = new Material(numberFont.material) { name = "DamageNumberMaterial", hideFlags = HideFlags.DontSave };
            numberMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            numberMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            numberMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.08f, 0.04f, 0.06f, 1f));
            numberMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        }
        if (numberMaterial != null) text.fontSharedMaterial = numberMaterial;
        text.fontSize = NUMBER_FONT_SIZE;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(4f, 1f);
        var meshRenderer = text.GetComponent<MeshRenderer>();
        meshRenderer.sortingLayerName = NUMBER_SORTING_LAYER;
        meshRenderer.sortingOrder = 500;

        var created = new Popup { text = text, transform = go.transform };
        go.SetActive(false);
        popups.Add(created);
        return created;
    }

    void UpdateNumbers(float dt)
    {
        foreach (Popup popup in popups)
        {
            if (!popup.active) continue;
            popup.age += dt;
            float a = popup.age;
            if (a >= NUMBER_LIFE)
            {
                popup.active = false;
                popup.key = null;
                popup.text.gameObject.SetActive(false);
                continue;
            }

            // Pop in big, settle, drift up, fade out.
            float punch = a < 0.09f ? Mathf.Lerp(1.7f, 1f, a / 0.09f) : 1f;
            popup.transform.localScale = Vector3.one * (popup.scale * punch);
            popup.transform.position = popup.origin + Vector3.up * (0.7f * (1f - Mathf.Exp(-a * 5f)));
            float fadeStart = NUMBER_LIFE - 0.25f;
            Color color = popup.text.color;
            color.a = a < fadeStart ? 1f : 1f - (a - fadeStart) / 0.25f;
            popup.text.color = color;
        }
    }

    // ---------------- Particles ----------------

    ParticleSystem Shards
    {
        get
        {
            if (shards != null) return shards;
            Material material = Juice.ParticleMaterial;
            if (material == null) return null;

            var go = new GameObject("Shards");
            go.transform.SetParent(transform, false);
            go.SetActive(false); // configure before it first runs
            shards = go.AddComponent<ParticleSystem>();
            shards.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = shards.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;
            main.startSpeed = 0f;
            main.startLifetime = 0.4f;
            var emission = shards.emission;
            emission.enabled = false;
            var shape = shards.shape;
            shape.enabled = false;

            var size = shards.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var drag = shards.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 1000f;
            drag.drag = 6f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingLayerName = FxUtil.OVERLAY_LAYER;
            renderer.sortingOrder = 30;

            go.SetActive(true);
            shards.Play();
            return shards;
        }
    }

    public void EmitShards(Vector3 position, Color color, int count, float speed, float size)
    {
        position.z = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Random.insideUnitCircle.normalized;
            float s = speed * Random.Range(0.45f, 1.1f);
            Color tint = Color.Lerp(color, Color.white, Random.Range(0f, 0.25f));
            EmitParticle(position + (Vector3)(direction * 0.08f), direction * s, tint,
                size * Random.Range(0.7f, 1.3f), Random.Range(0.25f, 0.45f));
        }
    }

    void EmitParticle(Vector3 position, Vector3 velocity, Color color, float size, float lifetime)
    {
        ParticleSystem system = Shards;
        if (system == null) return;
        var emit = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startColor = color,
            startSize = size,
            startLifetime = lifetime,
            applyShapeToPosition = false,
        };
        system.Emit(emit, 1);
    }

    // ---------------- Shake ----------------

    public void Shake(float strength)
    {
        if (!GameSettings.ScreenShake || strength <= 0f) return;
        if (impulse == null)
        {
            impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.18f;
            impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        }
        Vector2 direction = Random.insideUnitCircle.normalized;
        impulse.GenerateImpulseWithVelocity(new Vector3(direction.x, direction.y, 0f) * strength);
    }

    // ---------------- Screen edge ----------------

    Image Edge
    {
        get
        {
            if (edge != null) return edge;
            var canvasGo = new GameObject("JuiceCanvas", typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50; // under the HUD and menus

            var imageGo = new GameObject("HurtEdge", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)imageGo.transform;
            rect.SetParent(canvasGo.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            edge = imageGo.GetComponent<Image>();
            edge.sprite = MakeEdgeSprite();
            edge.raycastTarget = false;
            edge.color = Color.clear;
            return edge;
        }
    }

    static Sprite MakeEdgeSprite()
    {
        const int SIZE = 128;
        var texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "JuiceHurtEdge",
        };
        var pixels = new Color32[SIZE * SIZE];
        for (int y = 0; y < SIZE; y++)
        {
            for (int x = 0; x < SIZE; x++)
            {
                // Distance to the nearest edge (squarish vignette), 0 at the border, 1 at the centre.
                float u = x / (SIZE - 1f), v = y / (SIZE - 1f);
                float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 2f;
                float k = Mathf.Clamp01(d / 0.35f);
                float smooth = k * k * (3f - 2f * k); // smoothstep: 0 at the border, 1 from 35% inwards
                float alpha = Mathf.Pow(1f - smooth, 1.6f);
                pixels[y * SIZE + x] = new Color32(255, 30, 30, (byte)(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, SIZE, SIZE), new Vector2(0.5f, 0.5f));
    }

    void UpdateEdge()
    {
        bool playing = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Playing;
        // IPlayer is an interface, so "!= null" skips Unity's destroyed-object check; test the Object itself.
        if (player is Object playerObject && playerObject == null) player = null;
        bool alive = player != null && player.Health != null && !player.Health.IsDead;

        float alpha = 0f;
        if (alive && GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.MainMenu)
        {
            hurtPulse = Mathf.Max(0f, hurtPulse - Time.unscaledDeltaTime * (playing ? 3f : 0f));
            alpha = hurtPulse * 0.42f;

            float fraction = player.Health.Current / (float)Mathf.Max(1, player.Health.Max);
            if (fraction <= LOW_HEALTH_FRACTION)
            {
                float danger = 1f - fraction / LOW_HEALTH_FRACTION; // 0 at the threshold, 1 near death
                float throb = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(4f, 8f, danger));
                alpha = Mathf.Max(alpha, Mathf.Lerp(0.12f, 0.35f, danger) * (0.6f + 0.4f * throb));
            }
        }
        else hurtPulse = 0f;

        if (alpha <= 0.001f && edge == null) return;
        Edge.color = new Color(1f, 1f, 1f, alpha);
    }

    // ---------------- Audio ----------------

    static void Play(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySoundEffect(clip, position, volume, pitch);
    }

    void Update()
    {
        UpdateNumbers(Time.deltaTime);
        UpdateEdge();
    }
}
