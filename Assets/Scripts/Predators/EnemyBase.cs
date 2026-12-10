using System;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Core;

namespace KoiGame.Predators
{
    public enum EnemyKillMethod
    {
        Stomp,
        Dart,
        StompOrDart
    }

    public abstract class EnemyBase : MonoBehaviour, IStompable
    {
        [Header("Health Settings")]
        [SerializeField] protected int maxHealth = 1;
        [SerializeField] protected int currentHealth = 1;

        [Header("Attack Requirement")]
        [Tooltip("Accepted player attacks: a valid stomp, active Dart contact, or either.")]
        [SerializeField] protected EnemyKillMethod killMethod = EnemyKillMethod.Stomp;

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

        [Header("Dart Kill Feedback")]
        [Tooltip("Optional SFX played when a Dart kills this enemy")]
        [SerializeField] protected AudioClip dartKillSfx;
        [Range(0.1f, 3f)]
        [SerializeField] protected float dartKillSfxPitch = 1.0f;
        [Range(0f, 1f)]
        [SerializeField] protected float dartKillSfxVolume = 1.0f;

        [Header("Damage Settings")]
        [SerializeField] protected int contactDamage = 1;
        [SerializeField] protected float knockbackForce = 12f;

        protected bool isDead;
        private bool isDestroyed;
        private int lastResolvedFrame = -1;
        private KoiMovement lastResolvedPlayer;

        public event Action<EnemyBase> Killed;

        public float BouncePower => stompBouncePower;
        public bool RefillStaminaOnStomp => refillStaminaOnStomp;
        public EnemyKillMethod KillMethod => killMethod;
        public bool CanBeStomped => killMethod == EnemyKillMethod.Stomp || killMethod == EnemyKillMethod.StompOrDart;
        public bool CanBeDarted => killMethod == EnemyKillMethod.Dart || killMethod == EnemyKillMethod.StompOrDart;
        public bool IsDeadForMovementCheck => isDead || isDestroyed;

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

            // Enemy colliders are hurtboxes. Movement blockers are queried explicitly by EnemyMovement2D.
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

        public void ApplyCardDamage(int damage, KoiMovement source)
        {
            if (isDead || damage <= 0) return;
            TakeDamage(damage);
            if (isDead && source != null)
            {
                RestoreDartKillCharge(source);
                source.NotifyAttackHit(transform.position, false);
            }
        }

        protected virtual void OnDeath()
        {
            if (isDestroyed) return;
            isDestroyed = true;
            isDead = true;

            DisableAllColliders();
            Killed?.Invoke(this);
            Destroy(gameObject);
        }

        private void DisableAllColliders()
        {
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }
        }

        private void PlayOneShotAtPosition(AudioClip clip, float pitch, float volume, string objectName)
        {
            if (clip == null) return;

            GameObject sfxObj = new GameObject(objectName);
            sfxObj.transform.position = transform.position;
            AudioSource sfxAudio = sfxObj.AddComponent<AudioSource>();
            sfxAudio.clip = clip;
            sfxAudio.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            sfxAudio.volume = Mathf.Clamp01(volume);
            sfxAudio.Play();
            Destroy(sfxObj, clip.length + 0.1f);
        }

