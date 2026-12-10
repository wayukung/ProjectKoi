using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KoiGame.Cards
{
    public sealed class CardUIManager : MonoBehaviour
    {
        [SerializeField] private CardCanvasView canvasPrefab;
        [SerializeField, Min(0.05f)] private float popDuration = 0.28f;
        private CardCanvasView activeCanvas;
        private readonly List<CardView> cards = new List<CardView>();
        private bool selectionComplete;
        private int selectedIndex = -1;

        public void Configure(CardCanvasView prefab, float popTime)
        {
            canvasPrefab = prefab;
            popDuration = Mathf.Max(0.05f, popTime);
        }

        public int SelectedIndex => selectedIndex;

        public IEnumerator Present(IReadOnlyList<CardOffer> offers)
        {
            if (offers == null || offers.Count == 0 || canvasPrefab == null) yield break;
            if (EventSystem.current == null) new GameObject("CardEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            activeCanvas = Instantiate(canvasPrefab);
            activeCanvas.gameObject.name = "CardSelectionCanvas";
            selectionComplete = false;
            selectedIndex = -1;
            cards.Clear();
            for (int i = 0; i < offers.Count; i++)
            {
                CardView card = activeCanvas.CreateCard(offers[i]);
                if (card == null) continue;
                int choice = i;
                card.Clicked += () => Choose(choice);
                card.RectTransform.localScale = Vector3.zero;
                cards.Add(card);
                StartCoroutine(ScaleCard(card.RectTransform, Vector3.one, popDuration));
                yield return new WaitForSecondsRealtime(0.08f);
            }

            while (!selectionComplete) yield return null;
            foreach (var card in cards) StartCoroutine(ScaleCard(card.RectTransform, Vector3.zero, 0.18f));
            yield return new WaitForSecondsRealtime(0.2f);
            if (activeCanvas != null) Destroy(activeCanvas.gameObject);
            activeCanvas = null;
            cards.Clear();
        }

        private IEnumerator ScaleCard(RectTransform card, Vector3 target, float duration)
        {
            if (card == null) yield break;
            Vector3 start = card.localScale;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                card.localScale = Vector3.LerpUnclamped(start, target, eased);
                yield return null;
            }
            if (card != null) card.localScale = target;
        }

        private void Choose(int index)
        {
            if (selectionComplete) return;
            selectedIndex = index;
            selectionComplete = true;
        }
    }
}
