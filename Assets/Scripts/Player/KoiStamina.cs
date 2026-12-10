using System;
using UnityEngine;

namespace KoiGame.Player
{
    public class KoiStamina : MonoBehaviour
    {
        [Header("Charge Settings")]
        [SerializeField] private int maxCharges = 3;

        [SerializeField] private int currentCharges = 3;
        private int startingStyleCapacity;
        private int styleCapacity;
        private int runCapacityBonus;
        [Header("Empty Falling Recovery")]
        [SerializeField, Min(0f)] private float emptyFallRecoveryDelay = 3f;
        [SerializeField, Range(0.01f, 1f)] private float emptyFallRecoveryFraction = 0.25f;
        [SerializeField] private AudioClip recoverySfx;
        [SerializeField, Range(0f, 1f)] private float recoverySfxVolume = 1f;
        [SerializeField, Range(0.1f, 3f)] private float recoverySfxPitch = 1f;
        private bool wasGrounded;
        private float refillCooldownTimer;
        private float emptyFallRecoveryTimer;
        private KoiMovement movement;

        public int CurrentCharges => currentCharges;
        public int MaxCharges => maxCharges;
        public float ChargeRatio => maxCharges > 0 ? (float)currentCharges / maxCharges : 0f;
        public AudioClip RecoverySfx => recoverySfx;
        public float RecoverySfxVolume => recoverySfxVolume;
        public float RecoverySfxPitch => recoverySfxPitch;
        public event Action OnEmptyFallRecovered;

        private void Awake()
        {
            startingStyleCapacity = Mathf.Max(1, maxCharges);
            styleCapacity = startingStyleCapacity;
            currentCharges = maxCharges;
            movement = GetComponent<KoiMovement>();
        }

        public void InitializeCapacity(int capacity)
        {
            startingStyleCapacity = Mathf.Max(1, capacity);
            styleCapacity = startingStyleCapacity;
            maxCharges = styleCapacity + runCapacityBonus;
            currentCharges = maxCharges;
            emptyFallRecoveryTimer = 0f;
        }

        public void SetStyleCapacity(int capacity)
        {
            styleCapacity = Mathf.Max(1, capacity);
            maxCharges = styleCapacity + runCapacityBonus;
            currentCharges = Mathf.Min(currentCharges, maxCharges);
        }

        public void AddRunCapacity(int amount)
        {
            if (amount <= 0) return;
            runCapacityBonus += amount;
            maxCharges = styleCapacity + runCapacityBonus;
            currentCharges = Mathf.Min(maxCharges, currentCharges + amount);
            emptyFallRecoveryTimer = 0f;
        }

        public void ResetRunCapacityBonus()
        {
            runCapacityBonus = 0;
            styleCapacity = startingStyleCapacity;
            maxCharges = styleCapacity;
            currentCharges = maxCharges;
            emptyFallRecoveryTimer = 0f;
        }

        private void OnEnable()
        {
            currentCharges = maxCharges;
            emptyFallRecoveryTimer = 0f;
        }

        private void Start()
        {
            if (movement != null && movement.ActiveDartStyle != null)
                InitializeCapacity(movement.ActiveDartStyle.EffectiveCapacity);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (refillCooldownTimer > 0)
            {
                refillCooldownTimer -= dt;
            }

            if (movement == null) return;

            bool isGrounded = movement.IsGrounded;

            // Only refill when grounded AND after launch cooldown expires
            if (isGrounded && refillCooldownTimer <= 0f && currentCharges < maxCharges)
            {
                currentCharges = maxCharges;
            }

            if (currentCharges > 0 || !movement.IsFalling)
            {
                emptyFallRecoveryTimer = 0f;
            }
            else
            {
                emptyFallRecoveryTimer += dt;
                if (emptyFallRecoveryTimer >= emptyFallRecoveryDelay)
                {
                    int recoveryCharges = Mathf.CeilToInt(maxCharges * emptyFallRecoveryFraction);
                    currentCharges = Mathf.Min(maxCharges, currentCharges + recoveryCharges);
                    emptyFallRecoveryTimer = 0f;
                    OnEmptyFallRecovered?.Invoke();
                }
            }

            wasGrounded = isGrounded;
        }

        public bool CanDart => currentCharges > 0;

        public bool TryConsumeDart()
        {
            if (currentCharges > 0)
            {
                currentCharges--;
                // Brief 0.15s cooldown to prevent same-frame ground re-trigger while launching
                refillCooldownTimer = 0.15f;
                return true;
            }
            return false;
        }

        // Backwards compatibility aliases
        public bool CanLeap => CanDart;
        public bool TryConsumeLeap() => TryConsumeDart();

        public void RefillInstantly()
        {
            currentCharges = maxCharges;
            emptyFallRecoveryTimer = 0f;
        }

        public void RestoreCharges(int amount)
        {
            if (amount <= 0 || currentCharges >= maxCharges) return;
            currentCharges = Mathf.Min(maxCharges, currentCharges + amount);
            emptyFallRecoveryTimer = 0f;
        }
    }
}
