using System.Collections.Generic;
using KoiGame.Player.DartStyles;
using UnityEngine;

namespace KoiGame.Player
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class StarDartUpgradePickup : MonoBehaviour
    {
        [Header("Dart Styles")]
        [SerializeField] private DartStyleConfig[] possibleStyles;

        [Header("Run Upgrades")]
        [SerializeField, Min(0)] private int maxHealthIncrease = 1;
        [SerializeField, Min(0)] private int healAmount = 1;
        [SerializeField, Min(0)] private int chargeCapacityIncrease = 1;

        private bool collected;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (collected) return;

            KoiMovement player = other.GetComponentInParent<KoiMovement>();
            if (player == null) return;

            KoiHealth health = player.GetComponent<KoiHealth>();
            KoiStamina stamina = player.GetComponent<KoiStamina>();
            if (health == null || stamina == null || !health.IsAlive) return;

            collected = true;
            DartStyleConfig nextStyle = ChooseDifferentStyle(player.ActiveDartStyle);
            if (nextStyle != null)
                player.ApplyDartStyle(nextStyle);

            health.AddRunMaxHealth(maxHealthIncrease, healAmount);
            stamina.AddRunCapacity(chargeCapacityIncrease);
            Destroy(gameObject);
        }

        private DartStyleConfig ChooseDifferentStyle(DartStyleConfig currentStyle)
        {
            if (possibleStyles == null || possibleStyles.Length == 0) return null;

            var candidates = new List<DartStyleConfig>(possibleStyles.Length);
            foreach (DartStyleConfig style in possibleStyles)
            {
                if (style != null && style != currentStyle && !candidates.Contains(style))
                    candidates.Add(style);
            }

            if (candidates.Count == 0) return null;
            return candidates[Random.Range(0, candidates.Count)];
        }
    }
}
