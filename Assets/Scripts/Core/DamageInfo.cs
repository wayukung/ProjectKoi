using UnityEngine;

namespace KoiGame.Core
{
    /// <summary>
    /// Payload structure containing details of a damage event.
    /// </summary>
    public struct DamageInfo
    {
        public int Amount;
        public Vector2 HitPoint;
        public Vector2 HitDirection;
        public float KnockbackForce;
        public GameObject Source;

        public DamageInfo(int amount, Vector2 hitDirection, float knockbackForce = 0f, Vector2 hitPoint = default, GameObject source = null)
        {
            Amount = amount;
            HitDirection = hitDirection.normalized;
            KnockbackForce = knockbackForce;
            HitPoint = hitPoint;
            Source = source;
        }
    }
}
