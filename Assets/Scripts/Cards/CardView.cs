using System;
using UnityEngine;
using UnityEngine.UI;

namespace KoiGame.Cards
{
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [SerializeField] private Text heading;
        [SerializeField] private Text description;

        public RectTransform RectTransform => (RectTransform)transform;
        public event Action Clicked;

        public void Configure(Button clickButton, Image cardIcon, Text cardHeading, Text cardDescription)
        {
            button = clickButton;
            icon = cardIcon;
            heading = cardHeading;
            description = cardDescription;
        }

        private void Awake()
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(NotifyClicked);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(NotifyClicked);
        }

        public void Bind(CardOffer offer)
        {
            if (offer == null) return;
            if (heading != null) heading.text = offer.title;
            if (description != null) description.text = offer.description;
            if (icon != null && offer.icon != null) icon.sprite = offer.icon;
        }

        private void NotifyClicked() => Clicked?.Invoke();
    }
}
