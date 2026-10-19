using System;
using UnityEngine;

namespace KoiGame.Player
{
    /// <summary>Counts confirmed kills until the player next lands on terrain.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KoiMovement))]
    public sealed class KoiComboCounter : MonoBehaviour
    {
        private KoiMovement movement;
        private bool landingResetSuppressed;

        public int Count { get; private set; }
        public event Action<int> CountChanged;

        private void Awake()
        {
            movement = GetComponent<KoiMovement>();
        }

        private void OnEnable()
        {
            movement.OnAttackHit += HandleAttackHit;
            movement.OnLanded += HandleLanded;
        }

        private void OnDisable()
        {
            movement.OnAttackHit -= HandleAttackHit;
            movement.OnLanded -= HandleLanded;
        }

        private void HandleAttackHit()
        {
            Count++;
            CountChanged?.Invoke(Count);
        }

        private void HandleLanded()
        {
            if (landingResetSuppressed) return;
            ResetCombo();
        }

        public void SetLandingResetSuppressed(bool suppressed)
        {
            landingResetSuppressed = suppressed;
        }

        /// <summary>Landing reset. Only clears the counter for now; no combo rewards are granted.</summary>
        public void ResetCombo()
        {
            if (Count == 0) return;
            Count = 0;
            CountChanged?.Invoke(Count);
        }
    }
}
