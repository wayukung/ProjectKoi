namespace KoiGame.Core
{
    /// <summary>
    /// Contract for any entity (Player, Enemies, Destructibles) that can receive damage.
    /// </summary>
    public interface IDamageable
    {
        bool IsInvincible { get; }
        bool IsAlive { get; }
        bool TakeDamage(DamageInfo damageInfo);
    }
}
