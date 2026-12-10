using System;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Points;
using KoiGame.Subrooms;
using KoiGame.Waterfall;

namespace KoiGame.Shop
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ShopCoordinator : MonoBehaviour
    {
        [SerializeField] private ShopConfig config;
        [SerializeField] private ShopMenu menu;
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private TextMesh interactionPrompt;
        [SerializeField] private KoiMovement player;
        [SerializeField] private PointSystem pointSystem;
        [SerializeField] private LevelTransitionController stageController;
        [SerializeField] private SubroomController subroomController;

        private static ShopCoordinator activeShop;
        public static bool IsAnyOpen => activeShop != null && activeShop.sessionOpen;
        private ShopOffer[] offers;
        private BoxCollider2D interactionVolume;
        private Collider2D[] playerColliders;
        private SubroomRoom ownerRoom;
        private KoiHealth health;
        private KoiStamina stamina;
        private PointWallet wallet;
        private bool sessionOpen;
        private bool purchasing;
        private bool openedDuringCurrentVisit;
        private bool ownsSuspension;
        public bool IsInitialized => offers != null;
        public bool IsOpen => sessionOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => activeShop = null;

        private void Awake()
        {
            interactionVolume = GetComponent<BoxCollider2D>();
            interactionVolume.isTrigger = true;
            ownerRoom = GetComponentInParent<SubroomRoom>();
            if (player == null) player = FindAnyObjectByType<KoiMovement>();
            if (pointSystem == null) pointSystem = FindAnyObjectByType<PointSystem>();
            if (stageController == null) stageController = FindAnyObjectByType<LevelTransitionController>();
            if (subroomController == null) subroomController = FindAnyObjectByType<SubroomController>();
            if (player != null)
            {
                health = player.GetComponent<KoiHealth>();
                stamina = player.GetComponent<KoiStamina>();
                playerColliders = player.GetComponentsInChildren<Collider2D>();
            }
            if (menu != null) menu.Hide();
            SetPrompt(false);
        }

        private void OnEnable()
        {
            if (stageController != null) stageController.OnStageStarted += HandleStageStarted;
            if (menu != null) { menu.BuyRequested += HandleBuyRequested; menu.CloseRequested += CloseShop; }
            if (health != null) health.OnDeath += CloseShop;
        }

        private void Start()
        {
            // Generated chunks receive the stage event before Start; authored shops use current context.
            if (!IsInitialized && (stageController == null || !stageController.IsTransitioning))
                Initialize(stageController != null ? stageController.CurrentLevel : 1,
                    stageController != null ? stageController.CurrentStage : 1);
        }

        private void HandleStageStarted(int level, int stage)
        {
            if (!IsInitialized) Initialize(level, stage);
        }

        public bool Initialize(int level, int stage)
        {
            if (IsInitialized) return true;
            if (config == null) { Debug.LogError("Shop is missing its ShopConfig.", this); return false; }
            if (config.TryCreateOffers(level, stage, out offers, out string error)) return true;
            Debug.LogError(error, this);
            return false;
        }

        private bool RoomVisible => ownerRoom == null || (ownerRoom.VisualRoot != null && ownerRoom.VisualRoot.activeInHierarchy);
        private bool StageAvailable => stageController == null ||
            (!stageController.IsTransitioning && !stageController.IsCompleted && !stageController.IsGameOver);
        private bool DoorwayBusy => subroomController != null &&
            (subroomController.IsDecisionActive || subroomController.IsTransitionRunning);

        private void Update()
        {
            bool roomVisible = RoomVisible;
            if (visualRoot != null && visualRoot.activeSelf != roomVisible) visualRoot.SetActive(roomVisible);
            bool insideDetectionArea = ContainsPlayer();
            if (!insideDetectionArea) openedDuringCurrentVisit = false;
            if (sessionOpen)
            {
                SetPrompt(false);
                if (!roomVisible || !StageAvailable || health == null || !health.IsAlive || menu == null || !menu.IsVisible)
                    CloseShop();
                return;
            }
            SetPrompt(false);
            if (insideDetectionArea && CanOpen() && !openedDuringCurrentVisit)
                OpenShop();
        }

        private bool CanOpen() => IsInitialized && menu != null && player != null && health != null &&
            stamina != null && health.IsAlive && RoomVisible && StageAvailable && !DoorwayBusy &&
            !player.IsTransitionSuspended && !IsAnyOpen && pointSystem != null;

        private bool ContainsPlayer()
        {
            if (interactionVolume == null || !interactionVolume.enabled || playerColliders == null) return false;
            foreach (var collider in playerColliders)
                if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy &&
                    interactionVolume.Distance(collider).isOverlapped) return true;
            return false;
        }

        public bool OpenShop()
        {
            if (!CanOpen() || !ContainsPlayer()) return false;
            activeShop = this;
            sessionOpen = true;
            openedDuringCurrentVisit = true;
            wallet = pointSystem.Wallet;
            wallet.BalanceChanged += HandleBalanceChanged;
            ownsSuspension = !player.IsTransitionSuspended;
            if (ownsSuspension) player.SetTransitionSuspended(true);
            SetPrompt(false);
            menu.Show(offers, wallet.Balance);
            return true;
        }

        public bool TryPurchase(int slotId, out string error)
        {
            error = null;
            if (purchasing || !sessionOpen || activeShop != this || menu == null || !menu.IsVisible ||
                health == null || !health.IsAlive || !StageAvailable || !RoomVisible || wallet == null)
            { error = "Shop is unavailable."; return false; }
            if (offers == null || slotId < 0 || slotId >= offers.Length || offers[slotId].SoldOut)
            { error = "This offer is sold out or unavailable."; return false; }
            var offer = offers[slotId];
            if (offer.Price <= 0 || offer.MaxHealth < 0 || offer.MaxCharges < 0 ||
                (offer.MaxHealth == 0 && offer.MaxCharges == 0) || (offer.MaxCharges > 0 && stamina == null))
            { error = "Invalid upgrade."; return false; }
            purchasing = true;
            try
            {
                if (!wallet.TrySpend(offer.Price)) { error = "Not enough points."; return false; }
                offers[slotId] = offer.Sold();
                if (offer.MaxHealth > 0) health.AddRunMaxHealth(offer.MaxHealth, offer.MaxHealth);
                if (offer.MaxCharges > 0) stamina.AddRunCapacity(offer.MaxCharges);
                RefreshMenu("Purchased " + offer.Label);
                return true;
            }
            finally { purchasing = false; }
        }

        private void HandleBuyRequested(int slot)
        {
            if (!TryPurchase(slot, out string error)) RefreshMenu(error);
        }
        private void HandleBalanceChanged(int balance) { if (!purchasing) RefreshMenu(string.Empty); }
        private void RefreshMenu(string message)
        {
            if (sessionOpen && menu != null && wallet != null) menu.Present(offers, wallet.Balance, message);
        }

        public void CloseShop()
        {
            if (!sessionOpen) return;
            sessionOpen = false;
            if (wallet != null) wallet.BalanceChanged -= HandleBalanceChanged;
            wallet = null;
            if (menu != null) menu.Hide();
            if (ownsSuspension && player != null && (stageController == null || !stageController.IsTransitioning))
                player.SetTransitionSuspended(false);
            ownsSuspension = false;
            if (activeShop == this) activeShop = null;
        }

        private void SetPrompt(bool show)
        {
            if (interactionPrompt != null) interactionPrompt.gameObject.SetActive(show);
        }
        private void OnDisable()
        {
            CloseShop();
            SetPrompt(false);
            if (stageController != null) stageController.OnStageStarted -= HandleStageStarted;
            if (menu != null) { menu.BuyRequested -= HandleBuyRequested; menu.CloseRequested -= CloseShop; }
            if (health != null) health.OnDeath -= CloseShop;
        }
    }
}
