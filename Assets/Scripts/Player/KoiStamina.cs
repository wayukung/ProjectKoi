using UnityEngine;

namespace KoiGame.Player
{
    public class KoiStamina : MonoBehaviour
    {
        [Header("Charge Settings")]
        [SerializeField] private int maxCharges = 3;

        [SerializeField] private int currentCharges = 3;
        private bool wasGrounded;
        private float refillCooldownTimer;
        private KoiMovement movement;

        public int CurrentCharges => currentCharges;
        public int MaxCharges => maxCharges;
        public float ChargeRatio => maxCharges > 0 ? (float)currentCharges / maxCharges : 0f;

        private void Awake()
        {
            currentCharges = maxCharges;
            movement = GetComponent<KoiMovement>();
        }

        private void OnEnable()
        {
            currentCharges = maxCharges;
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
        }
    }
}