        public virtual void ApplyDamageToPlayer(KoiMovement player)
        {
            if (isDead) return;
            if (player == null || player.IsPhasing || player.IsHurt) return;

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
        /// Resolves all enemy/player contact outcomes. This is the single entry point used by body and stomp hitboxes.
        /// </summary>
        public virtual bool TryResolvePlayerContact(KoiMovement player, Collider2D playerCollider = null)
        {
            if (isDead || player == null) return false;

            // A valid stomp always gets first refusal. This is especially important
            // on the frame a Leap ends: a phase-protected contact may have already
            // been reported earlier in the same frame, but it must not consume the
            // contact-resolution slot before the player can stomp.
            if (CanBeStomped && !player.IsPhasing && !player.IsHurt && IsValidStomp(player, playerCollider))
            {
                if (lastResolvedFrame == Time.frameCount && lastResolvedPlayer == player)
                    return true;

                lastResolvedFrame = Time.frameCount;
                lastResolvedPlayer = player;
                return OnStomped(player);
            }

            // A Dart starting after an earlier contact in this render frame must
            // still win; render frames can contain multiple physics steps.
            if (CanBeDarted && player.IsDarting && !player.IsHurt)
            {
                lastResolvedFrame = Time.frameCount;
                lastResolvedPlayer = player;
                KillByDart(player);
                return true;
            }

            // Root and child hurtboxes can report the same resolved contact in one step.
            if (lastResolvedFrame == Time.frameCount && lastResolvedPlayer == player)
                return true;

            // Leap, upward post-Leap recovery, and hurt remain safe passage. These
            // contacts are deliberately not marked resolved so a later stomp can win.
            if (player.IsPhasing || player.IsLeapContactGrace || player.IsHurt)
                return false;

            lastResolvedFrame = Time.frameCount;
            lastResolvedPlayer = player;
            ApplyDamageToPlayer(player);
            return false;
        }

        private void KillByDart(KoiMovement player)
        {
            if (isDead) return;

            // Mark and disable immediately so a second callback cannot damage or kill anything in this physics step.
            isDead = true;
            currentHealth = 0;
            DisableAllColliders();
            PlayOneShotAtPosition(dartKillSfx, dartKillSfxPitch, dartKillSfxVolume, "EnemyDartKillSFX");
            OnDeath();
            RestoreDartKillCharge(player);
            player.NotifyAttackHit(transform.position, true);
        }

        private void RestoreDartKillCharge(KoiMovement player)
        {
            if (killMethod != EnemyKillMethod.Dart || player == null) return;
            var stamina = player.GetComponent<KoiStamina>();
            if (stamina != null) stamina.RestoreCharges(1);
        }

        /// <summary>
        /// Evaluates whether a collision with the player qualifies as a stomp.
        /// </summary>
        public virtual bool IsValidStomp(KoiMovement player, Collider2D playerCollider = null)
        {
            if (!CanBeStomped || isDead || player == null || player.IsHurt || player.IsPhasing) return false;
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
            if (!CanBeStomped || isDead || player == null || player.IsHurt || player.IsPhasing) return false;
            if (!IsValidStomp(player)) return false;

            // Mark dead and disable colliders before player callbacks to eliminate trigger races.
            isDead = true;
            DisableAllColliders();
            PlayOneShotAtPosition(stompSfx, stompSfxPitch, stompSfxVolume, "EnemyStompSFX");

            player.Bounce(stompBouncePower);

            if (refillStaminaOnStomp)
            {
                var playerStamina = player.GetComponent<KoiStamina>();
                if (playerStamina != null)
                {
                    playerStamina.RefillInstantly();
                }
            }

            currentHealth = 0;
            OnDeath();
            player.NotifyAttackHit(transform.position, false);
            return true;
        }

        public void ApplyCardKnockback(Vector2 center, float force)
        {
            if (force <= 0f) return;
            var body = GetComponent<Rigidbody2D>();
            Vector2 direction = ((Vector2)transform.position - center).normalized;
            if (direction == Vector2.zero) direction = Vector2.up;
            var movement = GetComponent<EnemyMovement2D>();
            if (movement != null)
            {
                movement.ApplyCardKnockback(direction * force);
                return;
            }
            if (body == null) return;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = direction * force;
#else
            body.velocity = direction * force;
#endif
        }

        // Legacy callback for direct triggers.
        public virtual void OnStompTriggerEntered(Collider2D collider)
        {
            if (isDead) return;
            var player = collider.GetComponentInParent<KoiMovement>();
            if (player != null)
            {
                TryResolvePlayerContact(player, collider);
            }
        }

        protected virtual void OnCollisionEnter2D(Collision2D collision)
        {
            if (isDead) return;
            if (collision.otherCollider.GetComponent<StompReceiver2D>() != null) return;

            var playerMovement = collision.gameObject.GetComponentInParent<KoiMovement>();
            if (playerMovement != null)
            {
                TryResolvePlayerContact(playerMovement, collision.collider);
            }
        }

        protected virtual void HandlePlayerTrigger(Collider2D collider)
        {
            if (isDead) return;

            var playerMovement = collider.GetComponentInParent<KoiMovement>();
            if (playerMovement != null)
            {
                TryResolvePlayerContact(playerMovement, collider);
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
