using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Predators
{
    [RequireComponent(typeof(EnemyMovement2D))]
    public class ChasingEnemy : EnemyBase
    {
        [Header("Chase Settings")]
        [SerializeField] private float chaseSpeed = 3.5f;
        [SerializeField] private float detectionRadius = 8.0f;
        [SerializeField] private bool chaseHorizontalOnly = false;

        private Transform playerTarget;
        private EnemyMovement2D movement;

        protected override void Awake()
        {
            base.Awake();
            movement = GetComponent<EnemyMovement2D>();
            if (movement == null)
            {
                movement = gameObject.AddComponent<EnemyMovement2D>();
            }
        }

        private void Start()
        {
            FindPlayer();
        }

        private void FindPlayer()
        {
            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                playerTarget = playerObj.transform;
            }
            else
            {
                var movement = UnityEngine.Object.FindAnyObjectByType<KoiMovement>();
                if (movement != null)
                {
                    playerTarget = movement.transform;
                }
            }
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (playerTarget == null)
            {
                FindPlayer();
                if (playerTarget == null) return;
            }

            float distanceToPlayer = Vector2.Distance(transform.position, playerTarget.position);

            if (distanceToPlayer <= detectionRadius)
            {
                Vector2 targetPos = playerTarget.position;
                Vector2 currentPos = transform.position;

                Vector2 direction = (targetPos - currentPos).normalized;
                if (chaseHorizontalOnly)
                {
                    direction.y = 0f;
                    direction.Normalize();
                }

                movement.TryMove(direction * Mathf.Max(0f, chaseSpeed), out _);
            }
            else
            {
                movement.TryMove(Vector2.zero, out _);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);
        }
    }
}
