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

        private int startingMaxHealth;
        private int runMaxHealthBonus;
        private int currentHealth;
        private float invincibilityTimer;
        private bool isDead;
        private int cardRevivesRemaining;
        private float cardReviveInvincibilityDuration;
        private KoiMovement movement;

        public int CurrentHealth => (currentHealth <= 0 && !isDead) ? maxHealth : currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsInvincible => invincibilityTimer > 0f || (movement != null && (movement.IsPhasing || movement.IsTransitionSuspended));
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
            startingMaxHealth = maxHealth;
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
            bool diedFromHit = currentHealth <= 0;
            invincibilityTimer = diedFromHit ? 0f : movement.HurtInvincibilityDuration;

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamageTaken?.Invoke(damageInfo);

            if (diedFromHit)
            {
                OnInvincibilityStateChanged?.Invoke(false);
                Die();
            }
            else
            {
                OnInvincibilityStateChanged?.Invoke(true);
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

        public void AddRunMaxHealth(int amount, int healAmount)
        {
            if (isDead || amount <= 0) return;

            runMaxHealthBonus += amount;
            maxHealth = startingMaxHealth + runMaxHealthBonus;
            int previousHealth = currentHealth;
            currentHealth = Mathf.Min(maxHealth, currentHealth + Mathf.Max(0, healAmount));
            int healedAmount = currentHealth - previousHealth;

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (healedAmount > 0)
                OnHealed?.Invoke(healedAmount);
        }

        public void ResetRunHealth()
        {
            isDead = false;
            invincibilityTimer = 0f;
            runMaxHealthBonus = 0;
            maxHealth = startingMaxHealth;
            currentHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnInvincibilityStateChanged?.Invoke(false);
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
            if (cardRevivesRemaining > 0)
            {
                cardRevivesRemaining--;
                currentHealth = 1;
                invincibilityTimer = Mathf.Max(0f, cardReviveInvincibilityDuration);
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
                OnInvincibilityStateChanged?.Invoke(invincibilityTimer > 0f);
                return;
            }
            isDead = true;
            OnDeath?.Invoke();
        }

        public void GrantCardRevive(float invincibilityDuration)
        {
            cardRevivesRemaining = 1;
            cardReviveInvincibilityDuration = Mathf.Max(0f, invincibilityDuration);
        }

        public void ClearCardRevive()
        {
            cardRevivesRemaining = 0;
            cardReviveInvincibilityDuration = 0f;
        }
    }
}
