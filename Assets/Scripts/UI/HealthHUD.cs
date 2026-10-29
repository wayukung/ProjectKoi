using UnityEngine;
using UnityEngine.UI;
using KoiGame.Player;

namespace KoiGame.UI
{
    /// <summary>Placeholder health display bound to the player's health change event.</summary>
    public sealed class HealthHUD : MonoBehaviour
    {
        [SerializeField] private KoiHealth health;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text healthText;

        private void OnEnable()
        {
            if (health == null) health = FindAnyObjectByType<KoiHealth>();
            if (health == null) return;

            health.OnHealthChanged += Refresh;
            Refresh(health.CurrentHealth, health.MaxHealth);
        }

        private void OnDisable()
        {
            if (health != null) health.OnHealthChanged -= Refresh;
        }

        private void Refresh(int currentHealth, int maxHealth)
        {
            if (fillImage != null)
                fillImage.fillAmount = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;

            if (healthText != null)
                healthText.text = currentHealth + " / " + maxHealth;
        }
    }
}
