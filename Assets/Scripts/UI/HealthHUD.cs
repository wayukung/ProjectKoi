using UnityEngine;
using UnityEngine.UI;
using KoiGame.Player;
using KoiGame.Waterfall;

namespace KoiGame.UI
{
    /// <summary>Placeholder health display bound to the player's health change event.</summary>
    public sealed class HealthHUD : MonoBehaviour
    {
        [SerializeField] private KoiHealth health;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text healthText;
        [SerializeField] private LevelTransitionController stageController;
        [SerializeField, Min(1)] private int timerFontSize = 24;
        [SerializeField] private Color timerColor = Color.white;
        private Text timerText;

        private void Awake()
        {
            if (stageController == null) stageController = FindAnyObjectByType<LevelTransitionController>();
            var timer = new GameObject("CountdownTimer", typeof(RectTransform), typeof(Text));
            timer.transform.SetParent(transform, false);
            var rect = timer.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(0f, -52f);
            rect.sizeDelta = new Vector2(220f, 36f);
            timerText = timer.GetComponent<Text>();
            timerText.font = healthText != null && healthText.font != null ? healthText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            timerText.fontSize = timerFontSize;
            timerText.fontStyle = FontStyle.Bold;
            timerText.color = timerColor;
            timerText.alignment = TextAnchor.MiddleLeft;
            timerText.raycastTarget = false;
        }

        private void Update()
        {
            if (stageController == null) stageController = FindAnyObjectByType<LevelTransitionController>();
            if (timerText == null) return;
            timerText.enabled = stageController != null;
            if (stageController == null) return;
            int seconds = Mathf.CeilToInt(stageController.RemainingLevelTime);
            timerText.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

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
