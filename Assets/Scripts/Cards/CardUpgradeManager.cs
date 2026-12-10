using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Points;
using KoiGame.Predators;

namespace KoiGame.Cards
{
    public sealed class CardUpgradeManager : MonoBehaviour
    {
        [Header("Card offer")]
        [SerializeField, Min(1)] private int cardsPerOffer = 3;
        [SerializeField, Min(0.05f)] private float cardPopDuration = 0.28f;
        [SerializeField] private CardCanvasView cardCanvasPrefab;
        [SerializeField] private List<CardOffer> cardPool = new List<CardOffer>();
        [Header("Default card icons")]
        [SerializeField] private Sprite reviveIcon;
        [SerializeField] private Sprite fartLaunchIcon;
        [SerializeField] private Sprite dartStrikeIcon;
        [SerializeField] private Sprite bountyIcon;
        [SerializeField] private Sprite comboDemonIcon;
        [Header("Upgrade values")]
        [SerializeField, Min(0f)] private float reviveInvincibilityDuration = 1f;
        [SerializeField, Min(0)] private int bountyPoints = 5;
        [SerializeField, Min(1)] private int comboDemonThreshold = 10;
        [SerializeField, Min(0f)] private float comboDemonDuration = 4f;
        [SerializeField, Min(0f)] private float dartStrikeRadius = 2.2f;
        [SerializeField, Min(0f)] private float dartStrikeKnockback = 7f;
        [SerializeField] private AudioClip dartStrikeSfx;
        [SerializeField, Min(0f)] private float fartLaunchRadius = 2.5f;
        [SerializeField, Min(0f)] private float fartLaunchKnockback = 8f;
        [SerializeField] private AudioClip fartLaunchSfx;

        private readonly HashSet<string> takenCards = new HashSet<string>();
        private KoiMovement player;
        private KoiHealth health;
        private KoiComboCounter combo;
        private PointSystem points;
        private CardUIManager ui;
        private bool reviveEnabled, dartStrikeEnabled, bountyEnabled, comboDemonEnabled;
        private Coroutine dragonRoutine;
        private SpriteRenderer bodyRenderer;
        private Color baseBodyColor = Color.white;
        private bool subscriptionsActive;

        private void Awake()
        {
            ResolveReferences();
            if (cardPool.Count == 0) BuildDefaultPool();
            else AssignMissingIcons();
            ui = gameObject.AddComponent<CardUIManager>();
            ui.Configure(cardCanvasPrefab, cardPopDuration);
        }

        private void ResolveReferences()
        {
            player ??= FindAnyObjectByType<KoiMovement>();
            health ??= player != null ? player.GetComponent<KoiHealth>() : null;
            combo ??= player != null ? player.GetComponent<KoiComboCounter>() : null;
            points ??= FindAnyObjectByType<PointSystem>();
            if (player != null)
            {
                if (!subscriptionsActive) player.OnConfirmedAttackHit += HandleAttackHit;
                var animator = player.GetComponentInChildren<KoiGame.Player.KoiSpriteAnimator>();
                bodyRenderer = animator != null ? animator.GetComponent<SpriteRenderer>() : player.GetComponentInChildren<SpriteRenderer>();
                if (bodyRenderer != null) baseBodyColor = bodyRenderer.color;
            }
            if (combo != null && !subscriptionsActive) combo.CountChanged += HandleComboChanged;
            subscriptionsActive = true;
        }

        private void OnEnable() => ResolveReferences();
        private void OnDisable()
        {
            if (player != null) player.OnConfirmedAttackHit -= HandleAttackHit;
            if (combo != null) combo.CountChanged -= HandleComboChanged;
            subscriptionsActive = false;
            if (dragonRoutine != null) StopCoroutine(dragonRoutine);
            if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
        }

        public IEnumerator SelectAndApply()
        {
            ResolveReferences();
            var offers = CardFactory.CreateOffers(cardPool, takenCards, cardsPerOffer);
            if (offers.Count == 0) yield break;
            yield return StartCoroutine(ui.Present(offers));
            int selected = ui.SelectedIndex;
            if (selected < 0 || selected >= offers.Count) yield break;
            CardOffer offer = offers[selected];
            takenCards.Add(offer.id);
            Apply(offer);
        }

        public void ResetRun()
        {
            takenCards.Clear();
            reviveEnabled = dartStrikeEnabled = bountyEnabled = comboDemonEnabled = false;
            player?.ClearRunCardEffects();
            health?.ClearCardRevive();
            if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
        }

