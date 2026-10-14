using UnityEngine;
using UnityEngine.UI;

namespace KoiGame.UI
{
    public class StaminaUIBar : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Player.KoiStamina staminaTarget;

        [Header("UI Components")]
        [SerializeField] private Image fillImage;

        private void Start()
        {
            if (staminaTarget == null)
            {
                staminaTarget = UnityEngine.Object.FindAnyObjectByType<Player.KoiStamina>();
            }
        }

        private void Update()
        {
            if (staminaTarget == null)
            {
                staminaTarget = UnityEngine.Object.FindAnyObjectByType<Player.KoiStamina>();
            }

            if (fillImage != null && staminaTarget != null)
            {
                fillImage.fillAmount = staminaTarget.ChargeRatio;
            }
        }

        public void SetTarget(Player.KoiStamina target)
        {
            staminaTarget = target;
        }

        public void SetFillImage(Image image)
        {
            fillImage = image;
        }
    }
}
