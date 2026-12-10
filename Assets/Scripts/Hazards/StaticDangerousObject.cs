using UnityEngine;
using KoiGame.Core;
using KoiGame.Player;

namespace KoiGame.Hazards
{
    /// <summary>A stationary contact hazard that damages the player while they remain in its trigger.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    [AddComponentMenu("Koi/Hazards/Static Dangerous Object")]
    public sealed class StaticDangerousObject : MonoBehaviour
    {
        [Header("Damage Settings")]
        [SerializeField, Min(1)] private int contactDamage = 1;
        [SerializeField, Min(0f)] private float knockbackForce = 12f;

        private BoxCollider2D damageCollider;

        private void Awake()
        {
            damageCollider = GetComponent<BoxCollider2D>();
            damageCollider.isTrigger = true;
        }

        private void OnValidate()
        {
            contactDamage = Mathf.Max(1, contactDamage);
            knockbackForce = Mathf.Max(0f, knockbackForce);
            var box = GetComponent<BoxCollider2D>();
            if (box != null) box.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other) => TryDamagePlayer(other);
        private void OnTriggerStay2D(Collider2D other) => TryDamagePlayer(other);

        private void TryDamagePlayer(Collider2D other)
        {
            if (other == null) return;
            var player = other.GetComponentInParent<KoiMovement>();
            if (player == null || !player.TryGetComponent<IDamageable>(out var damageable)) return;

            Vector2 direction = (Vector2)player.transform.position - (Vector2)transform.position;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
            else direction.Normalize();

            damageable.TakeDamage(new DamageInfo(
                amount: contactDamage,
                hitDirection: direction,
                knockbackForce: knockbackForce,
                hitPoint: player.transform.position,
                source: gameObject));
        }
    }
}
