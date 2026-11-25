using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class VSPlayer : MonoBehaviour, IPlayer
{
    const string SWORD_TRIGGER = "isAttackingTrigger";
    const string IS_ATTACKING = "isAttacking";
    const string COMBO_STEP = "comboStep";
    const string WALKING = "isWalking";
    const string IDLE = "isIdle";
    const string DEAD = "isDead";
    const string ACTION_MAP = "Player";
    const string LOOK_ACTION = "Look";
    const string MOVE_ACTION = "Move";
    const string SWORD_ATTACK_ACTION = "SwordAttack";
    const string JOYSTICK_LOOK_ACTION = "JoystickLook";
    const string DASH_ACTION = "DASH";
    const string GAMEPAD_SCHEME = "Gamepad";
    const string KM_SCHEME = "Keyboard&Mouse";
    const int MAX_COMBO_STEP = 3;
    const float COMBO_BUFFER_WINDOW = 0.7f;
    const float STEP_SOUND_VOLUME = 0.05f;
    const int MIN_DAMAGE_TAKEN = 1;
    const float MAX_ARMOR = 0.75f; // Armor can never block more than this fraction of a hit.
    const int LIFESTEAL_HEAL = 3;

    [Tooltip("Class used when none was chosen in the menu (e.g. playing the scene directly).")]
    [SerializeField] ClassSO classSo;

    [Header("Melee")]
    [Tooltip("Classes whose attacks come from other components (e.g. Reaper, Tinkerer) turn this off.")]
    [SerializeField] bool hasMeleeCombo = true;
    [SerializeField] Transform attackPos;
    [SerializeField] Transform attackPosLeft;
    [SerializeField] LayerMask whatIsEnemies;
    [SerializeField] LayerMask whatIsTerrain;
    [SerializeField] float attackRange;
    [SerializeField] float knockbackForce = 5f;
    [SerializeField] float knockbackDuration = 0.2f;
    [SerializeField] float maxComboDelay = 0.8f;
    [SerializeField] float timeBtwAttack;

    [Header("Audio")]
    [SerializeField] AudioClip[] steppingClips;
    [SerializeField] float stepLength;
    [SerializeField] float stepTimer;

    public ClassSO Class { get; private set; }
    public PlayerStats Stats { get; private set; }
    public Health Health { get; private set; }

    Rigidbody2D myRigid;
    Animator anim;
    SpriteRenderer spriteRenderer;
    Unity.Cinemachine.CinemachineImpulseSource impulseSource;
    IWeapon weapon;
    readonly Dictionary<GameObject, HammerSpin> orbitals = new Dictionary<GameObject, HammerSpin>();

    PlayerInput playerInput;
    InputActionAsset playerControls;
    InputAction move;
    InputAction look;
    InputAction dash;
    InputAction swordAttack;
    InputAction joysticklook;

    Vector2 inputVector;
    bool facingRight = true;

    // Dash
    float dashTimeLeft;
    float dashCooldownLeft;
    bool IsDashing => dashTimeLeft > 0f;

    // Melee combo
    int comboStep;
    float comboTimer;
    bool isAttacking;
    bool bufferedInput;
    float animationProgress;
    bool shouldBeDamaging;
    readonly HashSet<GameObject> hitThisSwing = new HashSet<GameObject>();
    readonly List<Collider2D> overlapResults = new List<Collider2D>();

    // Knockback
    Vector2 knockbackDirection;
    float knockbackTimeLeft;
    float knockbackSpeed;

    void Awake()
    {
        myRigid = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        impulseSource = GetComponent<Unity.Cinemachine.CinemachineImpulseSource>();
        playerInput = GetComponent<PlayerInput>();
        playerControls = playerInput.actions;
        weapon = GetComponentInChildren<IWeapon>(true);

        Class = GameManager.Instance != null && GameManager.Instance.SelectedClass != null
            ? GameManager.Instance.SelectedClass
            : classSo;

        Stats = new PlayerStats(Class);
        Health = new Health(Class.baseHp);
        Health.Died += OnDied;

        if (Class.sprite != null) spriteRenderer.sprite = Class.sprite;
    }

    void Start()
    {
        var context = GameplayContext.Current;
        if (context != null && context.PlayerCamera != null)
        {
            context.PlayerCamera.Follow(transform);
        }
    }

    void OnEnable()
    {
        var map = playerControls.FindActionMap(ACTION_MAP);
        move = map.FindAction(MOVE_ACTION);
        look = map.FindAction(LOOK_ACTION);
        dash = map.FindAction(DASH_ACTION);
        joysticklook = map.FindAction(JOYSTICK_LOOK_ACTION);
        swordAttack = map.FindAction(SWORD_ATTACK_ACTION);
        playerControls.Enable();
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.LevelUp += OnLevelUp;
    }

    void OnDisable()
    {
        if (playerControls != null) playerControls.Disable();
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.LevelUp -= OnLevelUp;
    }

    /// <summary>Passive growth from the class, on top of whatever powerup is picked this level.</summary>
    void OnLevelUp(int level)
    {
        if (Health.IsDead) return;
        if (Class.hpPerLevel > 0) Health.IncreaseMax(Class.hpPerLevel, healByAmount: true);
        if (Class.damagePerLevel > 0f)
        {
            Stats.AddModifier(StatType.DamageMultiplier, new StatModifier(ModifierKind.PercentAdd, Class.damagePerLevel, this));
        }
    }

    void OnEnemyKilled(Enemy enemy)
    {
        if (Random.value < Stats.Get(StatType.LifestealChance)) Heal(LIFESTEAL_HEAL);
    }

    void OnDestroy()
    {
        if (Health != null) Health.Died -= OnDied;
    }

    void Update()
    {
        if (!GameManager.IsPlaying) return;

        inputVector = move.ReadValue<Vector2>();

        UpdateDash();
        UpdateFacing();
        UpdateLocomotionAnimation();

        if (!hasMeleeCombo) return;

        if (timeBtwAttack <= 0)
        {
            HandleCombatInput();
            TickComboTimer();
        }
        else
        {
            timeBtwAttack -= Time.deltaTime;
        }
    }

    void FixedUpdate()
    {
        if (!GameManager.IsPlaying) return;

        float speed = Stats.Get(StatType.MoveSpeed) + (IsDashing ? Stats.Get(StatType.DashSpeed) : 0f);
        myRigid.MovePosition(myRigid.position + inputVector * speed * Time.fixedDeltaTime);

        if (knockbackTimeLeft > 0f)
        {
            transform.position += (Vector3)(knockbackDirection * knockbackSpeed * Time.fixedDeltaTime);
            knockbackTimeLeft -= Time.fixedDeltaTime;
        }
    }

    void UpdateDash()
    {
        if (dashCooldownLeft > 0f) dashCooldownLeft -= Time.deltaTime;

        if (IsDashing)
        {
            dashTimeLeft -= Time.deltaTime;
            if (!IsDashing) dashCooldownLeft = Stats.Get(StatType.DashCooldown);
        }
        else if (dash.WasPressedThisFrame() && dashCooldownLeft <= 0f)
        {
            dashTimeLeft = Stats.Get(StatType.DashLength);
        }
    }

    void UpdateFacing()
    {
        float lookX;
        if (playerInput.currentControlScheme == GAMEPAD_SCHEME)
        {
            Vector2 joystickPos = joysticklook.ReadValue<Vector2>();
            if (joystickPos == Vector2.zero) return;
            lookX = joystickPos.x;
        }
        else if (playerInput.currentControlScheme == KM_SCHEME)
        {
            Vector2 mousePosition = Camera.main.ScreenToWorldPoint(look.ReadValue<Vector2>());
            lookX = mousePosition.x - transform.position.x;
        }
        else
        {
            return;
        }

        if (lookX > 0 && !facingRight) Flip();
        else if (lookX < 0 && facingRight) Flip();
    }

    void UpdateLocomotionAnimation()
    {
        bool moving = inputVector != Vector2.zero;
        anim.SetBool(WALKING, moving);
        anim.SetBool(IDLE, !moving);

        if (!moving)
        {
            stepTimer = .15f;
            return;
        }

        stepTimer += Time.deltaTime;
        if (stepTimer > stepLength && steppingClips.Length > 0)
        {
            var clip = steppingClips[Random.Range(0, steppingClips.Length)];
            SoundManager.Instance.PlaySoundEffect(clip, transform, STEP_SOUND_VOLUME);
            stepTimer = 0f;
        }
    }

    void Flip()
    {
        facingRight = !facingRight;
        spriteRenderer.flipX = !facingRight;
    }

    #region Melee combo

    void HandleCombatInput()
    {
        if (!swordAttack.WasPressedThisFrame()) return;

        if (!isAttacking)
        {
            isAttacking = true;
            comboStep = 1;
            comboTimer = maxComboDelay;
            anim.SetInteger(COMBO_STEP, comboStep);
            anim.SetBool(IS_ATTACKING, true);
            anim.SetTrigger(SWORD_TRIGGER);
        }
        else if (comboStep < MAX_COMBO_STEP && comboTimer > 0)
        {
            // Buffer the input while the current swing is still early; chain immediately otherwise.
            if (animationProgress < COMBO_BUFFER_WINDOW) bufferedInput = true;
            else TriggerNextAttack();
        }
    }

    void TriggerNextAttack()
    {
        comboStep++;
        comboTimer = maxComboDelay;
        anim.SetInteger(COMBO_STEP, comboStep);
        anim.SetTrigger(SWORD_TRIGGER);
        bufferedInput = false;
    }

    void TickComboTimer()
    {
        if (!isAttacking) return;

        comboTimer -= Time.deltaTime;
        if (comboTimer <= 0) EndCombo();
    }

    void EndCombo()
    {
        isAttacking = false;
        comboStep = 0;
        bufferedInput = false;
        anim.SetBool(IS_ATTACKING, false);
        timeBtwAttack = Stats.ScaleCooldown(Stats.Get(StatType.AttackCooldown));
    }

    // Animation event
    public void OnAttackAnimationEnd()
    {
        if (comboStep >= MAX_COMBO_STEP || comboTimer <= 0) EndCombo();
        else if (bufferedInput) TriggerNextAttack();
        else timeBtwAttack = Stats.ScaleCooldown(Stats.Get(StatType.AttackCooldown));
    }

    // Animation event. progress ranges from 0 to 1.
    public void UpdateAnimationProgress(float progress)
    {
        animationProgress = progress;
    }

    // Animation event: deals damage every frame until AttackStop, hitting each target at most once.
    public IEnumerator DamageWhileAttackingIsActive()
    {
        shouldBeDamaging = true;
        bool shook = false;
        int damage = Stats.ScaleDamage(Stats[StatType.AttackStrength].IntValue);
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = whatIsEnemies | whatIsTerrain, useTriggers = true };

        while (shouldBeDamaging)
        {
            Vector2 center = facingRight ? attackPos.position : attackPosLeft.position;
            Physics2D.OverlapCircle(center, attackRange, filter, overlapResults);

            foreach (var hit in overlapResults)
            {
                GameObject target = hit.gameObject;
                if (!hitThisSwing.Add(target)) continue;

                if (target.TryGetComponent(out IEnemy enemy))
                {
                    if (!shook)
                    {
                        impulseSource.GenerateImpulse(new Vector3(0, -0.1f, 0));
                        shook = true;
                    }
                    if (enemy.CanBeKnockedBack)
                    {
                        enemy.ApplyKnockback(target.transform.position - transform.position, knockbackForce, knockbackDuration);
                    }
                    enemy.TakeDamage(damage);
                }
                else if (target.TryGetComponent(out Damagable damagable))
                {
                    damagable.TakeDamage(damage);
                }
            }
            yield return null;
        }
        hitThisSwing.Clear();
    }

    // Animation event
    public void AttackStop()
    {
        shouldBeDamaging = false;
    }

    // Animation event
    void Freeze()
    {
        myRigid.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezePositionY;
    }

    #endregion

    #region IPlayer

    public void TakeDamage(int amount)
    {
        if (amount <= 0) return;
        // Enemy damage scaling is applied here so every source (melee, projectiles, hazards, bosses)
        // is covered. Armor then blocks a percentage, so it stays useful as enemies scale up.
        int scaled = EnemyScaling.ScaleDamage(amount);
        float armor = Mathf.Clamp(Stats.Get(StatType.Armor), 0f, MAX_ARMOR);
        int taken = Mathf.RoundToInt(scaled * (1f - armor));
        Health.TakeDamage(Mathf.Max(MIN_DAMAGE_TAKEN, taken));
    }

    public void Heal(int amount) => Health.Heal(amount);

    public void ApplyKnockback(Vector2 direction, float speed, float duration)
    {
        knockbackDirection = direction.normalized;
        knockbackSpeed = speed;
        knockbackTimeLeft = duration;
    }

    public void EquipProjectile(GameObject projectilePrefab, Sprite weaponSprite)
    {
        if (weapon == null)
        {
            Debug.LogWarning($"{name} has no ranged weapon to equip {projectilePrefab.name} on.", this);
            return;
        }
        weapon.EquipProjectile(projectilePrefab, weaponSprite);
    }

    public void SetOrbital(GameObject orbitalPrefab, int count, int damage, float radius)
    {
        if (!orbitals.TryGetValue(orbitalPrefab, out HammerSpin orbital) || orbital == null)
        {
            // Parent after spawning so the orbital keeps its world size despite the player's scaled root.
            orbital = Instantiate(orbitalPrefab, transform.position, Quaternion.identity).GetComponent<HammerSpin>();
            orbital.transform.SetParent(transform, worldPositionStays: true);
            orbitals[orbitalPrefab] = orbital;
        }
        orbital.Configure(this, count, damage, radius);
    }

    public T GetOrAddAbility<T>() where T : Component
    {
        T ability = GetComponentInChildren<T>();
        if (ability != null) return ability;

        // Abilities live on their own child so they can have their own renderers.
        var holder = new GameObject(typeof(T).Name);
        holder.transform.SetParent(transform, worldPositionStays: false);
        return holder.AddComponent<T>();
    }

    #endregion

    void OnDied()
    {
        anim.SetBool(IDLE, false);
        anim.SetBool(WALKING, false);
        anim.SetTrigger(DEAD);
        GameEvents.RaisePlayerDied(this);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (attackPos != null) Gizmos.DrawWireSphere(attackPos.position, attackRange);
        if (attackPosLeft != null) Gizmos.DrawWireSphere(attackPosLeft.position, attackRange);
    }
}
