using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using KoiGame.Core;
using KoiGame.Player.DartStyles;

namespace KoiGame.Player
{
    [System.Serializable]
    public struct LayerBumpSetting
    {
        [Tooltip("Layer mask for custom bump knockback override")]
        public LayerMask layer;
        [Tooltip("Recoil/knockback speed applied when hitting this layer (pushed downward/back)")]
        public float bumpRecoilForce;
    }

    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(KoiHealth))]
    [RequireComponent(typeof(KoiAim2D))]
    public class KoiMovement : MonoBehaviour
    {
        [Header("Steering (Horizontal)")]
        [Tooltip("Responsive horizontal steering speed in units/sec")]
        [SerializeField] private float steerSpeed = 10f;
        [Tooltip("How quickly horizontal velocity catches up to input (higher = snappier)")]
        [SerializeField] private float steerSmoothFactor = 14f;
        [Tooltip("Horizontal steering speed multiplier applied while on ground (crawling)")]
        [SerializeField] private float groundSteerMult = 1f;

        [Header("Dart Impulse")]
        [SerializeField] private DartStyleConfig activeDartStyle;
        private DartStyleConfig startingDartStyle;
        [Tooltip("Initial upward impulse speed when dart is pressed")]
        [SerializeField] private float dartBoostPower = 16f;
        [Tooltip("Minimum upward velocity guaranteed even on ultra-short button taps")]
        [SerializeField] private float minDartSpeed = 8.5f;
        [Tooltip("Upward acceleration while holding dart button")]
        [SerializeField] private float dartHoldForce = 28f;
        [Tooltip("Maximum time you can hold the dart button for extra height (seconds)")]
        [SerializeField] private float maxDartHoldTime = 0.22f;
        [Tooltip("Cutoff multiplier applied to upward velocity if dart is released early")]
        [SerializeField] private float earlyReleaseCutoff = 0.45f;

        [Tooltip("Scalar Dart speed-curve deceleration, calibrated to legacy travel. Not world gravity.")]
        [SerializeField, Min(0f)] private float dartProfileDeceleration = 21f;
        [SerializeField, Min(0.05f)] private float phaseExitTimeout = 0.5f;

        [Header("Leap Impulse")]
        [Tooltip("Initial upward impulse speed when leap is pressed (shorter/less power than dart)")]
        [SerializeField] private float leapBoostPower = 11f;
        [Header("Card upgrades")]
        [SerializeField, Min(0f)] private float fartLaunchExtraPower = 5f;
        [SerializeField, Min(0f)] private float fartLaunchRadius = 2.5f;
        [SerializeField, Min(0f)] private float fartLaunchKnockback = 8f;
        [SerializeField] private AudioClip fartLaunchSfx;
        private bool fartLaunchEnabled;
        private float freeActionTimer;
        [Tooltip("Duration of the leap state in seconds")]
        [SerializeField] private float leapDuration = 0.35f;
        [Tooltip("Cooldown after landing before another leap can be performed")]
        [SerializeField] private float leapCooldown = 0.15f;
        [Tooltip("Time window where leap button presses before landing or cooldown end are buffered (seconds)")]
        [SerializeField] private float leapBufferTime = 0.12f;
        [Tooltip("Amplitude multiplier for visual scale expansion on KoiBody during leap (e.g. 0.4 = 1.4x scale at peak)")]
        [SerializeField] private float leapScaleAmplitude = 0.4f;
        [Tooltip("Horizontal steering speed multiplier applied while leaping (e.g. 0.5 = 50% steer speed)")]
        [SerializeField] private Transform koiBody;
        [SerializeField] private float leapSteerMult = 0.5f;

        [Header("Hurt State Config")]
        [Tooltip("Duration player remains in hurt state (kicked out of waterfall) in seconds")]
        [SerializeField] private float hurtDuration = 1.5f;
        [Tooltip("Duration damage immunity lasts after a hit, independently of the hurt state")]
        [SerializeField] private float hurtInvincibilityDuration = 1.8f;
        [Tooltip("Amplitude multiplier for visual scale expansion on KoiBody during hurt state")]
        [SerializeField] private float hurtScaleAmplitude = 0.4f;
        [Tooltip("Time spent scaling up quickly before scaling down during hurt state (seconds)")]
        [SerializeField] private float hurtScaleUpTime = 0.2f;
        [Tooltip("Upward fling impulse speed applied immediately when entering hurt state")]
        [SerializeField] private float hurtUpwardImpulse = 12f;
        [Tooltip("Horizontal recoil push speed away from hazard when entering hurt state")]
        [SerializeField] private float hurtHorizontalRecoil = 5f;
        [Tooltip("Horizontal steering speed multiplier applied while hurt")]
        [SerializeField] private float hurtSteerMult = 0.6f;

        [Header("Gravity and Falling")]
        [Tooltip("Base gravity acceleration (units/sec^2)")]
        [SerializeField] private float baseGravity = 26f;
        [Tooltip("Gravity multiplier applied when falling down (vy < 0) for heavy, punchy fall")]
        [SerializeField] private float fallGravityMult = 1.85f;
        [Tooltip("Downward terminal velocity (maximum falling speed)")]
        [SerializeField] private float maxFallSpeed = 24f;

        [Header("Ground Check")]
        [Tooltip("Layer mask for ground colliders (e.g. Ground / SolidObstacle)")]
        [SerializeField] private LayerMask groundLayer = ~0;
        [Tooltip("Layer mask for soft phase-through terrain (e.g. Ground) that player passes through while leaping")]
        [SerializeField] private LayerMask phaseThroughLayer;
        [Tooltip("Offset relative to transform position for ground check center")]
        [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.5f);
        [Tooltip("Width and height of the ground check box")]
        [SerializeField] private Vector2 groundCheckSize = new Vector2(0.8f, 0.15f);

        [Header("Ceiling Check & Bump Settings")]
        [Tooltip("Enable collision hit-stop, recoil and bump feedback. Disabled for directional controls testing.")]
        [SerializeField] private bool enableBumping = false;
        [Tooltip("Offset relative to transform position for head/ceiling check center")]
        [SerializeField] private Vector2 ceilingCheckOffset = new Vector2(0f, 0.5f);
        [Tooltip("Width and height of the ceiling check box")]
        [SerializeField] private Vector2 ceilingCheckSize = new Vector2(0.8f, 0.15f);
        [Tooltip("Default downward knockback/recoil speed applied when darting into a ceiling or obstacle")]
        [SerializeField] private float ceilingBumpRecoil = 3f;
        [Tooltip("Brief impact hang time against the block before downward recoil engages (seconds)")]
        [SerializeField] private float bumpHangDuration = 0.11f;
        [Tooltip("AudioClip to play when bumping into a ceiling or block")]
        [SerializeField] private AudioClip bumpSfx;
        [Tooltip("Pitch for bump SFX")]
        [Range(0.1f, 3f)]
        [SerializeField] private float bumpSfxPitch = 1.0f;
        [Tooltip("Volume for bump SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float bumpSfxVolume = 1.0f;
        [Tooltip("Per-layer custom bump knockback recoil forces")]
        [SerializeField] private LayerBumpSetting[] layerBumpSettings;

        [Header("World & Border Boundaries")]
        [Tooltip("Layer mask for solid layers that the Koi CANNOT pass through during leap/hurt (e.g. Border, SolidObstacle)")]
        [SerializeField] private LayerMask solidLayers = 0;
        [Tooltip("Enforce left and right border boundaries so player cannot cross outside screen/walls")]
        [SerializeField] private bool clampHorizontalPosition = true;
        [Tooltip("Minimum allowed X position (left border)")]
        [SerializeField] private float minX = -8.5f;
        [Tooltip("Maximum allowed X position (right border)")]
        [SerializeField] private float maxX = 8.5f;
        [Tooltip("Automatically calculate minX and maxX from Main Camera orthographic bounds on Start")]
        [SerializeField] private bool autoCalculateFromCamera = true;
        [Tooltip("Margin padding inward from camera view edge")]
        [SerializeField] private float screenEdgePadding = 0.5f;

        private float defaultMinX;
        private float defaultMaxX;
        private bool defaultBoundsCaptured;

        [Header("Dart Cooldown")]
        [Tooltip("Brief cooldown between darts")]
        [SerializeField] private float dartCooldown = 0.12f;

        [Header("Precision Mechanics")]
        [Tooltip("Time window after leaving a ledge where player can still jump/dart (seconds)")]
        [SerializeField] private float coyoteTime = 0.10f;
        [Tooltip("Time window where button presses before landing or cooldown end are buffered (seconds)")]
        [SerializeField] private float dartBufferTime = 0.12f;

        [Header("Audio & SFX Config")]
        [Tooltip("AudioClip to play when darting")]
        [SerializeField] private AudioClip dartSfx;
        [Tooltip("AudioClip to play when leaping")]
        [SerializeField] private AudioClip leapSfx;
        [Tooltip("AudioClip to play when stomping an enemy / bouncing")]
        [SerializeField] private AudioClip stompSfx;
        [Tooltip("AudioClip to play when taking damage / hurt")]
        [SerializeField] private AudioClip hurtSfx;
        [Tooltip("Pitch / playback speed for Dart SFX (1.0 = normal)")]
        [Range(0.1f, 3f)]
        [SerializeField] private float dartSfxPitch = 1.0f;
        [Tooltip("Volume for Dart SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float dartSfxVolume = 1.0f;
        [Tooltip("Pitch / playback speed for Leap SFX (1.0 = normal)")]
        [Range(0.1f, 3f)]
        [SerializeField] private float leapSfxPitch = 1.0f;
        [Tooltip("Volume for Leap SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float leapSfxVolume = 1.0f;
        [Tooltip("Pitch / playback speed for Stomp SFX (1.0 = normal)")]
        [Range(0.1f, 3f)]
        [SerializeField] private float stompSfxPitch = 1.0f;
        [Tooltip("Volume for Stomp SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float stompSfxVolume = 1.0f;
        [Tooltip("Pitch / playback speed for Hurt SFX (1.0 = normal)")]
        [Range(0.1f, 3f)]
        [SerializeField] private float hurtSfxPitch = 1.0f;
        [Tooltip("Volume for Hurt SFX (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float hurtSfxVolume = 1.0f;
        [Tooltip("Random pitch variation per trigger (e.g. 0.05 = +/- 5% variance)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float sfxPitchVariance = 0.05f;
        [Tooltip("AudioSource component for playing SFX (auto-fetched if null)")]
        [SerializeField] private AudioSource audioSource;

        private Rigidbody2D rb;
        private KoiStamina stamina;
        private Collider2D playerCollider;
        private bool playerColliderEnabledOnAwake = true;
        private Vector2 velocity;
        private float dartHoldTimer;
        private float dartCooldownTimer;
        private float leapTimer;
        private float leapCooldownTimer;
        private float coyoteTimeCounter;
        private float dartBufferCounter;
        private float leapBufferCounter;
        private bool isDarting;
        private bool isLeaping;
        private bool isHurt;
        private bool isStunned;
        private float hurtTimer;
        private bool isGrounded;
        private bool wasGrounded;
        private Vector3 baseKoiBodyScale = Vector3.one;

        // Ceiling bump state
        private bool isBumping;
        private float bumpTimer;
        private float pendingRecoil;

        // Input cache for FixedUpdate
        private float inputX;
        private bool dartHeld;
        private bool dartReleased;
        private bool dartStartedThisFixedUpdate;
        private KoiAim2D aim;
        private Vector2 actionDirection = Vector2.up;
        private float actionSpeed;
        private Vector2 actionPhysicsVelocity;
        private bool isPhaseRecovery;
        private bool isLeapContactGrace;
        private float phaseRecoveryTimer;
        private Vector2 lastSafePosition;
        private bool hasSafePosition;
        private bool dartEndsNextStep;
        private float dartWindupTimer;
        private bool isDartWindup;
        private float dartLaunchStunTimer;
        private Vector2 bumpDirection = Vector2.down;
        private bool pendingActionImpact;
        private bool transitionSuspended;
        private bool deathSequenceActive;
        private DamageInfo lastDamageInfo;
        private bool damageSkippedForHyperArmor;
        private bool requireActionRelease;
        private bool restoreSimulationState = true;
        private Vector2 pendingImpactNormal;
        private int pendingImpactLayer;
        private readonly RaycastHit2D[] actionHits = new RaycastHit2D[32];
        private readonly Collider2D[] actionOverlaps = new Collider2D[32];

        private float facingDir = 1f; // 1 = Right, -1 = Left (retains last moving direction)

        public Vector2 Velocity => velocity;
        public float FacingDir => facingDir;
        public bool IsFacingLeft => facingDir < 0f;
        public bool IsDarting => isDarting;
        public bool IsDartWindup => isDartWindup;
        public float DartWindupProgress
        {
            get
            {
                float duration = activeDartStyle != null && activeDartStyle.Rule != null
                    ? activeDartStyle.Rule.WindupDuration
                    : 0f;
                return duration > 0f ? Mathf.Clamp01(1f - dartWindupTimer / duration) : 0f;
            }
        }
        public DartStyleConfig ActiveDartStyle => activeDartStyle;
        public bool IsLeaping => isLeaping;
        public bool IsHurt => isHurt;
        public bool IsStunned => isStunned;
        public bool IsGrounded => isGrounded;
        public bool IsFalling => !isGrounded && velocity.y < 0;
        public bool IsCoyoteValid => coyoteTimeCounter > 0f;
        public bool IsBumping => isBumping;
        public bool IsPhasing => isLeaping || isPhaseRecovery;
        /// <summary>True after an upward Leap ends, until the Koi reaches the apex of its arc.</summary>
        public bool IsLeapContactGrace => isLeapContactGrace;
        public Vector2 ActionDirection => actionDirection;
        public bool CanWalk => isGrounded && !isDarting && !isLeaping && !isPhaseRecovery && !isHurt && !isStunned && !isBumping && !transitionSuspended && !deathSequenceActive;
        public bool IsTransitionSuspended => transitionSuspended;
        public float HurtInvincibilityDuration => hurtInvincibilityDuration;
        public bool FreeActionsActive => freeActionTimer > 0f;

        // --- ACTION & STATE SIGNALS ---
        public event Action OnLanded;
        public event Action OnDartStarted;
        public event Action OnDartExplosion;
        public event Action OnLeapStarted;
        public event Action OnHurtStarted;
        public event Action OnStomped;
        public event Action OnAttackHit;
        public event Action<Vector2, bool> OnConfirmedAttackHit;
        public event Action OnCeilingBumped;

        private void Reset()
        {
            int groundMask = LayerMask.GetMask("Ground", "SolidObstacle", "Obstacle");
            if (groundMask != 0)
            {
                groundLayer = groundMask;
            }
            int solidMask = LayerMask.GetMask("Border", "SolidObstacle", "Obstacle");
            if (solidMask != 0)
            {
                solidLayers = solidMask;
            }
        }

        private void OnValidate()
        {
            int borderMask = LayerMask.GetMask("Border");
            if (borderMask != 0)
            {
                solidLayers |= borderMask;
            }

            int solidObstacleMask = LayerMask.GetMask("SolidObstacle", "Obstacle");
            if (solidObstacleMask != 0)
            {
                groundLayer |= solidObstacleMask;
                solidLayers |= solidObstacleMask;
            }
        }

        private KoiHealth health;

        private void OnEnable()
        {
            if (health == null) health = GetComponent<KoiHealth>();
            if (health != null)
            {
                health.OnDamageTaken += HandleDamageTaken;
                health.OnDeath += HandleDeath;
            }

            if (stamina == null) stamina = GetComponent<KoiStamina>();
            if (stamina != null)
                stamina.OnEmptyFallRecovered += HandleEmptyFallRecovered;
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDamageTaken -= HandleDamageTaken;
                health.OnDeath -= HandleDeath;
            }
            if (stamina != null)
                stamina.OnEmptyFallRecovered -= HandleEmptyFallRecovered;
        }

        private void HandleEmptyFallRecovered()
        {
            if (stamina != null)
                PlaySfx(stamina.RecoverySfx, stamina.RecoverySfxPitch, stamina.RecoverySfxVolume);
        }

        private void HandleDamageTaken(DamageInfo info)
        {
            lastDamageInfo = info;
            if (isDartWindup && activeDartStyle != null && activeDartStyle.Rule != null && activeDartStyle.Rule.HasHyperArmorDuringWindup)
            {
                damageSkippedForHyperArmor = true;
                return;
            }
            damageSkippedForHyperArmor = false;
            ExecuteHurt(info);
        }

        private void HandleDeath()
        {
            if (damageSkippedForHyperArmor)
                ExecuteHurt(lastDamageInfo);

            deathSequenceActive = true;
            isDartWindup = false;
            dartWindupTimer = 0f;
            dartBufferCounter = 0f;
            leapBufferCounter = 0f;
            dartHeld = false;
            dartReleased = false;
            inputX = 0f;
            velocity.x = 0f;
            if (playerCollider != null)
                playerCollider.enabled = false;
        }

        private void ExecuteHurt(DamageInfo info)
        {
            pendingActionImpact = false;
            dartEndsNextStep = false;
            isDarting = false;
            isDartWindup = false;
            dartWindupTimer = 0f;
            dartLaunchStunTimer = 0f;
            if (IsPhasing)
            {
                EndLeap();
            }

            isHurt = true;
            isStunned = false;
            hurtTimer = hurtDuration;

            if (playerCollider != null)
            {
                playerCollider.isTrigger = false;
                playerCollider.excludeLayers = 0; // Standard collision so player physically lands on ground
            }

            // Apply upward fling impulse
            velocity.y = hurtUpwardImpulse;

            // Apply horizontal recoil away from damage source
            float pushDirX = 0f;
            if (info.HitDirection.x != 0f)
            {
                pushDirX = Mathf.Sign(info.HitDirection.x);
            }
            else
            {
                pushDirX = -facingDir;
            }
            velocity.x = pushDirX * hurtHorizontalRecoil;

            PlaySfx(hurtSfx, hurtSfxPitch, hurtSfxVolume);
            OnHurtStarted?.Invoke();
        }

        private void EndHurt()
        {
            isHurt = false;
            isStunned = false;
            isBumping = false;
            hurtTimer = 0f;
            if (koiBody != null && !isLeaping)
            {
                koiBody.localScale = baseKoiBodyScale;
            }
            if (playerCollider != null && !isLeaping)
            {
                playerCollider.isTrigger = false;
                playerCollider.excludeLayers = 0; // Restore standard collision
            }
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            aim = GetComponent<KoiAim2D>();
            stamina = GetComponent<KoiStamina>();
            startingDartStyle = activeDartStyle;
            playerCollider = GetComponent<Collider2D>();
            playerColliderEnabledOnAwake = playerCollider == null || playerCollider.enabled;
            health = GetComponent<KoiHealth>();
            if (stamina != null && activeDartStyle != null)
                stamina.InitializeCapacity(activeDartStyle.EffectiveCapacity);
            lastSafePosition = rb.position;

            int solidObstacleMask = LayerMask.GetMask("SolidObstacle", "Obstacle");
            int groundDefaultMask = LayerMask.GetMask("Ground");
            int borderMask = LayerMask.GetMask("Border");

            if (groundLayer.value == ~0 || groundLayer.value == 0)
            {
                groundLayer = groundDefaultMask | solidObstacleMask;
            }
            else
            {
                groundLayer |= (solidObstacleMask | groundDefaultMask);
            }

            if (solidLayers.value == 0)
            {
                solidLayers = borderMask | solidObstacleMask;
            }
            else
            {
                solidLayers |= (borderMask | solidObstacleMask);
            }

            // Auto-locate KoiBody child transform if unassigned
            if (koiBody == null)
            {
                Transform bodyChild = transform.Find("KoiBody");
                if (bodyChild != null) koiBody = bodyChild;
                else koiBody = transform;
            }

            if (koiBody != null)
            {
                baseKoiBodyScale = koiBody.localScale;
                if (baseKoiBodyScale == Vector3.one || baseKoiBodyScale == Vector3.zero)
                {
                    baseKoiBodyScale = new Vector3(7f, 7f, 7f);
                }
                koiBody.localScale = baseKoiBodyScale;
                if (koiBody.GetComponent<KoiSpriteAnimator>() == null)
                {
                    koiBody.gameObject.AddComponent<KoiSpriteAnimator>();
                }
            }

            // Disable Unity's automatic gravity and let this script manage custom Downwell curves
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            // Create and assign zero-friction physics material to stop wall-sliding friction from slowing down falls against borders
            PhysicsMaterial2D noFrictionMat = new PhysicsMaterial2D("NoFriction")
            {
                friction = 0f,
                bounciness = 0f
            };
            rb.sharedMaterial = noFrictionMat;
            if (playerCollider != null)
            {
                playerCollider.sharedMaterial = noFrictionMat;
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                }
            }



            // Exclude Enemy layer from groundLayer checks
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer != -1)
            {
                groundLayer &= ~(1 << enemyLayer);
            }
        }

        public bool ApplyDartStyle(DartStyleConfig style)
        {
            if (style == null || deathSequenceActive) return false;
            activeDartStyle = style;
            stamina?.SetStyleCapacity(style.EffectiveCapacity);
            return true;
        }

        public void ResetRunDartUpgrades()
        {
            activeDartStyle = startingDartStyle;
            stamina?.ResetRunCapacityBonus();
        }

        private void Start()
        {
            if (clampHorizontalPosition && autoCalculateFromCamera && global::UnityEngine.Camera.main != null)
            {
                var mainCam = global::UnityEngine.Camera.main;
                if (mainCam.orthographic)
                {
                    float halfWidth = mainCam.orthographicSize * mainCam.aspect;
                    float camX = mainCam.transform.position.x;
                    minX = camX - halfWidth + screenEdgePadding;
                    maxX = camX + halfWidth - screenEdgePadding;
                }
            }

            defaultMinX = minX;
            defaultMaxX = maxX;
            defaultBoundsCaptured = true;
        }

        public void SetHorizontalBoundsForCameraCenter(float centerX, global::UnityEngine.Camera targetCamera = null)
        {
            if (!clampHorizontalPosition) return;
            var boundsCamera = targetCamera != null ? targetCamera : global::UnityEngine.Camera.main;
            if (boundsCamera == null || !boundsCamera.orthographic) return;
            float halfWidth = boundsCamera.orthographicSize * boundsCamera.aspect;
            minX = centerX - halfWidth + screenEdgePadding;
            maxX = centerX + halfWidth - screenEdgePadding;
        }

        public void RestoreDefaultHorizontalBounds()
        {
            if (!defaultBoundsCaptured) return;
            minX = defaultMinX;
            maxX = defaultMaxX;
        }

        private void Update()
        {
            if (freeActionTimer > 0f) freeActionTimer = Mathf.Max(0f, freeActionTimer - Time.deltaTime);
            if (transitionSuspended || deathSequenceActive)
            {
                inputX = 0f;
                dartHeld = false;
                dartReleased = false;
                dartBufferCounter = 0f;
                leapBufferCounter = 0f;
                return;
            }

            // Read controls using the modern Input System (Keyboard, Gamepad, Mouse)
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var mouse = Mouse.current;

            bool anyActionHeld = (keyboard != null && (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed || keyboard.spaceKey.isPressed))
                || (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
                || (gamepad != null && (gamepad.dpad.up.isPressed || gamepad.buttonSouth.isPressed || gamepad.rightShoulder.isPressed || gamepad.buttonWest.isPressed));
            if (requireActionRelease)
            {
                if (anyActionHeld) return;
                requireActionRelease = false;
            }

            // 1. Horizontal Steer
            inputX = 0f;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed) inputX -= 1f;
                if (keyboard.dKey.isPressed) inputX += 1f;
            }

            // Update retained universal facing direction whenever input or horizontal velocity is present (locked only during airborne hurt recoil or stun)
            bool isLockedDirection = (!isGrounded && isHurt) || isStunned;
            if (!isLockedDirection)
            {
                if (CanWalk && inputX > 0.05f)
                {
                    facingDir = 1f;
                }
                else if (CanWalk && inputX < -0.05f)
                {
                    facingDir = -1f;
                }
                else if (velocity.x > 0.1f)
                {
                    facingDir = 1f;
                }
                else if (velocity.x < -0.1f)
                {
                    facingDir = -1f;
                }
            }

            // 2. Dart Input (W / DPad Up / Gamepad A / Left Click)
            bool dartPressed = (keyboard != null && (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
                || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                || (gamepad != null && (gamepad.dpad.up.wasPressedThisFrame || gamepad.buttonSouth.wasPressedThisFrame));

            if (dartPressed)
            {
                dartBufferCounter = dartBufferTime;
            }
            else if (dartBufferCounter > 0)
            {
                dartBufferCounter -= Time.deltaTime;
            }

            dartHeld = (keyboard != null && (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed))
                || (mouse != null && mouse.leftButton.isPressed)
                || (gamepad != null && (gamepad.dpad.up.isPressed || gamepad.buttonSouth.isPressed));

            if ((keyboard != null && (keyboard.wKey.wasReleasedThisFrame || keyboard.upArrowKey.wasReleasedThisFrame))
                || (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                || (gamepad != null && (gamepad.dpad.up.wasReleasedThisFrame || gamepad.buttonSouth.wasReleasedThisFrame)))
            {
                dartReleased = true;
            }

            // 3. Leap Input (Spacebar / Right Bumper (RB) / Right Click)
            bool leapPressed = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                || (mouse != null && mouse.rightButton.wasPressedThisFrame)
                || (gamepad != null && (gamepad.rightShoulder.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame));

            if (leapPressed)
            {
                leapBufferCounter = leapBufferTime;
            }
            else if (leapBufferCounter > 0)
            {
                leapBufferCounter -= Time.deltaTime;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (transitionSuspended)
            {
                velocity = Vector2.zero;
                actionPhysicsVelocity = Vector2.zero;
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }
            dartStartedThisFixedUpdate = false;
            if (dartEndsNextStep)
            {
                dartEndsNextStep = false;
                isDarting = false;
            }

            if (isDartWindup)
            {
                isGrounded = false;
                wasGrounded = false;
                dartWindupTimer -= dt;
                actionDirection = aim != null ? aim.AimDirection : actionDirection;
                if (Mathf.Abs(actionDirection.x) > 0.01f) facingDir = Mathf.Sign(actionDirection.x);
                velocity = Vector2.zero;
                if (dartWindupTimer > 0f)
                {
                    rb.linearVelocity = Vector2.zero;
                    return;
                }
                LaunchDart();
            }

            if (pendingActionImpact)
            {
                pendingActionImpact = false;
                BeginDirectionalBump(pendingImpactNormal, pendingImpactLayer);
            }
            UpdatePhaseRecovery(dt);
            if (!IsPhasing && !OverlapsTerrain(groundLayer | solidLayers))
            {
                lastSafePosition = rb.position;
                hasSafePosition = true;
            }

            // --- 0. GROUND DETECTION, COYOTE TIME & LEAP LANDING RESET ---
            Vector2 groundCheckPos = (Vector2)transform.position + groundCheckOffset;
            
            // Suppress ground check when actively leaping or hurt fling upwards
            if (deathSequenceActive || isDarting || IsPhasing || (isHurt && velocity.y > 0.05f))
            {
                isGrounded = false;
            }
            else
            {
                isGrounded = Physics2D.OverlapBox(groundCheckPos, groundCheckSize, 0f, groundLayer) != null;
            }

            bool justLanded = isGrounded && !wasGrounded;
            if (justLanded)
            {
                // Leap cooldown is reset after landing and then waits for leapCooldown
                leapCooldownTimer = leapCooldown;
                if (isLeaping)
                {
                    EndLeap();
                }
                if (isHurt)
                {
                    EndHurt(); // Immediately reset hurt state upon landing on ground
                }
                OnLanded?.Invoke();
            }
            wasGrounded = isGrounded;

            // --- CEILING DETECTION (Mario head-bump logic & layer-specific recoil) ---
            if (isBumping)
            {
                bumpTimer -= dt;
                velocity = Vector2.zero; // Brief hit-stop before directional recoil
                if (bumpTimer <= 0f)
                {
                    isBumping = false;
                    velocity = bumpDirection * pendingRecoil;
                }
            }
            else if (!deathSequenceActive && enableBumping && velocity.y > 0f && !isDarting && !IsPhasing && !isHurt)
            {
                Vector2 ceilingCheckPos = (Vector2)transform.position + ceilingCheckOffset;
                Collider2D hitCol = Physics2D.OverlapBox(ceilingCheckPos, ceilingCheckSize, 0f, groundLayer);
                if (hitCol != null)
                {
                    float recoil = ceilingBumpRecoil;
                    if (layerBumpSettings != null)
                    {
                        foreach (var setting in layerBumpSettings)
                        {
                            if (((1 << hitCol.gameObject.layer) & setting.layer.value) != 0)
                            {
                                recoil = setting.bumpRecoilForce;
                                break;
                            }
                        }
                    }

                    // Cancel upward momentum, absorb impact during brief hit-stop hang
                    isDarting = false;
                    dartHoldTimer = 0f;
                    pendingRecoil = recoil;
                    bumpDirection = Vector2.down;

                    if (bumpHangDuration > 0f)
                    {
                        isBumping = true;
                        bumpTimer = bumpHangDuration;
                        velocity.y = 0f;
                    }
                    else
                    {
                        velocity.y = -recoil;
                    }

                    if (bumpSfx != null)
                    {
                        PlaySfx(bumpSfx, bumpSfxPitch, bumpSfxVolume);
                    }
                    OnCeilingBumped?.Invoke();
                }
            }

            if (isGrounded)
            {
                coyoteTimeCounter = coyoteTime;
            }
            else if (coyoteTimeCounter > 0)
            {
                coyoteTimeCounter -= dt;
            }

            if (dartCooldownTimer > 0)
            {
                dartCooldownTimer -= dt;
            }

            if (dartLaunchStunTimer <= 0f) isStunned = false;
            if (leapCooldownTimer > 0)
            {
                leapCooldownTimer -= dt;
            }

            // --- 1. BUFFERED DART & LEAP TRIGGER ---
            bool actionLockedByDartStun = dartLaunchStunTimer > 0f;
            if (actionLockedByDartStun)
            {
                dartLaunchStunTimer = Mathf.Max(0f, dartLaunchStunTimer - dt);
                isStunned = dartLaunchStunTimer > 0f;
                dartBufferCounter = 0f;
                leapBufferCounter = 0f;
            }

            if (!deathSequenceActive && !actionLockedByDartStun && !isDartWindup && dartBufferCounter > 0 && dartCooldownTimer <= 0 && !IsPhasing && !isHurt)
            {
                if (stamina == null || stamina.CanDart)
                {
                    ExecuteDart();
                    dartBufferCounter = 0f; // Consume buffer
                }
            }
            else if (!deathSequenceActive && !actionLockedByDartStun && leapBufferCounter > 0 && leapCooldownTimer <= 0 && !IsPhasing && !isHurt)
            {
                if (stamina == null || stamina.CanLeap)
                {
                    ExecuteLeap();
                    leapBufferCounter = 0f; // Consume buffer
                }
            }

            // --- 2. DART SUSTAINED HOLD BOOST OR EARLY RELEASE ---
            // Keep a newly started Dart active for at least this physics step.
            // A quick tap can otherwise set dartReleased before this block runs,
            // clearing IsDarting before enemy trigger callbacks are evaluated.
            if (isDarting && !dartStartedThisFixedUpdate)
            {
                bool allowsHold = activeDartStyle == null || activeDartStyle.Rule == null || activeDartStyle.Rule.AllowsHold;
                bool automaticHold = activeDartStyle != null && activeDartStyle.Rule != null && activeDartStyle.Rule.UsesAutomaticHoldProfile;
                bool sustainDart = allowsHold ? dartHeld : automaticHold;
                if (sustainDart && dartHoldTimer > 0 && actionSpeed > 0)
                {
                    dartHoldTimer -= dt;
                    actionSpeed = Mathf.Max(0f, actionSpeed + (dartHoldForce - dartProfileDeceleration) * dt);
                    velocity = actionDirection * actionSpeed;
                }
                else
                {
                    // Released early while still moving up -> apply one-time cutoff down to minDartSpeed
                    if (allowsHold && dartReleased && actionSpeed > minDartSpeed)
                    {
                        actionSpeed = Mathf.Max(minDartSpeed, actionSpeed * earlyReleaseCutoff);
                    }
                    // Keep the final travel step attack-active through physics
                    // callbacks. The calibrated scalar gives the same vertical
                    // exit speed as the legacy post-release step without gravity.
                    actionSpeed = Mathf.Max(0f, actionSpeed - dartProfileDeceleration * dt);
                    velocity = actionDirection * actionSpeed;
                    dartEndsNextStep = allowsHold || actionSpeed <= 0f;
                    dartHoldTimer = 0f;
                }
            }

            // --- 3. LEAP SUSTAINED STATE & VISUAL SINE WAVE ---
            if (isLeaping)
            {
                velocity = actionDirection * actionSpeed;
                if (leapTimer > 0f)
                {
                    leapTimer -= dt;
                    float progress = Mathf.Clamp01(1f - (leapTimer / leapDuration));
                    float sineFactor = Mathf.Sin(progress * Mathf.PI);

                    if (koiBody != null)
                    {
                        koiBody.localScale = baseKoiBodyScale * (1f + leapScaleAmplitude * sineFactor);
                    }
                }
                else
                {
                    if (IsOverlappingPhaseThroughTerrain())
                    {
                        isLeaping = false;
                        isPhaseRecovery = true;
                        phaseRecoveryTimer = phaseExitTimeout;
                    }
                    else
                    {
                        EndLeap(true);
                    }
                }
            }

            // --- 3.5 HURT SUSTAINED STATE & VISUAL ASYMMETRICAL SCALE ---
            if (isHurt)
            {
                // If player is on ground while hurt, immediately reset to normal state (no stun, preserves invincibility)
                if (isGrounded && velocity.y <= 0.05f)
                {
                    EndHurt();
                }
                else if (hurtTimer > 0f)
                {
                    hurtTimer -= dt;
                    float elapsedTime = hurtDuration - hurtTimer;
                    float sineFactor;
                    if (elapsedTime <= hurtScaleUpTime && hurtScaleUpTime > 0f)
                    {
                        float scaleUpProgress = Mathf.Clamp01(elapsedTime / hurtScaleUpTime);
                        sineFactor = Mathf.Sin(scaleUpProgress * (Mathf.PI * 0.5f));
                    }
                    else
                    {
                        float scaleDownDuration = hurtDuration - hurtScaleUpTime;
                        float scaleDownProgress = scaleDownDuration > 0f ? Mathf.Clamp01((elapsedTime - hurtScaleUpTime) / scaleDownDuration) : 1f;
                        sineFactor = Mathf.Cos(scaleDownProgress * (Mathf.PI * 0.5f));
                    }

                    if (koiBody != null)
                    {
                        koiBody.localScale = baseKoiBodyScale * (1f + hurtScaleAmplitude * sineFactor);
                    }
                }
                else
                {
                    EndHurt();
                }
            }

            // Always clear release flag at the end of physics frame
            dartReleased = false;

            // --- 4. GROUND & GRAVITY LOGIC ---
            if (isGrounded && velocity.y <= 0f)
            {
                // Reset downward velocity while resting on ground to stop jitter/snappiness
                velocity.y = 0f;
            }
            else if (!isDarting && !isLeaping && !isBumping)
            {
                // Apply asymmetrical gravity while in mid-air
                float currentGravity = baseGravity;
                if (velocity.y < 0)
                {
                    currentGravity *= fallGravityMult;
                }

                velocity.y -= currentGravity * dt;
                // Clamp falling speed
                if (velocity.y < -maxFallSpeed)
                {
                    velocity.y = -maxFallSpeed;
                }
            }

            // Keep enemy contact harmless while retained upward Leap momentum carries
            // the Koi through an enemy. Normal stomp/damage resolution resumes at the apex.
            if (isLeapContactGrace && velocity.y <= 0f)
            {
                isLeapContactGrace = false;
            }

            // --- 5. RESPONSIVE HORIZONTAL STEERING ---
            if (isDartWindup)
            {
                velocity = Vector2.zero;
                actionPhysicsVelocity = Vector2.zero;
            }

            if (isDarting || isLeaping)
            {
                // The locked action owns the complete velocity vector.
            }
            else if (isStunned)
            {
                // Stunned on ground: cannot steer or move horizontally
                velocity.x = 0f;
            }
            else
            {
                float targetVx = CanWalk ? inputX * steerSpeed * groundSteerMult : 0f;
                velocity.x = Mathf.Lerp(velocity.x, targetVx, dt * steerSmoothFactor);
            }

            // --- 6. OPTIONAL SCRIPT BORDER CLAMPING ---
            if (clampHorizontalPosition)
            {
                Vector3 currentPos = transform.position;
                float clampedX = Mathf.Clamp(currentPos.x, minX, maxX);
                if (clampedX != currentPos.x)
                {
                    rb.position = new Vector2(clampedX, currentPos.y);
                    if ((clampedX <= minX && velocity.x < 0f) || (clampedX >= maxX && velocity.x > 0f))
                    {
                        velocity.x = 0f;
                    }
                }
            }

            if (isDarting || isLeaping)
            {
                isGrounded = false;
                wasGrounded = false;
                ResolveActionTravel(dt);
            }

            // --- 7. PHYSICS INTEGRATION ---
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = (isDarting || isLeaping) ? actionPhysicsVelocity : velocity;
#else
            rb.velocity = (isDarting || isLeaping) ? actionPhysicsVelocity : velocity;
#endif
        }

        private void ExecuteDart()
        {
            if (isLeaping || isHurt) return; // Cannot dart while in leaping or hurt state

            var rule = activeDartStyle != null ? activeDartStyle.Rule : null;
            if (rule != null && rule.RequiresWindup)
            {
                if (!FreeActionsActive && stamina != null && !stamina.TryConsumeDart()) return;
                isDartWindup = true;
                dartWindupTimer = rule.WindupDuration;
                dartCooldownTimer = dartCooldown;
                isGrounded = false;
                wasGrounded = false;
                velocity = Vector2.zero;
                return;
            }

            if (!FreeActionsActive && stamina != null && !stamina.TryConsumeDart()) return;

            LaunchDart();
        }

        private void LaunchDart()
        {
            isDartWindup = false;
            EndLeap();
            dartEndsNextStep = false;
            isBumping = false;

            actionDirection = aim != null ? aim.AimDirection : Vector2.up;
            var rule = activeDartStyle != null ? activeDartStyle.Rule : null;
            float launchPower = rule != null ? rule.GetLaunchPower(dartBoostPower) : dartBoostPower;
            actionSpeed = Mathf.Max(0f, launchPower - dartProfileDeceleration * Time.fixedDeltaTime);
            velocity = actionDirection * actionSpeed;
            isDarting = true;
            dartStartedThisFixedUpdate = true;
            dartHoldTimer = rule == null || rule.AllowsHold || rule.UsesAutomaticHoldProfile ? maxDartHoldTime : 0f;
            dartCooldownTimer = dartCooldown;

            rule?.OnDartStarted(this, rb.position);

            PlaySfx(dartSfx, dartSfxPitch, dartSfxVolume);
            OnDartStarted?.Invoke();
        }

        private void ExecuteLeap(bool requireCharge = true)
        {
            if (isHurt) return; // Cannot leap while in hurt state

            bool fartLaunch = requireCharge && fartLaunchEnabled && stamina != null && stamina.CurrentCharges == 1;

            if (requireCharge && !FreeActionsActive && stamina != null && !stamina.TryConsumeLeap())
            {
                return; // Insufficient stamina to leap
            }

            isDarting = false;
            isBumping = false;
            dartEndsNextStep = false;
            isLeapContactGrace = false;
            if (!OverlapsTerrain(groundLayer | solidLayers))
            {
                lastSafePosition = rb.position;
                hasSafePosition = true;
            }
            actionDirection = aim != null ? aim.AimDirection : Vector2.up;
            actionSpeed = leapBoostPower + (fartLaunch ? fartLaunchExtraPower : 0f);
            velocity = actionDirection * actionSpeed;
            isLeaping = true;
            leapTimer = leapDuration;

            if (playerCollider != null)
            {
                playerCollider.enabled = playerColliderEnabledOnAwake;
                playerCollider.isTrigger = false;
                if (solidLayers.value != 0)
                {
                    // Exclude all layers EXCEPT solidLayers while leaping (passes through everything except solidLayers like Border & Obstacle)
                    playerCollider.excludeLayers = ~solidLayers;
                }
                else
                {
                    playerCollider.excludeLayers = ~0; // Exclude all layers if no solid layers configured
                }
            }

            PlaySfx(leapSfx, leapSfxPitch, leapSfxVolume);
            OnLeapStarted?.Invoke();
            if (fartLaunch)
            {
                ResolveCardAreaEffect(rb.position, fartLaunchRadius, 0, fartLaunchKnockback);
                KoiGame.Player.DartStyles.DartExplosionVisual.Spawn(rb.position, fartLaunchRadius);
                if (fartLaunchSfx != null) PlaySfx(fartLaunchSfx, 1f, 1f);
            }
        }

        /// <summary>Starts the exit Leap without spending a stamina charge.</summary>
        public void TriggerSubroomExitLeap()
        {
            if (isHurt || deathSequenceActive) return;
            if (transitionSuspended) SetTransitionSuspended(false);
            ExecuteLeap(false);
        }

        public void ConfigureFartLaunch(bool enabled, float extraPower, float radius, float knockback, AudioClip sfx)
        {
            fartLaunchEnabled = enabled;
            fartLaunchExtraPower = Mathf.Max(0f, extraPower);
            fartLaunchRadius = Mathf.Max(0f, radius);
            fartLaunchKnockback = Mathf.Max(0f, knockback);
            fartLaunchSfx = sfx;
        }

        public void SetFreeActionsDuration(float duration) => freeActionTimer = Mathf.Max(freeActionTimer, duration);

        public void ClearRunCardEffects()
        {
            fartLaunchEnabled = false;
            freeActionTimer = 0f;
        }

        private static void ResolveCardAreaEffect(Vector2 center, float radius, int damage, float knockback)
        {
            var affected = new System.Collections.Generic.HashSet<KoiGame.Predators.EnemyBase>();
            foreach (var collider in Physics2D.OverlapCircleAll(center, radius))
            {
                var enemy = collider != null ? collider.GetComponentInParent<KoiGame.Predators.EnemyBase>() : null;
                if (enemy == null || enemy.IsDeadForMovementCheck || !affected.Add(enemy)) continue;
                if (damage > 0) enemy.ApplyCardDamage(damage, null);
                enemy.ApplyCardKnockback(center, knockback);
            }
        }

        private void ResolveActionTravel(float dt)
        {
            actionPhysicsVelocity = velocity;
            if (playerCollider == null || velocity.sqrMagnitude < 0.000001f) return;
            Vector2 direction = velocity.normalized;
            float distance = velocity.magnitude * dt;
            float allowed = distance;
            Vector2 hitNormal = Vector2.zero;
            int hitLayer = 0;
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(isLeaping ? solidLayers : (solidLayers | groundLayer));
            filter.useTriggers = false;
            int count = playerCollider.Cast(direction, filter, actionHits, distance + 0.01f, true);
            for (int i = 0; i < count; i++)
            {
                var hit = actionHits[i];
                if (hit.collider == null || Vector2.Dot(direction, hit.normal) >= -0.001f) continue;
                float available = Mathf.Max(0f, hit.distance - 0.01f);
                if (available < allowed)
                {
                    allowed = available;
                    hitNormal = hit.normal;
                    hitLayer = hit.collider.gameObject.layer;
                }
            }
            if (clampHorizontalPosition && Mathf.Abs(direction.x) > 0.0001f)
            {
                // Apply script bounds to this step's actual motion without
                // erasing the action's desired momentum or ending its timer.
                actionPhysicsVelocity.x = (Mathf.Clamp(rb.position.x + velocity.x * dt, minX, maxX) - rb.position.x) / dt;
                float edgeDistance = direction.x > 0f ? (maxX - rb.position.x) / direction.x : (minX - rb.position.x) / direction.x;
                if (edgeDistance < allowed)
                {
                    allowed = Mathf.Max(0f, edgeDistance);
                    hitNormal = direction.x > 0f ? Vector2.left : Vector2.right;
                    hitLayer = LayerMask.NameToLayer("Border");
                }
            }
            if (isDarting) ResolveDartContacts(direction, allowed);
            var rule = activeDartStyle != null ? activeDartStyle.Rule : null;
            int borderLayer = LayerMask.NameToLayer("Border");
            if (isDarting && hitLayer == borderLayer && borderLayer >= 0 && Mathf.Abs(hitNormal.x) > 0.1f && rule != null && rule.OnWallContact(this, direction) == DartContactResponse.Reflect)
            {
                actionDirection = Vector2.Reflect(direction, hitNormal).normalized;
                actionSpeed = Mathf.Max(0f, dartBoostPower - dartProfileDeceleration * Time.fixedDeltaTime);
                velocity = actionDirection * actionSpeed;
                actionPhysicsVelocity = velocity;
                dartEndsNextStep = false;
                rule.OnWallBounced(this, rb.position);
                pendingActionImpact = false;
                return;
            }
            if (enableBumping && hitNormal != Vector2.zero)
            {
                // Cancel on the following step: this step's combat state remains
                // valid through trigger callbacks for the actual allowed travel.
                velocity = direction * (allowed / dt);
                actionPhysicsVelocity = velocity;
                pendingActionImpact = true;
                pendingImpactNormal = hitNormal;
                pendingImpactLayer = hitLayer;
            }
        }

        private void ResolveDartContacts(Vector2 direction, float distance)
        {
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(LayerMask.GetMask("Enemy"));
            filter.useTriggers = true;
            int overlaps = playerCollider.Overlap(filter, actionOverlaps);
            for (int i = 0; i < overlaps; i++) ResolveDartEnemy(actionOverlaps[i]);
            int hits = playerCollider.Cast(direction, filter, actionHits, distance, true);
            for (int i = 0; i < hits; i++) ResolveDartEnemy(actionHits[i].collider);
        }

        private void ResolveDartEnemy(Collider2D contact)
        {
            if (contact == null) return;
            var enemy = contact.GetComponentInParent<KoiGame.Predators.EnemyBase>();
            if (enemy != null && enemy.CanBeDarted)
            {
                var rule = activeDartStyle != null ? activeDartStyle.Rule : null;
                if (rule != null) rule.OnEnemyContact(this, enemy);
                enemy.TryResolvePlayerContact(this, playerCollider);
            }
        }

        public void ApplyDartLaunchStun(float duration)
        {
            dartLaunchStunTimer = Mathf.Max(dartLaunchStunTimer, duration);
            isStunned = dartLaunchStunTimer > 0f;
        }

        public void RestartDartAtRicochet()
        {
            actionSpeed = Mathf.Max(0f, dartBoostPower - dartProfileDeceleration * Time.fixedDeltaTime);
            velocity = actionDirection * actionSpeed;
            actionPhysicsVelocity = velocity;
            dartEndsNextStep = false;
        }

        public void ResolveDartBurst(Vector2 origin, float radius)
        {
            if (radius <= 0f) return;

            OnDartExplosion?.Invoke();
            DartExplosionVisual.Spawn(origin, radius);
            PlaySfx(stompSfx, stompSfxPitch, stompSfxVolume);

            var filter = new ContactFilter2D();
            filter.SetLayerMask(LayerMask.GetMask("Enemy"));
            filter.useTriggers = true;
            int count = Physics2D.OverlapCircle(origin, radius, filter, actionOverlaps);
            var damagedEnemies = new HashSet<KoiGame.Predators.EnemyBase>();
            int damage = activeDartStyle != null ? activeDartStyle.BlastDamage : 1;
            for (int i = 0; i < count; i++)
            {
                Collider2D contact = actionOverlaps[i];
                if (contact == null) continue;

                var enemy = contact.GetComponentInParent<KoiGame.Predators.EnemyBase>();
                if (enemy == null || !damagedEnemies.Add(enemy)) continue;

                bool wasAlive = !enemy.IsDeadForMovementCheck;
                enemy.TakeDamage(damage);
                if (wasAlive && enemy.IsDeadForMovementCheck)
                    NotifyAttackHit();
            }
        }

        private void BeginDirectionalBump(Vector2 normal, int layer)
        {
            if (!enableBumping) return;
            isDarting = false;
            dartEndsNextStep = false;
            dartHoldTimer = 0f;
            if (IsPhasing)
            {
                // Keep exclusions until safely out if a solid impact occurs while
                // also overlapping soft terrain.
                isLeaping = false;
                isPhaseRecovery = IsOverlappingPhaseThroughTerrain();
                phaseRecoveryTimer = phaseExitTimeout;
                if (!isPhaseRecovery) EndLeap();
            }
            bumpDirection = normal.sqrMagnitude > 0f ? normal.normalized : Vector2.down;
            pendingRecoil = ceilingBumpRecoil;
            if (layerBumpSettings != null && layer >= 0)
                foreach (var setting in layerBumpSettings)
                    if ((setting.layer.value & (1 << layer)) != 0) { pendingRecoil = setting.bumpRecoilForce; break; }
            bumpTimer = bumpHangDuration;
            isBumping = bumpTimer > 0f;
            velocity = isBumping ? Vector2.zero : bumpDirection * pendingRecoil;
            PlaySfx(bumpSfx, bumpSfxPitch, bumpSfxVolume);
            OnCeilingBumped?.Invoke();
        }

        private void UpdatePhaseRecovery(float dt)
        {
            if (!isPhaseRecovery) return;
            if (!IsOverlappingPhaseThroughTerrain()) { EndLeap(true); return; }
            phaseRecoveryTimer -= dt;
            if (phaseRecoveryTimer <= 0f)
            {
                if (TryRecoverPhasePosition())
                {
                    velocity = Vector2.zero;
                    EndLeap(true);
                }
                else
                {
                    // A dynamically changed map may offer no safe destination.
                    // Keep soft-terrain exclusion and retry rather than restore
                    // collisions inside terrain or teleport to world origin.
                    phaseRecoveryTimer = phaseExitTimeout;
                }
            }
        }

        private bool TryRecoverPhasePosition()
        {
            Vector2 origin = rb.position;
            bool Test(Vector2 position)
            {
                rb.position = position;
                transform.position = new Vector3(position.x, position.y, transform.position.z);
                Physics2D.SyncTransforms();
                if (OverlapsTerrain(groundLayer | solidLayers)) return false;
                lastSafePosition = position;
                hasSafePosition = true;
                return true;
            }
            if (hasSafePosition && Test(lastSafePosition)) return true;
            // Bounded local search also supports spawning directly inside soft
            // terrain before any safe position has been recorded.
            float spacing = Mathf.Max(0.25f, playerCollider.bounds.size.y);
            for (int ring = 1; ring <= 16; ring++)
            {
                float radius = spacing * ring;
                for (int i = 0; i < 8; i++)
                {
                    float angle = (90f + i * 45f) * Mathf.Deg2Rad;
                    if (Test(origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius)) return true;
                }
            }
            rb.position = origin;
            transform.position = new Vector3(origin.x, origin.y, transform.position.z);
            Physics2D.SyncTransforms();
            return false;
        }

        private void PlaySfx(AudioClip clip, float basePitch, float volume = 1.0f)
        {
            if (clip == null || audioSource == null) return;
            float finalPitch = basePitch;
            if (sfxPitchVariance > 0f)
            {
                finalPitch += UnityEngine.Random.Range(-sfxPitchVariance, sfxPitchVariance);
            }
            audioSource.pitch = Mathf.Clamp(finalPitch, 0.1f, 3.0f);
            audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private bool IsOverlappingPhaseThroughTerrain()
        {
            if (playerCollider == null) return false;
            LayerMask mask = phaseThroughLayer.value != 0 ? phaseThroughLayer : (groundLayer & ~solidLayers);
            return OverlapsTerrain(mask);
        }

        private bool OverlapsTerrain(LayerMask mask)
        {
            if (playerCollider == null || mask.value == 0) return false;
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(mask);
            filter.useTriggers = false;
            int count = playerCollider.Overlap(filter, actionOverlaps);
            for (int i = 0; i < count; i++)
            {
                var collider = actionOverlaps[i];
                if (collider == null || collider.attachedRigidbody == rb) continue;
                ColliderDistance2D separation = playerCollider.Distance(collider);
                if (separation.isOverlapped && separation.distance < -0.001f) return true;
            }
            return false;
        }

        private void EndLeap(bool grantContactGrace = false)
        {
            bool leapWasActive = isLeaping || isPhaseRecovery;
            isLeaping = false;
            isPhaseRecovery = false;
            isBumping = false;
            isLeapContactGrace = grantContactGrace && leapWasActive && velocity.y > 0f;
            if (koiBody != null)
            {
                koiBody.localScale = baseKoiBodyScale;
            }
            if (playerCollider != null)
            {
                playerCollider.isTrigger = false;
                playerCollider.excludeLayers = 0; // Restore standard collision with all layers
            }
        }

        public void Teleport(Vector2 position)
        {
            pendingActionImpact = false;
            dartEndsNextStep = false;
            lastSafePosition = position;
            hasSafePosition = false;
            // Keep the visible Transform in sync even when teleporting while
            // transition suspension has temporarily disabled Rigidbody2D
            // simulation (as subroom transfers do).
            if (rb != null) rb.position = position;
            transform.position = position;
            velocity = Vector2.zero;
            isDarting = false;
            isBumping = false;
            EndLeap();
        }

        public void SetTransitionSuspended(bool suspended)
        {
            if (suspended)
            {
                if (!transitionSuspended)
                {
                    restoreSimulationState = rb == null || rb.simulated;
                    requireActionRelease = true;
                }
                transitionSuspended = true;
                inputX = 0f;
                dartHeld = false;
                dartReleased = false;
                dartBufferCounter = 0f;
                leapBufferCounter = 0f;
                pendingActionImpact = false;
                dartEndsNextStep = false;
                isDarting = false;
                isLeaping = false;
                isPhaseRecovery = false;
                isBumping = false;
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                    rb.simulated = false;
                }
            }
            else
            {
                transitionSuspended = false;
                if (rb != null) rb.simulated = restoreSimulationState;
            }
        }

        public void ResetForStage(Vector2 position)
        {
            deathSequenceActive = false;
            damageSkippedForHyperArmor = false;
            lastDamageInfo = default;
            pendingActionImpact = false;
            dartEndsNextStep = false;
            isDarting = false;
            isLeaping = false;
            isPhaseRecovery = false;
            isBumping = false;
            isHurt = false;
            isStunned = false;
            dartHoldTimer = 0f;
            dartCooldownTimer = 0f;
            leapTimer = 0f;
            leapCooldownTimer = 0f;
            coyoteTimeCounter = 0f;
            dartBufferCounter = 0f;
            leapBufferCounter = 0f;
            inputX = 0f;
            velocity = Vector2.zero;
            actionPhysicsVelocity = Vector2.zero;
            if (koiBody != null) koiBody.localScale = baseKoiBodyScale;
            if (playerCollider != null)
            {
                playerCollider.enabled = playerColliderEnabledOnAwake;
                playerCollider.isTrigger = false;
                playerCollider.excludeLayers = 0;
            }
            if (rb != null)
            {
                rb.position = position;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector2.zero;
#else
                rb.velocity = Vector2.zero;
#endif
            }
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            Physics2D.SyncTransforms();
            hasSafePosition = false;
            lastSafePosition = position;
            wasGrounded = false;
            isGrounded = false;
        }

        /// <summary>Publishes a confirmed hit from the target's attack resolution, independently of launch and bounce.</summary>
        public void NotifyAttackHit() => NotifyAttackHit(transform.position, false);

        public void NotifyAttackHit(Vector2 position, bool byDart)
        {
            OnAttackHit?.Invoke();
            OnConfirmedAttackHit?.Invoke(position, byDart);
        }

        public void Bounce(float bouncePower)
        {
            pendingActionImpact = false;
            dartEndsNextStep = false;
            velocity.y = bouncePower;
            isDarting = false;
            isBumping = false;
            EndLeap();
            if (stamina != null)
            {
                stamina.RefillInstantly();
            }

            PlaySfx(stompSfx, stompSfxPitch, stompSfxVolume);
            OnStomped?.Invoke();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireCube((Vector2)transform.position + groundCheckOffset, groundCheckSize);

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube((Vector2)transform.position + ceilingCheckOffset, ceilingCheckSize);

            if (clampHorizontalPosition)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(new Vector3(minX, -100f, 0f), new Vector3(minX, 100f, 0f));
                Gizmos.DrawLine(new Vector3(maxX, -100f, 0f), new Vector3(maxX, 100f, 0f));
            }
        }
    }
}


