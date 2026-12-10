using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KoiGame.Cards
{
    /// <summary>Builds a no-duplicate offer from the configured run card pool.</summary>
    public static class CardFactory
    {
        public static List<CardOffer> CreateOffers(IReadOnlyList<CardOffer> pool, ISet<string> alreadyTaken, int offerCount)
        {
            var available = pool == null ? new List<CardOffer>() : pool.Where(card => card != null && !string.IsNullOrWhiteSpace(card.id) && (alreadyTaken == null || !alreadyTaken.Contains(card.id))).ToList();
            var offers = new List<CardOffer>(Mathf.Min(offerCount, available.Count));
            while (offers.Count < offerCount && available.Count > 0)
            {
                int index = Random.Range(0, available.Count);
                offers.Add(available[index]);
                available.RemoveAt(index);
            }
            return offers;
        }
    }
}
