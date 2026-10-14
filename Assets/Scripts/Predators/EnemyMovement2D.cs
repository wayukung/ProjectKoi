using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Predators
{
    /// <summary>
    /// Shared obstacle-aware movement for enemies. Ground is intentionally excluded;
    /// Border and SolidObstacle are the default blockers.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public sealed class EnemyMovement2D : MonoBehaviour
    {
        [Header("Movement Collision")]
        [SerializeField] private LayerMask blockingLayers;
        [SerializeField, Min(0f)] private float collisionClearance = 0.02f;
        [SerializeField, Min(1)] private int castBufferSize = 8;

        private Rigidbody2D body;
        private Collider2D movementCollider;
        private ContactFilter2D blockingFilter;
        private RaycastHit2D[] castResults;
        private EnemyBase enemy;
        private Collider2D hurtbox;
        private KoiMovement playerTarget;

        public LayerMask BlockingLayers => blockingLayers;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            enemy = GetComponent<EnemyBase>();
            hurtbox = GetComponent<Collider2D>();
            castResults = new RaycastHit2D[Mathf.Max(1, castBufferSize)];

            if (blockingLayers.value == 0)
            {
                blockingLayers = LayerMask.GetMask("Border", "SolidObstacle");
            }

            blockingFilter = new ContactFilter2D();
            blockingFilter.SetLayerMask(blockingLayers);
            blockingFilter.useTriggers = false;

            body.gravityScale = 0f;
            body.freezeRotation = true;
        }

        private void Start()
        {
            // EnemyBase converts existing hurtboxes to triggers in Awake. Create this
            // separate physical blocker afterward so it remains a non-trigger collider.
            Collider2D hurtbox = GetComponent<Collider2D>();
            movementCollider = CreateMovementCollider(hurtbox);
            // IncludeLayers adds contacts; exclude every non-blocking layer so this
            // physical collider cannot block the player or interact with Ground.
            // IncludeLayers is additive in Unity; it does not act as an allowlist.
            // Keep it empty and use the exclusion mask so this collider only
            // contacts Border/SolidObstacle and never blocks Player/Ground.
            movementCollider.includeLayers = 0;
            movementCollider.excludeLayers = ~blockingLayers;
            IgnorePlayerContacts();
        }

        private void FixedUpdate()
        {
            if (enemy == null || enemy.KillMethod != EnemyKillMethod.Dart || enemy.IsDeadForMovementCheck)
            {
                return;
            }

            if (playerTarget == null)
            {
                playerTarget = FindAnyObjectByType<KoiMovement>();
            }

            if (playerTarget == null || !playerTarget.IsDarting || hurtbox == null)
            {
                return;
            }

            Collider2D playerCollider = playerTarget.GetComponent<Collider2D>();
            if (playerCollider == null) return;

            Bounds predictedPlayerBounds = playerCollider.bounds;
            predictedPlayerBounds.center += (Vector3)(playerTarget.Velocity * Time.fixedDeltaTime);
            if (hurtbox.bounds.Intersects(playerCollider.bounds) || hurtbox.bounds.Intersects(predictedPlayerBounds))
            {
                enemy.TryResolvePlayerContact(playerTarget, playerCollider);
            }
        }

        private Collider2D CreateMovementCollider(Collider2D hurtbox)
        {
            Transform existing = transform.Find("MovementCollider");
            GameObject movementObject = existing != null ? existing.gameObject : new GameObject("MovementCollider");
            movementObject.transform.SetParent(transform, false);
            movementObject.layer = gameObject.layer;

            Collider2D collider = movementObject.GetComponent<Collider2D>();
            if (collider == null)
            {
                collider = hurtbox is CapsuleCollider2D
                    ? movementObject.AddComponent<CapsuleCollider2D>()
                    : movementObject.AddComponent<BoxCollider2D>();
            }

            CopyColliderShape(hurtbox, collider);
            collider.isTrigger = false;
            return collider;
        }

        private static void CopyColliderShape(Collider2D source, Collider2D destination)
        {
            if (source is BoxCollider2D sourceBox && destination is BoxCollider2D destinationBox)
            {
                destinationBox.offset = sourceBox.offset;
                destinationBox.size = sourceBox.size;
            }
            else if (source is CapsuleCollider2D sourceCapsule && destination is CapsuleCollider2D destinationCapsule)
            {
                destinationCapsule.offset = sourceCapsule.offset;
                destinationCapsule.size = sourceCapsule.size;
                destinationCapsule.direction = sourceCapsule.direction;
            }
            else
            {
                destination.transform.localPosition = source.transform.localPosition;
                destination.transform.localScale = source.transform.localScale;
            }
        }

        /// <summary>
        /// Applies a requested velocity, stopping before Border/SolidObstacle.
        /// Returns true when the requested movement was blocked.
        /// </summary>
        public bool TryMove(Vector2 requestedVelocity, out bool blocked)
        {
            blocked = false;
            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            if (movementCollider == null)
            {
                Collider2D hurtbox = GetComponent<Collider2D>();
                if (hurtbox != null)
                {
                    movementCollider = CreateMovementCollider(hurtbox);
                    movementCollider.includeLayers = 0;
                    movementCollider.excludeLayers = ~blockingLayers;
                    IgnorePlayerContacts();
                }
            }

            if (castResults == null || castResults.Length != Mathf.Max(1, castBufferSize))
            {
                castResults = new RaycastHit2D[Mathf.Max(1, castBufferSize)];
            }

            if (body == null || movementCollider == null)
            {
                return false;
            }

            // Layer masks can vary between scenes (the current player prefab uses
            // Default), so explicitly ignore all player child colliders here.
            IgnorePlayerContacts();

            if (requestedVelocity.sqrMagnitude <= 0.000001f)
            {
                SetVelocity(Vector2.zero);
                return false;
            }

            float deltaTime = Time.fixedDeltaTime;
            Vector2 direction = requestedVelocity.normalized;
            float requestedDistance = requestedVelocity.magnitude * deltaTime;
            float allowedDistance = requestedDistance;

            int hitCount = movementCollider.Cast(
                direction,
                blockingFilter,
                castResults,
                requestedDistance + collisionClearance,
                true);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = castResults[i];
                if (hit.collider == null) continue;

                float distance = Mathf.Max(0f, hit.distance - collisionClearance);
                if (distance < allowedDistance)
                {
                    allowedDistance = distance;
                    blocked = true;
                }
            }

            SetVelocity(direction * (allowedDistance / deltaTime));
            return true;
        }

        private void SetVelocity(Vector2 velocity)
        {
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity;
#else
            body.velocity = velocity;
#endif
        }

        private void IgnorePlayerContacts()
        {
            if (movementCollider == null) return;

            KoiMovement player = FindAnyObjectByType<KoiMovement>();
            if (player == null) return;

            Collider2D[] playerColliders = player.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < playerColliders.Length; i++)
            {
                Collider2D playerCollider = playerColliders[i];
                if (playerCollider != null && playerCollider != movementCollider)
                {
                    Physics2D.IgnoreCollision(movementCollider, playerCollider, true);
                }
            }
        }

        private void OnValidate()
        {
            castBufferSize = Mathf.Max(1, castBufferSize);
            collisionClearance = Mathf.Max(0f, collisionClearance);

            if (!Application.isPlaying && blockingLayers.value == 0)
            {
                blockingLayers = LayerMask.GetMask("Border", "SolidObstacle");
            }
        }
    }
}
