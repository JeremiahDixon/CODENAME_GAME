using UnityEngine;

/// <summary>Stats for an enemy type. Read by Enemy when it is (re)spawned.</summary>
[CreateAssetMenu(fileName = "EnemySO", menuName = "Scriptable Objects/EnemySO")]
public class EnemySO : ScriptableObject
{
    [SerializeField] string enemyName;
    [SerializeField] EnemyLevel enemyLevel;
    [SerializeField] int maxHp;
    [SerializeField] int strength;
    [SerializeField] int scoreValue;
    [Tooltip("Experience in the orb this enemy drops. 0 = use the score value.")]
    [SerializeField] int experienceValue;
    [SerializeField] bool isFreezable;
    [SerializeField] float minSpeed;
    [SerializeField] float maxSpeed;
    [SerializeField] GameObject[] loot;

    public string EnemyName => enemyName;
    public EnemyLevel Level => enemyLevel;
    public int MaxHp => maxHp;
    public int Strength => strength;
    public int ScoreValue => scoreValue;
    public int Experience => experienceValue > 0 ? experienceValue : scoreValue;
    public bool IsFreezable => isFreezable;
    public GameObject[] Loot => loot;

    public float RollSpeed() => Random.Range(minSpeed, maxSpeed);
}
