using UnityEngine;

namespace KoiGame.Cards
{
    public sealed class CardCanvasView : MonoBehaviour
    {
        [SerializeField] private RectTransform cardContainer;
        [SerializeField] private CardView cardPrefab;

        public void Configure(RectTransform container, CardView prefab)
        {
            cardContainer = container;
            cardPrefab = prefab;
        }

        public CardView CreateCard(CardOffer offer)
        {
            if (cardContainer == null || cardPrefab == null)
            {
                Debug.LogError("CardCanvasView requires a card container and card prefab.", this);
                return null;
            }
            CardView card = Instantiate(cardPrefab, cardContainer, false);
            card.gameObject.SetActive(true);
            card.Bind(offer);
            return card;
        }

        public void ClearCards()
        {
            if (cardContainer == null) return;
            for (int i = cardContainer.childCount - 1; i >= 0; i--)
                Destroy(cardContainer.GetChild(i).gameObject);
        }
    }
}
