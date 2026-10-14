using System;
using UnityEngine;
using UnityEngine.InputSystem;
using KoiGame.Core;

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

        [Header("Leap Impulse")]
        [Tooltip("Initial upward impulse speed when leap is pressed (shorter/less power than dart)")]
        [SerializeField] private float leapBoostPower = 11f;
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

        private float facingDir = 1f; // 1 = Right, -1 = Left (retains last moving direction)

        public Vector2 Velocity => velocity;
        public float FacingDir => facingDir;
        public bool IsFacingLeft => facingDir < 0f;
        public bool IsDarting => isDarting;
        public bool IsLeaping => isLeaping;
        public bool IsHurt => isHurt;
        public bool IsStunned => isStunned;
        public bool IsGrounded => isGrounded;
        public bool IsFalling => !isGrounded && velocity.y < 0;
        public bool IsCoyoteValid => coyoteTimeCounter > 0f;
        public bool IsBumping => isBumping;

        // --- ACTION & STATE SIGNALS ---
        public event Action OnLanded;
        public event Action OnDartStarted;
        public event Action OnLeapStarted;
        public event Action OnHurtStarted;
        public event Action OnStomped;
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
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDamageTaken -= HandleDamageTaken;
            }
        }

        private void HandleDamageTaken(DamageInfo info)
        {
            ExecuteHurt(info);
        }

        private void ExecuteHurt(DamageInfo info)
        {
            isDarting = false;
            if (isLeaping)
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
            stamina = GetComponent<KoiStamina>();
            playerCollider = GetComponent<Collider2D>();
            health = GetComponent<KoiHealth>();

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

        private void Start()
        {
            if (clampHorizontalPosition && autoCalculateFromCamera && UnityEngine.Camera.main != null)
            {
                var mainCam = UnityEngine.Camera.main;
                if (mainCam.orthographic)
                {
                    float halfWidth = mainCam.orthographicSize * mainCam.aspect;
                    float camX = mainCam.transform.position.x;
                    minX = camX - halfWidth + screenEdgePadding;
                    maxX = camX + halfWidth - screenEdgePadding;
                }
            }
        }

        private void Update()
        {
            // Read controls using the modern Input System (Keyboard, Gamepad, Mouse)
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var mouse = Mouse.current;

            // 1. Horizontal Steer
            inputX = 0f;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) inputX -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) inputX += 1f;
            }
            if (gamepad != null)
            {
                float stickX = gamepad.leftStick.x.ReadValue();
                if (Mathf.Abs(stickX) > 0.15f) inputX = stickX;
                else if (gamepad.dpad.left.isPressed) inputX -= 1f;
                else if (gamepad.dpad.right.isPressed) inputX += 1f;
            }

            // Update retained universal facing direction whenever input or horizontal velocity is present (locked only during airborne hurt recoil or stun)
            bool isLockedDirection = (!isGrounded && isHurt) || isStunned;
            if (!isLockedDirection)
            {
                if (inputX > 0.05f)
                {
                    facingDir = 1f;
                }
                else if (inputX < -0.05f)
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
            dartStartedThisFixedUpdate = false;

            // --- 0. GROUND DETECTION, COYOTE TIME & LEAP LANDING RESET ---
            Vector2 groundCheckPos = (Vector2)transform.position + groundCheckOffset;
            
            // Suppress ground check when actively leaping or hurt fling upwards
            if ((isLeaping || isHurt) && velocity.y > 0.05f)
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
                velocity.y = 0f; // Brief hit-stop impact against ceiling
                if (bumpTimer <= 0f)
                {
                    isBumping = false;
                    velocity.y = -pendingRecoil;
                }
            }
            else if (velocity.y > 0f && !isLeaping && !isHurt)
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

            if (leapCooldownTimer > 0)
            {
                leapCooldownTimer -= dt;
            }

            // --- 1. BUFFERED DART & LEAP TRIGGER ---
            if (dartBufferCounter > 0 && dartCooldownTimer <= 0 && !isLeaping && !isHurt)
            {
                if (stamina == null || stamina.CanDart)
                {
                    ExecuteDart();
                    dartBufferCounter = 0f; // Consume buffer
                }
            }
            else if (leapBufferCounter > 0 && leapCooldownTimer <= 0 && !isLeaping && !isHurt)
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
                if (dartHeld && dartHoldTimer > 0 && velocity.y > 0)
                {
                    dartHoldTimer -= dt;
                    velocity.y += dartHoldForce * dt;
                }
                else
                {
                    // Released early while still moving up -> apply one-time cutoff down to minDartSpeed
                    if (dartReleased && velocity.y > minDartSpeed)
                    {
                        velocity.y = Mathf.Max(minDartSpeed, velocity.y * earlyReleaseCutoff);
                    }
                    isDarting = false;
                    dartHoldTimer = 0f;
                }
            }

            // --- 3. LEAP SUSTAINED STATE & VISUAL SINE WAVE ---
            if (isLeaping)
            {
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
                    // Leap timer expired: end leap immediately if grounded or clear of phase-through terrain
                    if (isGrounded || !IsOverlappingPhaseThroughTerrain())
                    {
                        EndLeap();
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
            else if (!isLeaping && !isBumping)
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

            // --- 5. RESPONSIVE HORIZONTAL STEERING ---
            if (isStunned)
            {
                // Stunned on ground: cannot steer or move horizontally
                velocity.x = 0f;
            }
            else
            {
                float mult = 1f;
                if (isHurt)
                {
                    mult = isGrounded ? groundSteerMult : hurtSteerMult;
                }
                else if (isLeaping)
                {
                    mult = leapSteerMult;
                }
                else if (isGrounded)
                {
                    mult = groundSteerMult;
                }

                float currentSteerSpeed = steerSpeed * mult;
                float targetVx = inputX * currentSteerSpeed;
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

            // --- 7. PHYSICS INTEGRATION ---
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = velocity;
#else
            rb.velocity = velocity;
#endif
        }

        private void ExecuteDart()
        {
            if (isLeaping || isHurt) return; // Cannot dart while in leaping or hurt state

            if (stamina != null && !stamina.TryConsumeDart())
            {
                return; // Insufficient stamina to dart
            }

            EndLeap();
            isBumping = false;

            velocity.y = dartBoostPower;
            isDarting = true;
            dartStartedThisFixedUpdate = true;
            dartHoldTimer = maxDartHoldTime;
            dartCooldownTimer = dartCooldown;

            PlaySfx(dartSfx, dartSfxPitch, dartSfxVolume);
            OnDartStarted?.Invoke();
        }

        private void ExecuteLeap()
        {
            if (isHurt) return; // Cannot leap while in hurt state

            if (stamina != null && !stamina.TryConsumeLeap())
            {
                return; // Insufficient stamina to leap
            }

            isDarting = false;
            isBumping = false;
            velocity.y = leapBoostPower;
            isLeaping = true;
            leapTimer = leapDuration;

            if (playerCollider != null)
            {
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
            if (mask.value == 0) return false;

            // Inset check box from bottom and sides so resting on top of ground is never detected as overlapping
            Bounds bounds = playerCollider.bounds;
            Vector2 checkCenter = new Vector2(bounds.center.x, bounds.center.y + 0.15f);
            Vector2 checkSize = new Vector2(bounds.size.x * 0.7f, Mathf.Max(0.05f, bounds.size.y - 0.35f));
            return Physics2D.OverlapBox(checkCenter, checkSize, 0f, mask) != null;
        }

        private void EndLeap()
        {
            isLeaping = false;
            isBumping = false;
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
            rb.position = position;
            velocity = Vector2.zero;
            isDarting = false;
            isBumping = false;
            EndLeap();
        }

        public void Bounce(float bouncePower)
        {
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
