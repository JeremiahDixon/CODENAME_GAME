using UnityEngine;

/// <summary>Defines a playable class: its prefab and base stats.</summary>
[CreateAssetMenu(fileName = "ClassSO", menuName = "Scriptable Objects/ClassSO")]
public class ClassSO : ScriptableObject
{
    public string className;
    [Tooltip("Player prefab spawned for this class.")]
    public GameObject playerPrefab;
    public Sprite sprite;

    [Header("Base stats")]
    public int baseHp;
    public float moveSpeed;
    public int baseAttackStrength;
    [Tooltip("Cooldown after a melee combo ends.")]
    public float startTimeBtwAttack;

    [Header("Dash")]
    [Tooltip("Speed added on top of move speed while dashing.")]
    public float dashSpeed;
    public float dashLength;
    public float dashCooldown;

    [Header("Growth per player level")]
    [Tooltip("Max HP gained (and healed) on every level up.")]
    [Min(0)] public int hpPerLevel = 4;
    [Tooltip("Damage multiplier gained on every level up (0.03 = +3%). Stacks additively with Damage Up.")]
    [Min(0f)] public float damagePerLevel = 0.03f;
}
