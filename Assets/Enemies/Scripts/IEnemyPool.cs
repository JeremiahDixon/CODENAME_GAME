/// <summary>Whatever spawned an enemy and takes it back when it dies or leaves the screen.</summary>
public interface IEnemyPool
{
    /// <summary>Deactivate the enemy and make it available for reuse.</summary>
    void Release(Enemy enemy);

    /// <summary>The enemy wandered off-screen: move it somewhere sensible, or release it.</summary>
    void Respawn(Enemy enemy);
}
