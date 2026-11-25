using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Shared behaviour for the player's ranged weapons: aiming with mouse or right stick, firing on
/// a cooldown, firing extra shots for each point of ProjectileCount, and pooling projectiles.
/// </summary>
public abstract class RangedWeapon : MonoBehaviour, IWeapon
{
    const string ACTION_MAP = "Player";
    const string LOOK_ACTION = "Look";
    const string ATTACK_ACTION = "Attack";
    const string JOYSTICK_LOOK_ACTION = "JoystickLook";
    const string GAMEPAD_SCHEME = "Gamepad";
    const string KM_SCHEME = "Keyboard&Mouse";
    const float EXTRA_SHOT_DELAY_FRACTION = 0.25f; // of the attack cooldown, between extra shots
    const float RECALL_DELAY = 5f;

    [FormerlySerializedAs("shotPoint")]
    [FormerlySerializedAs("axePos")]
    [SerializeField] protected Transform firePoint;
    [FormerlySerializedAs("arrow")]
    [FormerlySerializedAs("axe")]
    [SerializeField] protected GameObject projectilePrefab;
    [SerializeField] protected float launchForce;
    [SerializeField] protected float timeBtwAttack;
    [SerializeField] protected float startTimeBtwAttack;
    [Tooltip("Renderer showing the weapon. Its sprite is swapped when a powerup changes the projectile.")]
    [SerializeField] protected SpriteRenderer weaponGraphic;

    protected IPlayer owner;
    /// <summary>World point under the mouse when aiming with keyboard & mouse; null with a gamepad.</summary>
    protected Vector2? aimWorldPoint;
    PlayerInput playerInput;
    InputAction attack;
    InputAction look;
    InputAction joystickLook;

    readonly Queue<GameObject> pool = new Queue<GameObject>();
    readonly List<GameObject> inFlight = new List<GameObject>();
    // Each launch gets an id so a stale recall timer can't recall a projectile that was relaunched.
    readonly Dictionary<GameObject, int> launchIds = new Dictionary<GameObject, int>();
    int nextLaunchId;

    protected abstract int PoolSize { get; }

    /// <summary>Fire point used if none is assigned in the inspector.</summary>
    protected abstract Transform DefaultFirePoint();

    /// <summary>Called after a projectile is positioned and activated, before it gets velocity.</summary>
    protected virtual void OnLaunch(GameObject projectile) { }

    protected virtual void Awake()
    {
        owner = GetComponentInParent<IPlayer>();
        if (owner == null && GameManager.Instance != null) owner = GameManager.Instance.Player;

        playerInput = GetComponentInParent<PlayerInput>();
        InputActionMap map = playerInput.actions.FindActionMap(ACTION_MAP);
        attack = map.FindAction(ATTACK_ACTION);
        look = map.FindAction(LOOK_ACTION);
        joystickLook = map.FindAction(JOYSTICK_LOOK_ACTION);

        if (firePoint == null) firePoint = DefaultFirePoint();
        FillPool();
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        Aim();

        if (timeBtwAttack > 0)
        {
            timeBtwAttack -= Time.deltaTime;
            return;
        }

        if (attack.IsPressed())
        {
            timeBtwAttack = Cooldown;
            FireVolley();
        }
    }

    float Cooldown => owner != null ? owner.Stats.ScaleCooldown(startTimeBtwAttack) : startTimeBtwAttack;

    void Aim()
    {
        if (playerInput.currentControlScheme == GAMEPAD_SCHEME)
        {
            Vector2 stick = joystickLook.ReadValue<Vector2>();
            if (stick != Vector2.zero) transform.right = stick;
            aimWorldPoint = null;
        }
        else if (playerInput.currentControlScheme == KM_SCHEME)
        {
            Vector2 mouse = Camera.main.ScreenToWorldPoint(look.ReadValue<Vector2>());
            transform.right = mouse - (Vector2)transform.position;
            aimWorldPoint = mouse;
        }
    }

    void FireVolley()
    {
        int count = owner != null ? Mathf.Max(1, owner.Stats[StatType.ProjectileCount].IntValue) : 1;
        Launch();
        for (int i = 1; i < count; i++)
        {
            StartCoroutine(LaunchAfter(Cooldown * EXTRA_SHOT_DELAY_FRACTION * i));
        }
    }

    IEnumerator LaunchAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        Launch();
    }

    void Launch()
    {
        if (pool.Count == 0) return;

        GameObject projectile = pool.Dequeue();
        inFlight.Add(projectile);
        int launchId = ++nextLaunchId;
        launchIds[projectile] = launchId;

        projectile.transform.SetPositionAndRotation(firePoint.position, firePoint.rotation);
        // Reset scale too: a projectile that was stuck in an enemy when it flipped (enemies flip by
        // negating localScale.x) comes back mirrored, which would draw it flying backwards.
        projectile.transform.localScale = projectilePrefab.transform.localScale;
        if (projectile.TryGetComponent(out Projectile p)) p.Owner = owner;
        projectile.SetActive(true);
        OnLaunch(projectile);
        projectile.GetComponent<Rigidbody2D>().linearVelocity = transform.right * launchForce;

        StartCoroutine(RecallAfter(RECALL_DELAY, projectile, launchId));
    }

    IEnumerator RecallAfter(float seconds, GameObject projectile, int launchId)
    {
        yield return new WaitForSeconds(seconds);
        if (projectile != null && launchIds.TryGetValue(projectile, out int current) && current == launchId)
        {
            Recall(projectile);
        }
    }

    /// <summary>Returns a projectile to the pool (e.g. when the player picks up a thrown axe).</summary>
    public void Recall(GameObject projectile)
    {
        inFlight.Remove(projectile);
        launchIds.Remove(projectile);
        projectile.transform.SetParent(null);
        projectile.SetActive(false);
        if (!pool.Contains(projectile)) pool.Enqueue(projectile);
    }

    public void EquipProjectile(GameObject newProjectilePrefab, Sprite weaponSprite)
    {
        foreach (GameObject projectile in pool) Destroy(projectile);
        foreach (GameObject projectile in inFlight) if (projectile != null) Destroy(projectile);
        pool.Clear();
        inFlight.Clear();
        launchIds.Clear();

        projectilePrefab = newProjectilePrefab;
        FillPool();

        if (weaponSprite != null && weaponGraphic != null) weaponGraphic.sprite = weaponSprite;
    }

    void FillPool()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            GameObject projectile = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
            projectile.SetActive(false);
            pool.Enqueue(projectile);
        }
    }

    void OnDestroy()
    {
        // Pooled projectiles live at the scene root; clean them up with the weapon.
        foreach (GameObject projectile in pool) if (projectile != null) Destroy(projectile);
        foreach (GameObject projectile in inFlight) if (projectile != null) Destroy(projectile);
    }
}
