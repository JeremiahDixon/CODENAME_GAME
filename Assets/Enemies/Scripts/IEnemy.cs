using UnityEngine;

public interface IEnemy
{
    bool CanBeKnockedBack { get; }
    bool IsFreezable { get; }
    void TakeDamage(int damage);
    void Freeze(float time);
    void ApplyKnockback(Vector2 direction, float speed, float duration);
}
