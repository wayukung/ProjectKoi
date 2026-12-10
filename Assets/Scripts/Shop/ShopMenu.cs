using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace KoiGame.Shop
{
    /// <summary>Displays offer snapshots and emits intent. No wallet or upgrade access.</summary>
    public sealed class ShopMenu : MonoBehaviour
    {
        [Serializable]
        public sealed class OfferView
        {
            public UnityEngine.UI.Button buyButton;
            public UnityEngine.UI.Text tierText;
            public UnityEngine.UI.Text itemText;
            public UnityEngine.UI.Text priceText;
        }

        [SerializeField] private UnityEngine.UI.Text balanceText;
        [SerializeField] private UnityEngine.UI.Text messageText;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private OfferView[] options = new OfferView[3];
        public event Action<int> BuyRequested;
        public event Action CloseRequested;
        private bool visible;
        private bool cancelReleaseRequired;
        private GameObject previousSelection;

        public bool IsVisible => visible && gameObject.activeInHierarchy;

        private void Awake()
        {
            for (int i = 0; i < options.Length; i++)
            {
                int slot = i;
                if (options[i]?.buyButton != null)
                    options[i].buyButton.onClick.AddListener(() => { if (visible) BuyRequested?.Invoke(slot); });
            }
            if (closeButton != null) closeButton.onClick.AddListener(RequestClose);
        }

        public void Show(IReadOnlyList<ShopOffer> offers, int balance)
        {
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            gameObject.SetActive(true);
            visible = true;
            cancelReleaseRequired = CancelHeld();
            Present(offers, balance, string.Empty);
            SelectAvailable();
        }

        public void Present(IReadOnlyList<ShopOffer> offers, int balance, string message)
        {
            if (balanceText != null) balanceText.text = $"POINTS  {balance}";
            if (messageText != null) messageText.text = message;
            for (int i = 0; i < options.Length; i++)
            {
                var view = options[i];
                if (view == null || view.buyButton == null) continue;
                bool exists = offers != null && i < offers.Count;
                view.buyButton.gameObject.SetActive(exists);
                if (!exists) continue;
                var offer = offers[i];
                // The slot's heading is the current price; tier names are not shown to players.
                if (view.tierText != null) view.tierText.text = $"{offer.Price} Points";
                if (view.itemText != null) view.itemText.text = offer.Label;
                if (view.priceText != null) view.priceText.text = "Buy";
                view.buyButton.interactable = !offer.SoldOut && balance >= offer.Price;
            }
            if (visible && EventSystem.current != null)
            {
                var selected = EventSystem.current.currentSelectedGameObject;
                var button = selected != null ? selected.GetComponent<UnityEngine.UI.Button>() : null;
                if (button == null || !button.IsInteractable()) SelectAvailable();
            }
        }

        public void Hide()
        {
            bool hadVisibleMenu = visible;
            visible = false;
            gameObject.SetActive(false);
            if (hadVisibleMenu && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                    ? previousSelection : null);
            previousSelection = null;
        }

        private void SelectAvailable()
        {
            if (EventSystem.current == null) return;
            foreach (var option in options)
                if (option?.buyButton != null && option.buyButton.IsInteractable())
                { EventSystem.current.SetSelectedGameObject(option.buyButton.gameObject); return; }
            if (closeButton != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }

        private static bool CancelHeld() => (Keyboard.current != null && Keyboard.current.escapeKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.isPressed);

        private void Update()
        {
            if (!visible) return;
            if (cancelReleaseRequired) { if (!CancelHeld()) cancelReleaseRequired = false; return; }
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)) RequestClose();
        }

        private void RequestClose() { if (visible) CloseRequested?.Invoke(); }
        private void OnDisable()
        {
            if (!visible) return;
            visible = false;
            CloseRequested?.Invoke();
        }
    }
}