        private void Apply(CardOffer offer)
        {
            switch (offer.upgrade)
            {
                case CardUpgradeType.Revive:
                    reviveEnabled = true;
                    health?.GrantCardRevive(reviveInvincibilityDuration);
                    break;
                case CardUpgradeType.FartLaunch:
                    player?.ConfigureFartLaunch(true, offer.value > 0f ? offer.value : 5f, fartLaunchRadius, fartLaunchKnockback, fartLaunchSfx);
                    break;
                case CardUpgradeType.DartStrike: dartStrikeEnabled = true; break;
                case CardUpgradeType.Bounty: bountyEnabled = true; break;
                case CardUpgradeType.ComboDemon: comboDemonEnabled = true; break;
            }
        }

        private void HandleAttackHit(Vector2 position, bool byDart)
        {
            if (bountyEnabled)
            {
                if (points == null) points = FindAnyObjectByType<PointSystem>();
                points?.Wallet.AddPoints(bountyPoints);
            }
            if (!byDart || !dartStrikeEnabled) return;
            KoiGame.Player.DartStyles.DartExplosionVisual.Spawn(position, dartStrikeRadius);
            if (dartStrikeSfx != null) AudioSource.PlayClipAtPoint(dartStrikeSfx, position);
            ApplyAreaEffect(position, dartStrikeRadius, dartStrikeKnockback);
        }

        private void HandleComboChanged(int count)
        {
            if (!comboDemonEnabled || count <= 0 || count % Mathf.Max(1, comboDemonThreshold) != 0) return;
            if (dragonRoutine != null) StopCoroutine(dragonRoutine);
            dragonRoutine = StartCoroutine(DragonState());
        }

        private IEnumerator DragonState()
        {
            player?.SetFreeActionsDuration(comboDemonDuration);
            float elapsed = 0f;
            while (elapsed < comboDemonDuration)
            {
                elapsed += Time.deltaTime;
                if (bodyRenderer != null) bodyRenderer.color = Mathf.FloorToInt(elapsed * 12f) % 2 == 0 ? new Color(1f, 0.78f, 0.12f, 1f) : baseBodyColor;
                yield return null;
            }
            if (bodyRenderer != null) bodyRenderer.color = baseBodyColor;
            dragonRoutine = null;
        }

        private void BuildDefaultPool()
        {
            cardPool.Add(new CardOffer { id = "revive", title = "Revive", description = "Once per run, when you would die, revive with 1 HP and 1 second of invincibility.", icon = reviveIcon, upgrade = CardUpgradeType.Revive, value = 1f });
            cardPool.Add(new CardOffer { id = "fart_launch", title = "Fart Launch", description = "When a Leap spends your last stamina charge, gain +5 launch power. Its burst knocks back enemies within 2.5 units.", icon = fartLaunchIcon, upgrade = CardUpgradeType.FartLaunch, value = 5f });
            cardPool.Add(new CardOffer { id = "dart_strike", title = "Dart Strike", description = "When a Dart kills an enemy or destroys a destructible, the impact triggers a 2.2-unit blast that knocks back nearby enemies.", icon = dartStrikeIcon, upgrade = CardUpgradeType.DartStrike });
            cardPool.Add(new CardOffer { id = "bounty", title = "Bounty", description = "Gain 5 points each time you kill an enemy or destroy a destructible.", icon = bountyIcon, upgrade = CardUpgradeType.Bounty, value = 5f });
            cardPool.Add(new CardOffer { id = "combo_demon", title = "Combo Demon", description = "Whenever your combo reaches a multiple of 10, Dart and Leap cost no stamina for 4 seconds. Your body flashes gold during the effect.", icon = comboDemonIcon, upgrade = CardUpgradeType.ComboDemon, value = 4f, secondaryValue = 10 });
        }

        private void AssignMissingIcons()
        {
            foreach (CardOffer offer in cardPool)
            {
                if (offer != null && offer.icon == null)
                    offer.icon = GetIcon(offer.upgrade);
            }
        }

        private Sprite GetIcon(CardUpgradeType upgrade)
        {
            return upgrade switch
            {
                CardUpgradeType.Revive => reviveIcon,
                CardUpgradeType.FartLaunch => fartLaunchIcon,
                CardUpgradeType.DartStrike => dartStrikeIcon,
                CardUpgradeType.Bounty => bountyIcon,
                CardUpgradeType.ComboDemon => comboDemonIcon,
                _ => null
            };
        }

        private static void ApplyAreaEffect(Vector2 center, float radius, float knockback)
        {
            var affected = new HashSet<EnemyBase>();
            foreach (var collider in Physics2D.OverlapCircleAll(center, radius))
            {
                if (collider == null) continue;
                var enemy = collider.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy is KoiGame.Destructibles.DestructibleObject ||
                    enemy.IsDeadForMovementCheck || !affected.Add(enemy)) continue;
                enemy.ApplyCardKnockback(center, knockback);
            }
        }
    }
}
