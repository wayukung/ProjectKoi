using UnityEngine;

namespace KoiGame.Points
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public sealed class PointOrb : MonoBehaviour
    {
        [Header("Value and Size")]
        [SerializeField, Min(1)] private int pointValue = 1;
        [SerializeField, Min(0.01f)] private float baseScale = 2.5f;
        [SerializeField, Min(0.01f)] private float scalePerAdditionalPoint = 0.25f;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float attractionDelay = 0.12f;
        [SerializeField, Min(0f)] private float gravity = 18f;
        [SerializeField, Min(0f)] private float maxFallSpeed = 14f;
        [SerializeField, Min(0f)] private float attractionAcceleration = 30f;
        [SerializeField, Min(0f)] private float maxAttractionSpeed = 12f;
        [SerializeField] private Vector2 launchVelocityX = new Vector2(-1.5f, 1.5f);
        [SerializeField] private Vector2 launchVelocityY = new Vector2(2.5f, 4f);

        private Rigidbody2D body;
        private Collider2D orbCollider;
        private PointSystem pointSystem;
        private PointCollector collector;
        private float attractionTimer;
        private bool initialized;
        private bool collected;
        private bool isBeingSucked;

        public int PointValue => pointValue;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            orbCollider = GetComponent<Collider2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            ApplyScale(pointValue);
        }

        private void Start()
        {
            if (!initialized)
            {
                pointSystem = FindFirstObjectByType<PointSystem>();
                collector = pointSystem != null ? pointSystem.Collector : FindFirstObjectByType<PointCollector>();
                if (pointSystem != null) pointSystem.RegisterOrb(this);
            }

            body.linearVelocity = new Vector2(Random.Range(launchVelocityX.x, launchVelocityX.y), Random.Range(launchVelocityY.x, launchVelocityY.y));
        }

        public void Initialize(PointSystem owner, int value)
        {
            pointSystem = owner;
            collector = owner != null ? owner.Collector : FindFirstObjectByType<PointCollector>();
            pointValue = Mathf.Max(1, value);
            initialized = true;
            attractionTimer = attractionDelay;
            ApplyScale(pointValue);
        }

        private void FixedUpdate()
        {
            if (collected || body == null || !body.simulated) return;
            if (collector == null) collector = pointSystem != null ? pointSystem.Collector : FindFirstObjectByType<PointCollector>();

            attractionTimer -= Time.fixedDeltaTime;
            Vector2 velocity = body.linearVelocity;
            velocity.y = Mathf.Max(velocity.y - gravity * Time.fixedDeltaTime, -maxFallSpeed);
            if (collector != null && collector.CanCollect && attractionTimer <= 0f)
            {
                Vector2 target = collector.CollectionPosition;
                float distance = Vector2.Distance(body.position, target);
                if (!isBeingSucked && distance <= collector.AttractionRange)
                {
                    isBeingSucked = true;
                    if (orbCollider != null)
                    {
                        orbCollider.enabled = false;
                    }
                }

                if (isBeingSucked)
                {
                    velocity = Vector2.MoveTowards(velocity, (target - body.position).normalized * maxAttractionSpeed,
                        attractionAcceleration * Time.fixedDeltaTime);
                    if (distance <= collector.CollectionRange && TryCollect()) return;
                }
            }

            body.linearVelocity = velocity;
        }

        private bool TryCollect()
        {
            if (collected || collector == null || !collector.CanCollect) return false;
            if (pointSystem == null) pointSystem = FindFirstObjectByType<PointSystem>();
            if (pointSystem == null || !pointSystem.Wallet.AddPoints(pointValue)) return false;

            collected = true;
            isBeingSucked = false;
            pointSystem.UnregisterOrb(this);
            if (orbCollider != null) orbCollider.enabled = false;
            body.simulated = false;
            Destroy(gameObject);
            return true;
        }

        internal void DisableForClear()
        {
            if (collected) return;
            collected = true;
            isBeingSucked = false;
            if (pointSystem != null) pointSystem.UnregisterOrb(this);
            Destroy(gameObject);
        }

        private void ApplyScale(int value)
        {
            float scale = baseScale + Mathf.Max(0, value - 1) * scalePerAdditionalPoint;
            transform.localScale = Vector3.one * scale;
        }

    }
}
