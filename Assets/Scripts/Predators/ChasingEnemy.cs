using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Predators
{
    public class ChasingEnemy : EnemyBase
    {
        [Header("Chase Settings")]
        [SerializeField] private float chaseSpeed = 3.5f;
        [SerializeField] private float detectionRadius = 8.0f;
        [SerializeField] private bool chaseHorizontalOnly = false;

        private Transform playerTarget;
        private Rigidbody2D rb;

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.freezeRotation = true;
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

                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = direction * chaseSpeed;
#else
                    rb.velocity = direction * chaseSpeed;
#endif
                }
                else
                {
                    transform.position = Vector2.MoveTowards(transform.position, targetPos, chaseSpeed * Time.fixedDeltaTime);
                }
            }
            else
            {
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);
        }
    }
}
