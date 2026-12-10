using System;
using UnityEngine;
using KoiGame.Points;

namespace KoiGame.Player
{
    /// <summary>Counts confirmed kills and grants combo rewards on terrain landing.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KoiMovement))]
    public sealed class KoiComboCounter : MonoBehaviour
    {
        [Header("Landing Rewards")]
        [SerializeField, Min(1)] private int combosPerMaxHealth = 10;
        [SerializeField] private PointSystem pointSystem;

        private KoiMovement movement;
        private KoiHealth health;
        private bool landingResetSuppressed;

        public int Count { get; private set; }
        public event Action<int> CountChanged;
        public event Action<int, int> RewardsGranted;

        private void Awake()
        {
            movement = GetComponent<KoiMovement>();
            health = GetComponent<KoiHealth>();
            if (pointSystem == null) pointSystem = FindAnyObjectByType<PointSystem>();
        }

        private void OnEnable()
        {
            movement.OnAttackHit += HandleAttackHit;
            movement.OnLanded += HandleLanded;
            if (health != null) health.OnDeath += ResetCombo;
        }

        private void OnDisable()
        {
            movement.OnAttackHit -= HandleAttackHit;
            movement.OnLanded -= HandleLanded;
            if (health != null) health.OnDeath -= ResetCombo;
        }

        private void HandleAttackHit()
        {
            if (health != null && !health.IsAlive) return;
            Count++;
            CountChanged?.Invoke(Count);
        }

        private void HandleLanded()
        {
            if (landingResetSuppressed || Count == 0 || (health != null && !health.IsAlive)) return;

            int landedCombo = Count;
            // Consume the combo before publishing reward events to prevent duplicate payouts.
            ResetCombo();

            int maxHealthReward = landedCombo / Mathf.Max(1, combosPerMaxHealth);
            if (maxHealthReward > 0 && health != null)
                health.AddRunMaxHealth(maxHealthReward, maxHealthReward);

            if (pointSystem == null) pointSystem = FindAnyObjectByType<PointSystem>();
            int pointsReward = pointSystem != null && pointSystem.Wallet.AddPoints(landedCombo)
                ? landedCombo : 0;
            RewardsGranted?.Invoke(health != null ? maxHealthReward : 0, pointsReward);
        }

        public void SetLandingResetSuppressed(bool suppressed)
        {
            landingResetSuppressed = suppressed;
        }

        /// <summary>Clears the counter without rewards, including when the player dies.</summary>
        public void ResetCombo()
        {
            if (Count == 0) return;
            Count = 0;
            CountChanged?.Invoke(Count);
        }
    }
}
