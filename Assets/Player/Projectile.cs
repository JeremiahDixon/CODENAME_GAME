using UnityEngine;

public class Projectile : MonoBehaviour
{
    [SerializeField] protected int damage;
    [SerializeField] protected string projectileName;
    [Tooltip("If set, damage and name come from this asset.")]
    [SerializeField] protected ProjectileSO pso;

    public int Damage => damage;

    /// <summary>The player who fired this projectile (null for enemy projectiles).</summary>
    public IPlayer Owner { get; set; }

    protected Vector2 OwnerPosition => Owner != null ? (Vector2)Owner.transform.position : (Vector2)transform.position;

    protected virtual void Awake()
    {
        if (pso != null)
        {
            damage = pso.damage;
            projectileName = pso.projectileName;
        }
    }
}
