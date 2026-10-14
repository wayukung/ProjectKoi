using UnityEngine;
using UnityEngine.SceneManagement;
using KoiGame.Player;
using KoiGame.Core;

namespace KoiGame.Predators
{
    public abstract class EnemyBase : MonoBehaviour, IStompable
    {
        [Header("Health Settings")]
        [SerializeField] protected int maxHealth = 1;
        [SerializeField] protected int currentHealth = 1;

        [Header("Stomp Settings")]
        [SerializeField] protected float stompBouncePower = 14f;
        [SerializeField] protected bool refillStaminaOnStomp = true;
        [Tooltip("Max upward velocity player can have and still trigger a stomp")]
        [SerializeField] protected float maxUpwardStompVelocity = 2.5f;
        [Tooltip("Optional custom SFX override to play when this enemy is stomped")]
        [SerializeField] protected AudioClip stompSfx;
        [Tooltip("Pitch / playback speed for enemy stomp SFX (1.0 = normal)")]
        [Range(0.1f, 3f)]
        [SerializeField] protected float stompSfxPitch = 1.0f;
        [Tooltip("Volume for enemy stomp SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] protected float stompSfxVolume = 1.0f;

        [Header("Damage Settings")]
        [SerializeField] protected int contactDamage = 1;
        [SerializeField] protected float knockbackForce = 12f;

        protected bool isDead;

        public float BouncePower => stompBouncePower;
        public bool RefillStaminaOnStomp => refillStaminaOnStomp;

        protected virtual void Awake()
        {
            currentHealth = maxHealth;

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer != -1)
            {
                gameObject.layer = enemyLayer;
                foreach (Transform child in transform)
                {
                    child.gameObject.layer = enemyLayer;
                }
            }

            // Convert all enemy colliders to triggers (hurtbox system) so they don't physically push/block the player
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
            foreach (var col in colliders)
            {
                col.isTrigger = true;
            }
        }

        public virtual void TakeDamage(int damage)
        {
            if (isDead) return;

            currentHealth -= damage;
            if (currentHealth <= 0)
            {
                OnDeath();
            }
        }

        private bool isDestroyed;

        protected virtual void OnDeath()
        {
            if (isDestroyed) return;
            isDestroyed = true;
            isDead = true;

            // Immediately disable all colliders to halt any pending trigger callbacks in this physics step
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            Destroy(gameObject);
        }

        public virtual void ApplyDamageToPlayer(KoiMovement player)
        {
            // Single point of truth: dead/stomped enemies or already hurt players cannot receive contact damage
            if (isDead) return;
            if (player == null || player.IsLeaping || player.IsHurt) return;

            if (player.TryGetComponent<IDamageable>(out var damageable))
            {
                Vector2 hitDir = (player.transform.position - transform.position).normalized;
                if (hitDir == Vector2.zero) hitDir = Vector2.up;

                DamageInfo info = new DamageInfo(
                    amount: contactDamage,
                    hitDirection: hitDir,
                    knockbackForce: knockbackForce,
                    hitPoint: player.transform.position,
                    source: gameObject
                );

                damageable.TakeDamage(info);
            }
        }

        /// <summary>
        /// Evaluates whether a collision with the player qualifies as a stomp:
        /// - Player is not hurt and not dead.
        /// - Player velocity is within downward/neutral stomp velocity window (vel.y <= maxUpwardStompVelocity).
        /// - Player is vertically above the enemy (player's bottom is at or higher than enemy's center).
        ///   This permits stomping enemies when airborne (landing from above) AND when grounded (enemy rising from below),
        ///   while strictly rejecting horizontal side-collisions on the ground where both are on the same vertical level.
        /// </summary>
        public virtual bool IsValidStomp(KoiMovement player, Collider2D playerCollider = null)
        {
            if (isDead || player == null || player.IsHurt) return false;
            if (player.Velocity.y > maxUpwardStompVelocity) return false;

            if (playerCollider == null)
            {
                playerCollider = player.GetComponent<Collider2D>();
            }

            Collider2D enemyCollider = GetComponent<Collider2D>();
            float enemyCenterY = enemyCollider != null ? enemyCollider.bounds.center.y : transform.position.y;

            if (playerCollider != null)
            {
                float playerBottom = playerCollider.bounds.min.y;
                return playerBottom >= (enemyCenterY - 0.05f);
            }

            return player.transform.position.y > enemyCenterY;
        }

        // --- IStompable Implementation ---
        public virtual bool OnStomped(KoiMovement player)
        {
            // Single point of truth: cannot stomp if already dead or player is hurt
            if (isDead) return false;
            if (player == null || player.IsHurt) return false;

            // Player must be positioned to perform a stomp (above enemy center)
            if (!IsValidStomp(player)) return false;

            // Mark dead IMMEDIATELY before callbacks so no concurrent contact damage can fire
            isDead = true;

            // Immediately disable all colliders to prevent any other trigger callbacks in the same step
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            if (stompSfx != null)
            {
                GameObject sfxObj = new GameObject("EnemyStompSFX");
                sfxObj.transform.position = transform.position;
                AudioSource sfxAudio = sfxObj.AddComponent<AudioSource>();
                sfxAudio.clip = stompSfx;
                sfxAudio.pitch = stompSfxPitch;
                sfxAudio.volume = Mathf.Clamp01(stompSfxVolume);
                sfxAudio.Play();
                Destroy(sfxObj, stompSfx.length + 0.1f);
            }

            // 1. Bounce player upward
            player.Bounce(stompBouncePower);

            // 2. Recharge all stamina charges if configured
            if (refillStaminaOnStomp)
            {
                var playerStamina = player.GetComponent<KoiStamina>();
                if (playerStamina != null)
                {
                    playerStamina.RefillInstantly();
                }
            }

            // 3. Kill and destroy enemy
            currentHealth = 0;
            OnDeath();
            return true;
        }

        // Legacy callbacks for direct triggers
        public virtual void OnStompTriggerEntered(Collider2D collider)
        {
            if (isDead) return;
            var player = collider.GetComponentInParent<KoiMovement>();
            if (player != null && IsValidStomp(player, collider))
            {
                OnStomped(player);
            }
        }

        // --- MAIN BODY COLLISION (Damage Player) ---
        protected virtual void OnCollisionEnter2D(Collision2D collision)
        {
            if (isDead) return;

            // Ignore if collision is on the StompReceiver2D child
            if (collision.otherCollider.GetComponent<StompReceiver2D>() != null) return;

            var playerMovement = collision.gameObject.GetComponentInParent<KoiMovement>();
            if (playerMovement != null && !playerMovement.IsLeaping && !playerMovement.IsHurt)
            {
                if (IsValidStomp(playerMovement, collision.collider))
                {
                    if (OnStomped(playerMovement))
                    {
                        return;
                    }
                }

                if (!isDead)
                {
                    ApplyDamageToPlayer(playerMovement);
                }
            }
        }

        protected virtual void HandlePlayerTrigger(Collider2D collider)
        {
            if (isDead) return;

            var playerMovement = collider.GetComponentInParent<KoiMovement>();
            if (playerMovement == null || playerMovement.IsLeaping || playerMovement.IsHurt) return;

            // Prioritize stomping if collision meets stomp condition (from above or enemy from below)
            if (IsValidStomp(playerMovement, collider))
            {
                if (OnStomped(playerMovement))
                {
                    return; // Successfully stomped enemy! Player bounces and takes no damage.
                }
            }

            // Otherwise, apply damage to player only if not dead
            if (!isDead)
            {
                ApplyDamageToPlayer(playerMovement);
            }
        }

        protected virtual void OnTriggerEnter2D(Collider2D collider)
        {
            HandlePlayerTrigger(collider);
        }

        protected virtual void OnTriggerStay2D(Collider2D collider)
        {
            HandlePlayerTrigger(collider);
        }
    }
}
