using System;
using UnityEngine;

namespace KoiGame.Shop
{
    [Serializable]
    public sealed class ShopItem
    {
        [Min(0)] public int maxHealth;
        [Min(0)] public int maxCharges;
        public ShopItem(int health, int charges) { maxHealth = health; maxCharges = charges; }
        public string Label => maxHealth > 0 && maxCharges > 0
            ? $"+{maxHealth} Max HP and +{maxCharges} Max Charge"
            : maxHealth > 0 ? $"+{maxHealth} Max HP" : $"+{maxCharges} Max Charge";
    }

    [Serializable]
    public sealed class ShopTier
    {
        [Min(1)] public int basePrice;
        public ShopItem[] items;
        public ShopTier(int price, params ShopItem[] pool) { basePrice = price; items = pool; }
    }

    /// <summary>Menu data is a value snapshot; the coordinator owns the actual stock.</summary>
    public readonly struct ShopOffer
    {
        public int SlotId { get; }
        public int Tier { get; }
        public string Label { get; }
        public int MaxHealth { get; }
        public int MaxCharges { get; }
        public int Price { get; }
        public bool SoldOut { get; }
        public ShopOffer(int slot, string label, int health, int charges, int price, bool sold = false)
        {
            SlotId = slot; Tier = slot + 1; Label = label; MaxHealth = health;
            MaxCharges = charges; Price = price; SoldOut = sold;
        }
        public ShopOffer Sold() => new ShopOffer(SlotId, Label, MaxHealth, MaxCharges, Price, true);
    }

    [CreateAssetMenu(menuName = "Koi/Shop/Shop Config", fileName = "ShopConfig_")]
    public sealed class ShopConfig : ScriptableObject
    {
        [Tooltip("Added to every tier price for each stage after 1-1 (including later levels).")]
        [SerializeField, Min(0)] private int priceIncreasePerStage = 5;
        [SerializeField] private ShopTier[] tiers =
        {
            new ShopTier(10, new ShopItem(1, 0), new ShopItem(0, 1)),
            new ShopTier(20, new ShopItem(2, 0), new ShopItem(0, 2)),
            new ShopTier(30, new ShopItem(1, 1))
        };

        public bool TryCreateOffers(int level, int stage, out ShopOffer[] offers, out string error)
        {
            offers = null;
            error = null;
            if (tiers == null || tiers.Length != 3 || priceIncreasePerStage < 0 || level < 1 || stage < 1 || stage > 3)
            { error = "Shop config requires three tiers and a valid stage."; return false; }

            var result = new ShopOffer[3];
            long stageOrdinal = ((long)level - 1) * 3 + stage - 1;
            for (int slot = 0; slot < 3; slot++)
            {
                var tier = tiers[slot];
                if (tier == null || tier.basePrice <= 0 || tier.items == null || tier.items.Length == 0)
                { error = $"Shop tier {slot + 1} needs a positive price and an item pool."; return false; }
                foreach (var item in tier.items)
                    if (item == null || item.maxHealth < 0 || item.maxCharges < 0 ||
                        (item.maxHealth == 0 && item.maxCharges == 0))
                    { error = $"Shop tier {slot + 1} contains an invalid upgrade."; return false; }
                long price = tier.basePrice + stageOrdinal * priceIncreasePerStage;
                if (price > int.MaxValue)
                { error = "Shop price exceeds the point wallet limit."; return false; }
                var selected = tier.items[UnityEngine.Random.Range(0, tier.items.Length)];
                result[slot] = new ShopOffer(slot, selected.Label, selected.maxHealth, selected.maxCharges, (int)price);
            }
            offers = result;
            return true;
        }
    }
}
