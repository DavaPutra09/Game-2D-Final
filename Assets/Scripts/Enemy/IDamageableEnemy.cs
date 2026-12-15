namespace JungleMathGame.Enemy
{
    /// <summary>
    /// Shared contract for enemies that can take flame damage and play a spawn intro.
    /// </summary>
    public interface IDamageableEnemy
    {
        bool IsDead { get; }
        void TakeDamage(int amount);
        void PlaySpawnEffect();
    }
}
