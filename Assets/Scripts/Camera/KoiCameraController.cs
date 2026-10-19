using UnityEngine;

namespace KoiGame.Camera
{
    public class KoiCameraController : MonoBehaviour
    {
        [Header("Target Tracking")]
        [Tooltip("Target to follow (assign your KoiPlayer transform here)")]
        [SerializeField] private Transform target;

        [Header("Framing & Offset")]
        [Tooltip("Vertical offset ahead of the player. Placing the player in the lower portion of the screen")]
        [SerializeField] private float verticalOffset = 2.0f;
        [Tooltip("Deadzone height where small vertical movements won't move the camera (lower = snappier, 0 = immediate)")]
        [SerializeField] private float verticalDeadzone = 0.0f;

        [Header("Smoothing (Dampening)")]
        [Tooltip("Smooth time when ascending/jumping (lower = tighter & snappier tracking)")]
        [SerializeField] private float smoothTimeUp = 0.08f;
        [Tooltip("Smooth time when descending/falling (lower = tighter & snappier tracking)")]
        [SerializeField] private float smoothTimeDown = 0.10f;

        [Header("Fall Catch-up Threshold")]
        [Tooltip("Maximum allowed vertical distance camera Y can sit above player position. Prevents player from falling off bottom of screen during fast drops.")]
        [SerializeField] private float maxCameraHeightAbovePlayer = 4.5f;

        [Header("Horizontal Alignment")]
        [SerializeField] private bool followX = false;
        [SerializeField] private float fixedX = 0f;
        [SerializeField] private float smoothTimeX = 0.25f;

        private float velocityY;
        private float velocityX;
        private float currentDesiredY;
        private bool positionLocked;
        private Vector3 lockedPosition;

        private void Start()
        {
            if (target == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null) target = player.transform;
                else
                {
                    var movement = FindAnyObjectByType<Player.KoiMovement>();
                    if (movement != null) target = movement.transform;
                }
            }

            if (target != null)
            {
                currentDesiredY = target.position.y + verticalOffset;
                float initialX = followX ? target.position.x : fixedX;
                transform.position = new Vector3(initialX, currentDesiredY, transform.position.z);
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (positionLocked)
            {
                transform.position = lockedPosition;
                return;
            }

            float targetY = target.position.y + verticalOffset;
            float deltaY = targetY - currentDesiredY;

            // Apply deadzone: only shift desired camera Y when target moves beyond deadzone
            if (Mathf.Abs(deltaY) > verticalDeadzone)
            {
                currentDesiredY = targetY - Mathf.Sign(deltaY) * verticalDeadzone;
            }

            // Asymmetric smooth damp
            float smoothTime = (currentDesiredY > transform.position.y) ? smoothTimeUp : smoothTimeDown;
            float newY = Mathf.SmoothDamp(transform.position.y, currentDesiredY, ref velocityY, smoothTime);

            // Hard clamp: Ensure camera Y never sits higher than target.position.y + maxCameraHeightAbovePlayer
            float maxY = target.position.y + maxCameraHeightAbovePlayer;
            if (newY > maxY)
            {
                newY = maxY;
                currentDesiredY = maxY;
            }

            float newX = transform.position.x;
            if (followX)
            {
                newX = Mathf.SmoothDamp(transform.position.x, target.position.x, ref velocityX, smoothTimeX);
            }
            else
            {
                newX = fixedX;
            }

            transform.position = new Vector3(newX, newY, transform.position.z);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            if (target != null)
            {
                currentDesiredY = target.position.y + verticalOffset;
            }
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            currentDesiredY = target.position.y + verticalOffset;
            velocityY = 0f;
            velocityX = 0f;
            float x = followX ? target.position.x : fixedX;
            transform.position = new Vector3(x, currentDesiredY, transform.position.z);
        }

        public void LockPosition()
        {
            positionLocked = true;
            lockedPosition = transform.position;
            velocityY = 0f;
            velocityX = 0f;
        }

        public void LockPositionAt(Vector3 worldPosition)
        {
            positionLocked = true;
            lockedPosition = new Vector3(worldPosition.x, worldPosition.y, transform.position.z);
            velocityY = 0f;
            velocityX = 0f;
            transform.position = lockedPosition;
        }

        public void UnlockPosition()
        {
            positionLocked = false;
            velocityY = 0f;
            velocityX = 0f;
        }
    }
}
