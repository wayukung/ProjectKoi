using UnityEngine;

namespace KoiGame.Predators
{
    [RequireComponent(typeof(EnemyMovement2D))]
    public sealed class PatrollingEnemy : EnemyBase
    {
        [Header("Patrol Settings")]
        [SerializeField, Min(0f)] private float patrolSpeed = 1.5f;
        [SerializeField, Min(0f)] private float patrolDistance = 3f;
        [SerializeField] private int initialDirection = 1;

        private EnemyMovement2D movement;
        private float startX;
        private int direction;

        protected override void Awake()
        {
            base.Awake();
            movement = GetComponent<EnemyMovement2D>();
            if (movement == null)
            {
                movement = gameObject.AddComponent<EnemyMovement2D>();
            }

            direction = initialDirection < 0 ? -1 : 1;
        }

        private void Start()
        {
            startX = transform.position.x;
        }

        private void FixedUpdate()
        {
            if (isDead || movement == null) return;

            float distance = Mathf.Abs(patrolDistance);
            float leftLimit = startX - distance;
            float rightLimit = startX + distance;
            float currentX = transform.position.x;

            if ((direction > 0 && currentX >= rightLimit) || (direction < 0 && currentX <= leftLimit))
            {
                direction *= -1;
            }

            movement.TryMove(Vector2.right * (direction * Mathf.Max(0f, patrolSpeed)), out bool blocked);
            if (blocked)
            {
                direction *= -1;
                movement.TryMove(Vector2.right * (direction * Mathf.Max(0f, patrolSpeed)), out _);
            }
        }

        private void OnDrawGizmosSelected()
        {
            float centerX = Application.isPlaying ? startX : transform.position.x;
            float distance = Mathf.Abs(patrolDistance);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(centerX - distance, transform.position.y, 0f),
                new Vector3(centerX + distance, transform.position.y, 0f));
            Gizmos.DrawWireSphere(new Vector3(centerX - distance, transform.position.y, 0f), 0.08f);
            Gizmos.DrawWireSphere(new Vector3(centerX + distance, transform.position.y, 0f), 0.08f);
        }
    }
}
