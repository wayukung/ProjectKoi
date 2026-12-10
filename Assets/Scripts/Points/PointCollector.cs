using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Points
{
    public sealed class PointCollector : MonoBehaviour
    {
        [SerializeField] private KoiMovement movement;
        [SerializeField] private KoiHealth health;
        [SerializeField] private Collider2D collectionCollider;
        [SerializeField] private float attractionRange = 2.5f;
        [SerializeField] private float collectionRange = 0.18f;

        public bool CanCollect => enabled && gameObject.activeInHierarchy &&
            (health == null || health.IsAlive) &&
            (movement == null || !movement.IsTransitionSuspended);
        public Vector2 CollectionPosition => collectionCollider != null
            ? collectionCollider.bounds.center
            : transform.position;
        public float AttractionRange => attractionRange;
        public float CollectionRange => collectionRange;

        private void Awake()
        {
            if (movement == null) movement = GetComponent<KoiMovement>();
            if (health == null) health = GetComponent<KoiHealth>();
            if (collectionCollider == null) collectionCollider = GetComponent<Collider2D>();
        }
    }
}
