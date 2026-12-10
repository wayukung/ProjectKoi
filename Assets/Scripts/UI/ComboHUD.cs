using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KoiGame.Player;

namespace KoiGame.UI
{
    public sealed class ComboHUD : MonoBehaviour
    {
        [SerializeField] private KoiComboCounter comboCounter;
        [SerializeField] private Text comboText;

        [Header("Floating Landing Rewards")]
        [SerializeField, Min(0.1f)] private float rewardDuration = 1.25f;
        [SerializeField, Min(0f)] private float rewardRiseDistance = 60f;
        [SerializeField] private Vector2 rewardOffset = new Vector2(0f, 60f);
        [SerializeField] private Vector2 rewardTextSize = new Vector2(360f, 100f);
        [SerializeField, Min(1)] private int rewardFontSize = 24;
        [SerializeField] private Color rewardColor = Color.white;
        [SerializeField, Range(0f, 0.95f)] private float rewardFadeStart = 0.5f;
        private readonly List<GameObject> rewardPopups = new List<GameObject>();

        private void OnEnable()
        {
            if (comboCounter == null) comboCounter = FindFirstObjectByType<KoiComboCounter>();
            if (comboCounter != null)
            {
                comboCounter.CountChanged += Refresh;
                comboCounter.RewardsGranted += HandleRewardsGranted;
                Refresh(comboCounter.Count);
            }
            else
            {
                Refresh(0);
            }
        }

        private void OnDisable()
        {
            if (comboCounter != null)
            {
                comboCounter.CountChanged -= Refresh;
                comboCounter.RewardsGranted -= HandleRewardsGranted;
            }
            StopAllCoroutines();
            foreach (GameObject popup in rewardPopups)
                if (popup != null) Destroy(popup);
            rewardPopups.Clear();
        }

        private void HandleRewardsGranted(int maxHealth, int points)
        {
            string message = maxHealth > 0 ? $"+ {maxHealth} Max HP" : string.Empty;
            if (points > 0)
                message += (message.Length > 0 ? "\n" : string.Empty) + $"+ {points} Points";
            if (message.Length > 0)
                StartCoroutine(FloatReward(message));
        }

        private IEnumerator FloatReward(string message)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) yield break;
            canvas = canvas.rootCanvas;
            var canvasRect = canvas.transform as RectTransform;
            if (canvasRect == null) yield break;

            UnityEngine.Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas.worldCamera;
            UnityEngine.Camera worldCamera = UnityEngine.Camera.main;
            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(uiCamera, transform.position);
            if (worldCamera != null && comboCounter != null)
            {
                Vector3 playerScreenPosition = worldCamera.WorldToScreenPoint(comboCounter.transform.position);
                if (playerScreenPosition.z <= 0f) yield break;
                screenPosition = playerScreenPosition;
            }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition,
                uiCamera, out Vector2 localPosition)) yield break;

            var popup = new GameObject("ComboRewardPopup", typeof(RectTransform), typeof(Text),
                typeof(CanvasGroup), typeof(Outline));
            popup.transform.SetParent(canvas.transform, false);
            rewardPopups.Add(popup);
            var rect = popup.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = canvasRect.pivot;
            rect.sizeDelta = rewardTextSize;
            Vector2 startPosition = localPosition + rewardOffset;
            rect.anchoredPosition = startPosition;

            var text = popup.GetComponent<Text>();
            text.text = message;
            text.font = comboText != null && comboText.font != null
                ? comboText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = rewardFontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = rewardColor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            popup.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            var group = popup.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            float elapsed = 0f;
            float duration = Mathf.Max(0.1f, rewardDuration);
            float fadeStart = Mathf.Clamp(rewardFadeStart, 0f, 0.95f);
            while (elapsed < duration && popup != null)
            {
                float progress = Mathf.Clamp01(elapsed / duration);
                rect.anchoredPosition = startPosition + Vector2.up * (rewardRiseDistance * progress);
                group.alpha = 1f - Mathf.InverseLerp(fadeStart, 1f, progress);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            rewardPopups.Remove(popup);
            if (popup != null) Destroy(popup);
        }

        private void Refresh(int count)
        {
            if (comboText != null) comboText.text = "COMBO " + count;
        }
    }
}
