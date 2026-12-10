using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KoiGame.UI
{
    /// <summary>Shows the player's stamina charges as a vertical stack beside Koi.</summary>
    public sealed class StaminaUIBar : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Player.KoiStamina staminaTarget;
        [SerializeField] private UnityEngine.Camera worldCamera;
        [SerializeField] private Vector2 playerScreenOffset = new Vector2(-42f, 0f);

        [Header("Charge Segments")]
        [SerializeField] private Vector2 segmentSize = new Vector2(20f, 10f);
        [SerializeField, Min(0f)] private float segmentSpacing = 4f;
        [SerializeField] private Color availableChargeColor = new Color(0.2f, 0.9f, 0.6f, 1f);
        [SerializeField] private Color spentChargeColor = new Color(0.2f, 0.9f, 0.6f, 0.22f);
        [SerializeField] private Color backingColor = new Color(0.03f, 0.08f, 0.11f, 0.55f);

        [Header("Legacy UI References")]
        [SerializeField] private Image fillImage;
        [SerializeField] private Text chargeCountText;

        private readonly List<Image> segments = new List<Image>();
        private RectTransform barRect;
        private RectTransform canvasRect;
        private Canvas rootCanvas;
        private Image backingImage;
        private int builtMaxCharges = -1;
        private int displayedCharges = -1;

        private void Awake()
        {
            barRect = transform as RectTransform;
            rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
            canvasRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;

            if (staminaTarget == null)
                staminaTarget = FindAnyObjectByType<Player.KoiStamina>();
            if (worldCamera == null)
                worldCamera = rootCanvas != null && rootCanvas.worldCamera != null
                    ? rootCanvas.worldCamera
                    : UnityEngine.Camera.main;

            if (fillImage != null) fillImage.gameObject.SetActive(false);
            if (chargeCountText != null) chargeCountText.gameObject.SetActive(false);
            var oldBackground = transform.Find("Background");
            if (oldBackground != null) oldBackground.gameObject.SetActive(false);

            if (barRect != null)
            {
                barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 0.5f);
                barRect.pivot = new Vector2(0.5f, 0.5f);
            }

            backingImage = GetComponent<Image>();
            if (backingImage == null) backingImage = gameObject.AddComponent<Image>();
            backingImage.sprite = fillImage != null ? fillImage.sprite : null;
            backingImage.color = backingColor;
            backingImage.raycastTarget = false;
        }

        private void LateUpdate()
        {
            if (staminaTarget == null)
                staminaTarget = FindAnyObjectByType<Player.KoiStamina>();
            if (rootCanvas == null)
            {
                rootCanvas = GetComponentInParent<Canvas>();
                if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
                canvasRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;
            }
            if (worldCamera == null) worldCamera = UnityEngine.Camera.main;
            if (staminaTarget == null || barRect == null || canvasRect == null || rootCanvas == null || worldCamera == null)
            {
                SetVisible(false);
                return;
            }

            EnsureSegmentCount(staminaTarget.MaxCharges);
            bool visible = PositionBesidePlayer();
            SetVisible(visible);
            if (visible) RefreshCharges();
        }

        private void EnsureSegmentCount(int maxCharges)
        {
            maxCharges = Mathf.Max(1, maxCharges);
            if (builtMaxCharges == maxCharges) return;

            for (int i = segments.Count - 1; i >= 0; i--)
            {
                if (segments[i] != null) Destroy(segments[i].gameObject);
            }
            segments.Clear();
            builtMaxCharges = maxCharges;

            float height = maxCharges * segmentSize.y + (maxCharges - 1) * segmentSpacing;
            float width = segmentSize.x + 8f;
            barRect.sizeDelta = new Vector2(width, height + 8f);
            if (backingImage != null) backingImage.color = backingColor;

            Sprite segmentSprite = fillImage != null ? fillImage.sprite : null;
            for (int i = 0; i < maxCharges; i++)
            {
                var segmentObject = new GameObject("Charge_" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                segmentObject.layer = gameObject.layer;
                segmentObject.transform.SetParent(transform, false);
                var rect = (RectTransform)segmentObject.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = segmentSize;
                // Stack from the bottom so available charges read like a vertical meter.
                rect.anchoredPosition = new Vector2(0f, -height * 0.5f + segmentSize.y * 0.5f + i * (segmentSize.y + segmentSpacing));

                var image = segmentObject.GetComponent<Image>();
                image.sprite = segmentSprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.raycastTarget = false;
                segments.Add(image);
            }
            displayedCharges = -1;
        }

        private bool PositionBesidePlayer()
        {
            Vector3 screenPoint = worldCamera.WorldToScreenPoint(staminaTarget.transform.position);
            bool visible = screenPoint.z > 0f && screenPoint.x >= 0f && screenPoint.x <= Screen.width &&
                           screenPoint.y >= 0f && screenPoint.y <= Screen.height;
            if (!visible) return false;

            UnityEngine.Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, uiCamera, out Vector2 localPoint))
                return false;

            float scale = Mathf.Max(0.01f, rootCanvas.scaleFactor);
            barRect.anchoredPosition = localPoint + playerScreenOffset / scale;
            return true;
        }

        private void SetVisible(bool visible)
        {
            if (backingImage != null) backingImage.enabled = visible;
            foreach (var segment in segments)
                if (segment != null) segment.enabled = visible;
        }

        private void RefreshCharges()
        {
            if (displayedCharges == staminaTarget.CurrentCharges) return;
            displayedCharges = staminaTarget.CurrentCharges;
            for (int i = 0; i < segments.Count; i++)
                if (segments[i] != null)
                    segments[i].color = i < displayedCharges ? availableChargeColor : spentChargeColor;
        }

        public void SetTarget(Player.KoiStamina target)
        {
            staminaTarget = target;
            displayedCharges = -1;
        }

        public void SetFillImage(Image image)
        {
            fillImage = image;
            if (backingImage != null) backingImage.sprite = image != null ? image.sprite : null;
            builtMaxCharges = -1;
        }
    }
}
