using System;
using UnityEngine;
using KoiGame.Core;

namespace KoiGame.Player
{
    /// <summary>
    /// Event-driven health management system for the Player.
    /// Manages HP, I-Frames, death state, and broadcasts events to listeners (UI, Audio, Movement, Visuals).
    /// </summary>
    [RequireComponent(typeof(KoiMovement))]
    public class KoiHealth : MonoBehaviour, IDamageable
    {
        [Header("Health Config")]
        [Tooltip("Maximum health capacity")]
        [SerializeField] private int maxHealth = 3;
        [Tooltip("Duration of invincibility (I-frames) after taking damage in seconds")]
        [SerializeField] private float invincibilityDuration = 1.8f;

        private int currentHealth;
        private float invincibilityTimer;
        private bool isDead;
        private KoiMovement movement;

        public int CurrentHealth => (currentHealth <= 0 && !isDead) ? maxHealth : currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsInvincible => invincibilityTimer > 0f || (movement != null && (movement.IsLeaping || movement.IsHurt));
        public bool IsAlive => !isDead;

        // --- EVENT SIGNALS ---
        /// <summary> Broadcast when health changes. Parameters: (currentHealth, maxHealth) </summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary> Broadcast when damage is successfully taken. </summary>
        public event Action<DamageInfo> OnDamageTaken;

        /// <summary> Broadcast when invincibility state toggles (true when I-frames start, false when ended). </summary>
        public event Action<bool> OnInvincibilityStateChanged;

        /// <summary> Broadcast when player is healed. Parameter: (healAmount) </summary>
        public event Action<int> OnHealed;

        /// <summary> Broadcast when player dies (HP reaches 0). </summary>
        public event Action OnDeath;

        private void Awake()
        {
            movement = GetComponent<KoiMovement>();
            currentHealth = maxHealth;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void Update()
        {
            if (invincibilityTimer > 0f)
            {
                invincibilityTimer -= Time.deltaTime;
                if (invincibilityTimer <= 0f)
                {
                    OnInvincibilityStateChanged?.Invoke(false);
                }
            }
        }

        public bool TakeDamage(DamageInfo damageInfo)
        {
            if (isDead || IsInvincible) return false;

            currentHealth = Mathf.Max(0, currentHealth - damageInfo.Amount);
            invincibilityTimer = invincibilityDuration;

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamageTaken?.Invoke(damageInfo);
            OnInvincibilityStateChanged?.Invoke(true);

            if (currentHealth <= 0)
            {
                Die();
            }

            return true;
        }

        public void Heal(int amount)
        {
            if (isDead || amount <= 0 || currentHealth >= maxHealth) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnHealed?.Invoke(amount);
        }

        public void ResetHealth()
        {
            isDead = false;
            invincibilityTimer = 0f;
            currentHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnInvincibilityStateChanged?.Invoke(false);
        }

        private void Die()
        {
            if (isDead) return;
            isDead = true;
            OnDeath?.Invoke();
        }
    }
}
