using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KoiGame.UI
{
    public sealed class StageTransitionView : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float fadeDuration = 0.35f;
        [SerializeField, Min(0f)] private float blackHoldDuration = 5f;
        [SerializeField, Min(0f)] private float levelClearedDelay = 0.2f;
        [SerializeField, Min(0f)] private float levelClearedHoldDuration = 1.2f;
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField] private GameObject completionPanel;
        [SerializeField] private Button restartButton;
        [SerializeField] private string gameOverMessage = "GAME OVER";
        [SerializeField] private string restartButtonLabel = "Restart";

        private Text completionText;
        private GameObject levelClearedPanel;
        private Text levelClearedText;
        private Action restartAction;

        public float Alpha => fadeGroup != null ? fadeGroup.alpha : 0f;
        public float FadeDuration => fadeDuration;
        public float BlackHoldDuration => blackHoldDuration;
        public bool CompletionVisible => completionPanel != null && completionPanel.activeSelf;

        private void Awake()
        {
            BuildRuntimeViewIfNeeded();
            ResetView();
        }

        private void OnDestroy()
        {
            if (restartButton != null) restartButton.onClick.RemoveListener(InvokeRestart);
        }

        public IEnumerator FadeTo(float alpha, float duration = -1f)
        {
            if (fadeGroup == null) yield break;
            float start = fadeGroup.alpha;
            float time = duration < 0f ? fadeDuration : duration;
            if (time <= 0f)
            {
                fadeGroup.alpha = Mathf.Clamp01(alpha);
                fadeGroup.blocksRaycasts = fadeGroup.alpha > 0.001f;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < time)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(start, alpha, Mathf.Clamp01(elapsed / time));
                fadeGroup.blocksRaycasts = fadeGroup.alpha > 0.001f;
                yield return null;
            }
            fadeGroup.alpha = Mathf.Clamp01(alpha);
            fadeGroup.blocksRaycasts = fadeGroup.alpha > 0.001f;
        }

        public IEnumerator HoldBlack()
        {
            if (blackHoldDuration > 0f)
                yield return new WaitForSecondsRealtime(blackHoldDuration);
        }

        public IEnumerator ShowLevelCleared(int level, int stage)
        {
            if (levelClearedPanel == null || levelClearedText == null)
                yield break;

            if (levelClearedDelay > 0f)
                yield return new WaitForSecondsRealtime(levelClearedDelay);

            levelClearedText.text = $"LEVEL {level}-{stage} CLEARED";
            levelClearedPanel.SetActive(true);
            if (levelClearedHoldDuration > 0f)
                yield return new WaitForSecondsRealtime(levelClearedHoldDuration);
        }

        public void HideLevelCleared()
        {
            if (levelClearedPanel != null)
                levelClearedPanel.SetActive(false);
        }

        public void ShowCompletion(Action onRestart)
        {
            restartAction = onRestart;
            if (completionText != null)
                completionText.text = "Run Complete\nAll 6 stages cleared";
            SetRestartButtonLabel("Restart");
            ShowRestartPanel();
        }

        public void ShowGameOver(Action onRestart)
        {
            restartAction = onRestart;
            if (completionText != null)
                completionText.text = gameOverMessage;
            SetRestartButtonLabel(restartButtonLabel);
            ShowRestartPanel();
        }

        private void ShowRestartPanel()
        {
            if (completionPanel != null) completionPanel.SetActive(true);
            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(InvokeRestart);
                restartButton.onClick.AddListener(InvokeRestart);
                EventSystem.current?.SetSelectedGameObject(restartButton.gameObject);
            }
        }

        private void SetRestartButtonLabel(string label)
        {
            if (restartButton == null) return;
            Text buttonText = restartButton.GetComponentInChildren<Text>();
            if (buttonText != null) buttonText.text = label;
        }

        public void ResetView()
        {
            restartAction = null;
            if (completionPanel != null) completionPanel.SetActive(false);
            HideLevelCleared();
            if (fadeGroup != null)
            {
                fadeGroup.alpha = 0f;
                fadeGroup.blocksRaycasts = false;
                fadeGroup.interactable = false;
            }
        }

        private void InvokeRestart() => restartAction?.Invoke();

        private void BuildRuntimeViewIfNeeded()
        {
            if (fadeGroup == null)
            {
                var fadeObject = new GameObject("StageFade", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                fadeObject.transform.SetParent(transform, false);
                var rect = fadeObject.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                fadeObject.GetComponent<Image>().color = Color.black;
                fadeGroup = fadeObject.GetComponent<CanvasGroup>();
            }

            if (completionPanel != null) return;
            var panel = new GameObject("CompletionPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.2f, 0.22f);
            panelRect.anchorMax = new Vector2(0.8f, 0.78f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.03f, 0.08f, 0.12f, 0.96f);
            completionPanel = panel;

            var label = new GameObject("CompletionText", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(panel.transform, false);
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0.05f, 0.42f);
            labelRect.anchorMax = new Vector2(0.95f, 0.9f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            completionText = label.GetComponent<Text>();
            completionText.alignment = TextAnchor.MiddleCenter;
            completionText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            completionText.fontSize = 32;
            completionText.color = Color.white;

            var buttonObject = new GameObject("RestartButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(panel.transform, false);
            var buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.28f, 0.12f);
            buttonRect.anchorMax = new Vector2(0.72f, 0.34f);
            buttonRect.offsetMin = Vector2.zero;
            buttonRect.offsetMax = Vector2.zero;
            buttonObject.GetComponent<Image>().color = new Color(0.1f, 0.55f, 0.72f, 1f);
            restartButton = buttonObject.GetComponent<Button>();

            var buttonLabel = new GameObject("Label", typeof(RectTransform), typeof(Text));
            buttonLabel.transform.SetParent(buttonObject.transform, false);
            var buttonLabelRect = buttonLabel.GetComponent<RectTransform>();
            buttonLabelRect.anchorMin = Vector2.zero;
            buttonLabelRect.anchorMax = Vector2.one;
            buttonLabelRect.offsetMin = Vector2.zero;
            buttonLabelRect.offsetMax = Vector2.zero;
            var text = buttonLabel.GetComponent<Text>();
            text.text = "Restart";
            text.alignment = TextAnchor.MiddleCenter;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 22;
            text.color = Color.white;

            var clearedObject = new GameObject("LevelClearedPanel", typeof(RectTransform), typeof(Text));
            clearedObject.transform.SetParent(transform, false);
            var clearedRect = clearedObject.GetComponent<RectTransform>();
            clearedRect.anchorMin = new Vector2(0.1f, 0.42f);
            clearedRect.anchorMax = new Vector2(0.9f, 0.58f);
            clearedRect.offsetMin = Vector2.zero;
            clearedRect.offsetMax = Vector2.zero;
            levelClearedText = clearedObject.GetComponent<Text>();
            levelClearedText.alignment = TextAnchor.MiddleCenter;
            levelClearedText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            levelClearedText.fontSize = 42;
            levelClearedText.fontStyle = FontStyle.Bold;
            levelClearedText.color = Color.white;
            levelClearedPanel = clearedObject;
            levelClearedPanel.SetActive(false);
        }
    }
}
