using UnityEngine;
using KoiGame.Player;
using KoiGame.Predators;

namespace KoiGame.Destructibles
{
    /// <summary>A stationary, harmless target using the shared enemy attack and death lifecycle.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Koi/Destructibles/Destructible Object")]
    public sealed class DestructibleObject : EnemyBase
    {
        protected override void Awake()
        {
            killMethod = EnemyKillMethod.StompOrDart;
            base.Awake();
        }

        public override void ApplyDamageToPlayer(KoiMovement player)
        {
            // Ordinary contact is inert, including hurt/knockback and invincibility feedback.
        }
    }
}
