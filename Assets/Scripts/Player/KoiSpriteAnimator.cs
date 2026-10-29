using System.Collections;
using UnityEngine;

namespace KoiGame.Player
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class KoiSpriteAnimator : MonoBehaviour
    {
        [Header("Animation Frames")]
        [Tooltip("Swimming animation frames sliced from KoiSwimming.png")]
        [SerializeField] private Sprite[] swimFrames;
        [Tooltip("Leaping animation frame(s) sliced from KoiLeaping.png")]
        [SerializeField] private Sprite[] leapFrames;
        [Tooltip("Crawling ground animation frames sliced from KoiCrawling.png")]
        [SerializeField] private Sprite[] crawlFrames;
        [Tooltip("Stun ground animation frames sliced from KoiStunned.png (for later sprite animation)")]
        [SerializeField] private Sprite[] stunFrames;

        [Header("Animation Speeds")]
        [Tooltip("Frames per second for swimming animation playback")]
        [SerializeField] private float swimFps = 10f;
        [Tooltip("Frames per second for leaping animation playback")]
        [SerializeField] private float leapFps = 10f;
        [Tooltip("Frames per second for ground crawling animation playback")]
        [SerializeField] private float crawlFps = 10f;
        [Tooltip("Frames per second for ground stun animation playback")]
        [SerializeField] private float stunFps = 10f;

        [Header("Tilting & Flipping Settings")]
        [Tooltip("Fixed tilt angle in degrees when steering left or right (A/D keys)")]
        [SerializeField] private float steerTiltAngle = 20f;
        [Tooltip("Smooth speed for applying steer tilt rotation")]
        [SerializeField] private float tiltSmoothSpeed = 12f;

        [Header("Leap Rotation & Arc Settings")]
        [Tooltip("Angle offset for KoiLeaping sprite to face UP by default (-90 degrees if sprite faces right)")]
        [SerializeField] private float leapSpriteAngleOffset = 90f;
        [Tooltip("Min and Max random continuous spin speed range in degrees per second while leaping")]
        [SerializeField] private Vector2 leapSpinSpeedRange = new Vector2(40f, 60f);
        [Tooltip("Min and Max random continuous spin speed range in degrees per second while hurt (spinning faster than leap)")]
        [SerializeField] private Vector2 hurtSpinSpeedRange = new Vector2(360f, 720f);
#pragma warning disable 0414
        [Tooltip("Smooth speed for resetting leap rotation back to upright when leap ends")]
        [SerializeField] private float leapResetSmoothSpeed = 12f;
#pragma warning restore 0414

        [Header("Damage Visual Feedback")]
        [Tooltip("Color tint applied when player takes damage")]
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.3f, 0.3f, 1f);
        [Tooltip("Duration of red hit flash in seconds")]
        [SerializeField] private float hitFlashDuration = 0.15f;
        [Tooltip("Interval rate for invincibility frame alpha blinking")]
        [SerializeField] private float blinkInterval = 0.1f;
        [SerializeField] private Color staminaRecoveryFlashColor = Color.white;
        [SerializeField, Min(0f)] private float staminaRecoveryFlashDuration = 0.12f;
        [SerializeField, Min(0.1f)] private float staminaRecoveryFlashSize = 2f;
        [SerializeField, Range(0f, 1f)] private float staminaRecoveryFlashAlpha = 0.85f;

        [Header("Dart Movement Feedback")]
        [SerializeField] private bool enableDartAfterimages = true;
        [SerializeField, Min(0.01f)] private float dartAfterimageInterval = 0.035f;
        [SerializeField, Min(0.01f)] private float dartAfterimageDuration = 0.14f;
        [SerializeField] private Color dartAfterimageColor = new Color(1f, 1f, 1f, 0.32f);
        [SerializeField] private bool enableDartGlow = true;
        [SerializeField, Min(0.1f)] private float dartGlowSize = 1.5f;
        [SerializeField, Range(0f, 1f)] private float dartGlowAlpha = 0.42f;
        [SerializeField, Min(0f)] private float dartGlowFadeSpeed = 14f;

        [Header("Layer Sorting Settings")]
        [Tooltip("Default sorting order for airborne/swimming state")]
        [SerializeField] private int defaultSortingOrder = 1;
        [Tooltip("Sorting order for KoiBody during leaping or hurt state")]
        [SerializeField] private int leapOrHurtSortingOrder = 3;
        [Tooltip("Sorting order for KoiBody when grounded (idle or crawling)")]
        [SerializeField] private int groundedSortingOrder = 3;

        public int DefaultSortingOrder
        {
            get => defaultSortingOrder;
            set => defaultSortingOrder = value;
        }

        public int LeapOrHurtSortingOrder
        {
            get => leapOrHurtSortingOrder;
            set => leapOrHurtSortingOrder = value;
        }

        public int GroundedSortingOrder
        {
            get => groundedSortingOrder;
            set => groundedSortingOrder = value;
        }

        [Header("Squash & Stretch Settings")]
        [Tooltip("Enable squash and stretch visual effects")]
        [SerializeField] private bool enableStretch = true;
        [Tooltip("Stretch applied on landing impact (squashes Y, expands X)")]
        [SerializeField] private StretchSettings landingStretch = new StretchSettings(new Vector2(1.31f, 0.72f), 0.2f);
        [Tooltip("Stretch applied during dart boost (elongates Y, narrows X)")]
        [SerializeField] private StretchSettings dartStretch = new StretchSettings(new Vector2(0.78f, 1.35f), 0.22f);
        [Tooltip("Stretch applied when stomping an enemy (defaults to same forward elongation as dart)")]
        [SerializeField] private StretchSettings stompStretch = new StretchSettings(new Vector2(0.78f, 1.35f), 0.22f);
        [Tooltip("Stretch applied when bonking/bumping into a ceiling or obstacle (squashes Y, expands X)")]
        [SerializeField] private StretchSettings ceilingBumpStretch = new StretchSettings(new Vector2(1.25f, 0.75f), 0.18f);
        [Tooltip("Stretch applied when taking damage / hurt")]
        [SerializeField] private StretchSettings hurtStretch = new StretchSettings(new Vector2(1.35f, 1.35f), 0.35f);
        [Tooltip("Stretch applied during leap")]
        [SerializeField] private StretchSettings leapStretch = new StretchSettings(new Vector2(0.82f, 1.35f), 0.35f);
        [Header("Charged Dart Windup Stretch")]
        [SerializeField] private Vector2 chargedWindupScale = new Vector2(1.3f, 0.78f);
        [SerializeField] private AnimationCurve chargedWindupCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));

        public bool EnableStretch
        {
            get => enableStretch;
            set => enableStretch = value;
        }

        public StretchSettings LandingStretch => landingStretch;
        public StretchSettings DartStretch => dartStretch;
        public StretchSettings StompStretch => stompStretch;
        public StretchSettings CeilingBumpStretch => ceilingBumpStretch;
        public StretchSettings HurtStretch => hurtStretch;
        public StretchSettings LeapStretch => leapStretch;

        private SpriteRenderer spriteRenderer;
        private SpriteRenderer parentSpriteRenderer;
        private KoiMovement movement;
        private KoiHealth health;
        private KoiStamina stamina;
        private float frameTimer;
        private int currentFrameIndex;
        private int currentLeapFrameIndex;
        private float leapFrameTimer;
        private int currentCrawlFrameIndex;
        private float crawlFrameTimer;
        private int currentStunFrameIndex;
        private float stunFrameTimer;

        // Visual damage feedback timers
        private float hitFlashTimer;
        private float staminaRecoveryFlashTimer;
        private bool isInvincibleBlinking;
        private float blinkTimer;
        private float nextDartAfterimageTime;
        private GameObject dartGlowObject;
        private SpriteRenderer dartGlowRenderer;
        private float currentDartGlowAlpha;
        private GameObject staminaRecoveryFlashObject;
        private Coroutine staminaRecoveryFlashCoroutine;
        private static Sprite dartGlowSprite;

        // Decoupled rotation variables
        private float currentSteerTilt;
        private float currentLeapSpinSpeed;
        private float currentLeapTwist;
        private bool wasLeaping;
        private bool wasHurt;
        private bool wasGrounded;
        private bool wasDarting;
        private bool transitionAscentVisual;

        // Decoupled squash & stretch state
        [Header("Scale & Transform")]
        [Tooltip("Base visual scale of the KoiBody. Defaults to (7, 7, 7) for KoiBody prefab.")]
        [SerializeField] private Vector3 baseScale = new Vector3(7f, 7f, 7f);
        private bool isStretchActive;
        private float stretchTimer;
        private float currentStretchDuration;
        private Vector2 currentTargetStretch = Vector2.one;
        private AnimationCurve currentStretchCurve;

        public Vector3 BaseScale
        {
            get
            {
                EnsureBaseScale();
                return baseScale;
            }
            set => baseScale = value;
        }

        private void EnsureBaseScale()
        {
            if (baseScale == Vector3.zero)
            {
                baseScale = (transform.localScale != Vector3.zero) ? transform.localScale : new Vector3(7f, 7f, 7f);
            }
        }

        private void OnEnable()
        {
            SubscribeMovementEvents();

            if (health == null) health = GetComponentInParent<KoiHealth>();
            if (stamina == null) stamina = GetComponentInParent<KoiStamina>();
            if (health != null)
            {
                health.OnDamageTaken -= HandleDamageTaken;
                health.OnDamageTaken += HandleDamageTaken;
                health.OnInvincibilityStateChanged -= HandleInvincibilityChanged;
                health.OnInvincibilityStateChanged += HandleInvincibilityChanged;
            }
            if (stamina != null)
            {
                stamina.OnEmptyFallRecovered -= HandleEmptyFallRecovered;
                stamina.OnEmptyFallRecovered += HandleEmptyFallRecovered;
            }
        }

        private void OnDisable()
        {
            UnsubscribeMovementEvents();

            if (health != null)
            {
                health.OnDamageTaken -= HandleDamageTaken;
                health.OnInvincibilityStateChanged -= HandleInvincibilityChanged;
            }
            if (stamina != null)
                stamina.OnEmptyFallRecovered -= HandleEmptyFallRecovered;

            DestroyDartGlow();
            StopStaminaRecoveryFlash();
            ResetStretch();
        }

        private void SubscribeMovementEvents()
        {
            if (movement == null) movement = GetComponentInParent<KoiMovement>();
            if (movement != null)
            {
                movement.OnDartStarted -= HandleDartStarted;
                movement.OnDartStarted += HandleDartStarted;
                movement.OnStomped -= HandleStomped;
                movement.OnStomped += HandleStomped;
                movement.OnCeilingBumped -= HandleCeilingBumped;
                movement.OnCeilingBumped += HandleCeilingBumped;
            }
        }

        private void UnsubscribeMovementEvents()
        {
            if (movement != null)
            {
                movement.OnDartStarted -= HandleDartStarted;
                movement.OnStomped -= HandleStomped;
                movement.OnCeilingBumped -= HandleCeilingBumped;
            }
        }

        private void HandleLanded()
        {
            // Landing stretch disabled per user preference
        }

        private void HandleDartStarted()
        {
            ApplyDartStretch();
        }

        private void HandleStomped()
        {
            ApplyStompStretch();
        }

        private void HandleCeilingBumped()
        {
            ApplyCeilingBumpStretch();
        }

        private void HandleLeapStarted()
        {
            // Leap stretch disabled per user preference
        }

        private void HandleHurtStarted()
        {
            // Hurt stretch disabled per user preference
        }

        private void HandleDamageTaken(Core.DamageInfo info)
        {
            hitFlashTimer = hitFlashDuration;
            // Hurt stretch disabled per user preference
        }

        private void HandleEmptyFallRecovered()
        {
            staminaRecoveryFlashTimer = staminaRecoveryFlashDuration;
            PlayStaminaRecoveryFlash();
        }

        private void HandleInvincibilityChanged(bool isInvincible)
        {
            isInvincibleBlinking = isInvincible;
            blinkTimer = 0f;
            if (!isInvincible && spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }
        }

        private void OnValidate()
        {
            AutoLoadFrames();
        }

        private void Reset()
        {
            AutoLoadFrames();
            InitializeDefaultCurves();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) defaultSortingOrder = spriteRenderer.sortingOrder;
        }

        private void Awake()
        {
            EnsureBaseScale();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (transform.parent != null)
            {
                parentSpriteRenderer = transform.parent.GetComponent<SpriteRenderer>();
            }
            movement = GetComponentInParent<KoiMovement>();
            health = GetComponentInParent<KoiHealth>();
            AutoLoadFrames();
            InitializeDefaultCurves();
            SubscribeMovementEvents();
        }

        private void AutoLoadFrames()
        {
#if UNITY_EDITOR
            if (swimFrames == null || swimFrames.Length == 0)
            {
                var assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Scripts/Player/KoiSwimming.png");
                var list = new System.Collections.Generic.List<Sprite>();
                foreach (var obj in assets)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
                if (list.Count > 0) swimFrames = list.ToArray();
            }

            if (leapFrames == null || leapFrames.Length == 0)
            {
                var leapAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Scripts/Player/KoiLeaping.png");
                var leapList = new System.Collections.Generic.List<Sprite>();
                foreach (var obj in leapAssets)
                {
                    if (obj is Sprite s) leapList.Add(s);
                }
                leapList.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
                if (leapList.Count > 0) leapFrames = leapList.ToArray();
            }

            if (crawlFrames == null || crawlFrames.Length == 0)
            {
                var crawlAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Scripts/Player/KoiCrawling.png");
                var crawlList = new System.Collections.Generic.List<Sprite>();
                foreach (var obj in crawlAssets)
                {
                    if (obj is Sprite s) crawlList.Add(s);
                }
                crawlList.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
                if (crawlList.Count > 0) crawlFrames = crawlList.ToArray();
            }

            if (stunFrames == null || stunFrames.Length == 0)
            {
                var stunAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Scripts/Player/KoiStunned.png");
                var stunList = new System.Collections.Generic.List<Sprite>();
                foreach (var obj in stunAssets)
                {
                    if (obj is Sprite s) stunList.Add(s);
                }
                stunList.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
                if (stunList.Count > 0) stunFrames = stunList.ToArray();
            }
#endif
        }

        private void Update()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null) return;
            }

            if (movement == null)
            {
                movement = GetComponentInParent<KoiMovement>();
            }

            if (stamina == null)
                stamina = GetComponentInParent<KoiStamina>();

            // --- 0. DAMAGE VISUAL TINT & BLINKING ---
            if (staminaRecoveryFlashTimer > 0f)
            {
                staminaRecoveryFlashTimer -= Time.deltaTime;
                spriteRenderer.color = staminaRecoveryFlashColor;
            }
            else if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= Time.deltaTime;
                spriteRenderer.color = hitFlashColor;
            }
            else if (isInvincibleBlinking)
            {
                blinkTimer += Time.deltaTime;
                bool show = ((int)(blinkTimer / Mathf.Max(0.01f, blinkInterval))) % 2 == 0;
                Color c = Color.white;
                c.a = show ? 1f : 0.35f;
                spriteRenderer.color = c;
            }
            else
            {
                spriteRenderer.color = Color.white;
            }

            Vector2 vel = movement != null ? movement.Velocity : Vector2.zero;
            float facingDir = movement != null ? movement.FacingDir : 1f;

            bool isGrounded = movement != null && movement.IsGrounded;
            bool isDarting = movement != null && movement.IsDarting;
            bool isLeaping = movement != null && movement.IsLeaping;
            bool isHurt = movement != null && movement.IsHurt;
            // Launch stun locks input, but should not replace the active Dart animation.
            // Hurt animation also takes priority over the remaining launch-stun state.
            bool isStunned = movement != null && movement.IsStunned && !isDarting && !isHurt;
            bool isSpinningState = isLeaping || isHurt;
            bool isMovingUp = vel.y > 0.05f;
            bool isSteering = Mathf.Abs(vel.x) > 0.05f;

            // --- 0.1 LAYER SORTING ORDER ---
            int targetSortingOrder = defaultSortingOrder;
            if (isLeaping || isHurt)
            {
                targetSortingOrder = leapOrHurtSortingOrder;
            }
            else if (isGrounded)
            {
                targetSortingOrder = groundedSortingOrder;
            }

            spriteRenderer.sortingOrder = targetSortingOrder;
            if (parentSpriteRenderer != null)
            {
                parentSpriteRenderer.sortingOrder = targetSortingOrder;
            }
            UpdateDartMovementFeedback(isDarting);

            if (isGrounded)
            {
                currentLeapTwist = 0f;
            }

            // --- 1. CONTINUOUS LEAP & HURT ROTATION UNTIL STATE ENDS ---
            bool justStartedSpinning = isSpinningState && !(wasLeaping || wasHurt);
            if (justStartedSpinning)
            {
                Vector2 spinRange = isHurt ? hurtSpinSpeedRange : leapSpinSpeedRange;
                float randomSpeed = Random.Range(spinRange.x, spinRange.y);
                float spinDirection = 0f;

                if (vel.x > 0.1f)
                {
                    // Moving/steering right at start -> spin clockwise
                    spinDirection = -1f;
                }
                else if (vel.x < -0.1f)
                {
                    // Moving/steering left at start -> spin counter-clockwise
                    spinDirection = 1f;
                }
                else
                {
                    // Neutral horizontal move -> use retained facing direction
                    spinDirection = facingDir < 0f ? 1f : -1f;
                }

                currentLeapSpinSpeed = spinDirection * randomSpeed;
                currentLeapTwist = 0f;
            }

            if (isSpinningState)
            {
                // Accumulate rotation continuously for the entire duration of leap/hurt
                currentLeapTwist += currentLeapSpinSpeed * Time.deltaTime;
            }
            else
            {
                // Never spin in any state other than Leaping and Hurt
                currentLeapTwist = 0f;
                currentLeapSpinSpeed = 0f;
            }
            wasLeaping = isLeaping;
            wasHurt = isHurt;

            // Fallback edge-detection for dart stretch when movement events are unhooked
            if (movement == null)
            {
                if (isDarting && !wasDarting)
                {
                    ApplyDartStretch();
                }
            }
            wasGrounded = isGrounded;
            wasDarting = isDarting;

            // --- 2. SPRITE FRAME ANIMATION & STATE SELECTION ---
            if (isStunned)
            {
                currentLeapFrameIndex = 0;
                leapFrameTimer = 0f;
                currentCrawlFrameIndex = 0;
                crawlFrameTimer = 0f;

                spriteRenderer.flipX = facingDir < 0f;
                spriteRenderer.flipY = false;

                if (stunFrames != null && stunFrames.Length > 0)
                {
                    if (stunFrames.Length == 1)
                    {
                        spriteRenderer.sprite = stunFrames[0];
                    }
                    else
                    {
                        stunFrameTimer += Time.deltaTime;
                        float frameDuration = 1f / Mathf.Max(1f, stunFps);
                        if (stunFrameTimer >= frameDuration)
                        {
                            stunFrameTimer -= frameDuration;
                            currentStunFrameIndex = (currentStunFrameIndex + 1) % stunFrames.Length;
                        }
                        spriteRenderer.sprite = stunFrames[currentStunFrameIndex];
                    }
                }
                else
                {
                    // Fallback when stun frames are not yet provided: use crawl or swim first frame flat on ground
                    currentStunFrameIndex = 0;
                    stunFrameTimer = 0f;
                    if (crawlFrames != null && crawlFrames.Length > 0)
                    {
                        spriteRenderer.sprite = crawlFrames[0];
                    }
                    else if (swimFrames != null && swimFrames.Length > 0)
                    {
                        spriteRenderer.sprite = swimFrames[0];
                    }
                }
            }
            else if (isSpinningState && leapFrames != null && leapFrames.Length > 0)
            {
                spriteRenderer.flipX = isHurt ? (facingDir < 0f) : false;
                if (leapFrames.Length == 1)
                {
                    spriteRenderer.sprite = leapFrames[0];
                }
                else
                {
                    leapFrameTimer += Time.deltaTime;
                    float frameDuration = 1f / Mathf.Max(1f, leapFps);
                    if (leapFrameTimer >= frameDuration)
                    {
                        leapFrameTimer -= frameDuration;
                        currentLeapFrameIndex = (currentLeapFrameIndex + 1) % leapFrames.Length;
                    }
                    spriteRenderer.sprite = leapFrames[currentLeapFrameIndex];
                }
            }
            else if (isGrounded && crawlFrames != null && crawlFrames.Length > 0)
            {
                currentLeapFrameIndex = 0;
                leapFrameTimer = 0f;

                // Retain last moving direction even when idle on ground
                spriteRenderer.flipX = facingDir < 0f;

                if (isSteering)
                {
                    crawlFrameTimer += Time.deltaTime;
                    float frameDuration = 1f / Mathf.Max(1f, crawlFps);
                    if (crawlFrameTimer >= frameDuration)
                    {
                        crawlFrameTimer -= frameDuration;
                        currentCrawlFrameIndex = (currentCrawlFrameIndex + 1) % crawlFrames.Length;
                    }
                    spriteRenderer.sprite = crawlFrames[currentCrawlFrameIndex];
                }
                else
                {
                    currentCrawlFrameIndex = 0;
                    crawlFrameTimer = 0f;
                    spriteRenderer.sprite = crawlFrames[0];
                }
            }
            else if (swimFrames != null && swimFrames.Length > 0)
            {
                // If on ground or hurt using swim frames, retain facing direction; if in water, reset flipX
                spriteRenderer.flipX = (isGrounded || isHurt) ? (facingDir < 0f) : false;
                currentLeapFrameIndex = 0;
                leapFrameTimer = 0f;
                currentCrawlFrameIndex = 0;
                crawlFrameTimer = 0f;

                bool shouldAnimate = isDarting || isMovingUp || isSteering || transitionAscentVisual;

                if (shouldAnimate)
                {
                    frameTimer += Time.deltaTime;
                    float frameDuration = 1f / Mathf.Max(1f, swimFps);

                    if (frameTimer >= frameDuration)
                    {
                        frameTimer -= frameDuration;
                        currentFrameIndex = (currentFrameIndex + 1) % swimFrames.Length;
                    }
                    spriteRenderer.sprite = swimFrames[currentFrameIndex];
                }
                else
                {
                    // Default state: First frame of sheet when resting/falling without steering
                    currentFrameIndex = 0;
                    frameTimer = 0f;
                    spriteRenderer.sprite = swimFrames[0];
                }
            }

            // --- 3. VERTICAL FLIP & ROTATION LOGIC ---
            if (isGrounded)
            {
                // Requirement 1: When on ground no tilting will be enabled (reset to normal rotation too)
                spriteRenderer.flipY = false;
                currentSteerTilt = 0f;
                currentLeapTwist = 0f;
                transform.localRotation = Quaternion.identity;
            }
            else
            {
                // --- 4. VERTICAL FLIP ON DESCENT (vy < -0.1f) ---
                if (isHurt || (movement != null && movement.IsBumping))
                {
                    // Do not invert Y during hurt or ceiling bump to avoid flipping apparent face direction
                    spriteRenderer.flipY = false;
                }
                else if (vel.y < -0.1f)
                {
                    spriteRenderer.flipY = true;
                }
                else if (vel.y >= 0f)
                {
                    spriteRenderer.flipY = false;
                }

                // --- 5. DECOUPLED A/D STEERING TILT IN AIR/WATER ---
                float targetSteerTilt = 0f;
                if (!isHurt)
                {
                    if (vel.x > 0.1f)
                    {
                        // Steering Right
                        targetSteerTilt = spriteRenderer.flipY ? steerTiltAngle : -steerTiltAngle;
                    }
                    else if (vel.x < -0.1f)
                    {
                        // Steering Left
                        targetSteerTilt = spriteRenderer.flipY ? -steerTiltAngle : steerTiltAngle;
                    }
                }

                currentSteerTilt = Mathf.Lerp(currentSteerTilt, targetSteerTilt, Time.deltaTime * tiltSmoothSpeed);

                // --- 6. COMBINE ROTATIONS & ANGLE OFFSET ---
                // Only Leaping and Hurt states can spin or use leap angle offset
                float baseAngleOffset = isSpinningState ? leapSpriteAngleOffset : 0f;
                float spinRotation = isSpinningState ? currentLeapTwist : 0f;
                float totalRotationZ = baseAngleOffset + spinRotation + currentSteerTilt;
                transform.localRotation = Quaternion.Euler(0f, 0f, totalRotationZ);
            }

            if ((isDarting || isLeaping) && movement != null)
            {
                Vector2 launch = movement.ActionDirection;
                float aimRotation = Mathf.Atan2(launch.y, launch.x) * Mathf.Rad2Deg - 90f;
                float spin = isLeaping ? leapSpriteAngleOffset + currentLeapTwist : 0f;
                transform.localRotation = Quaternion.Euler(0f, 0f, aimRotation + spin);
                spriteRenderer.flipX = false;
                spriteRenderer.flipY = false;
            }

            if (transitionAscentVisual)
            {
                transform.localRotation = Quaternion.identity;
                spriteRenderer.flipY = false;
            }

            // --- 7. DECOUPLED SQUASH & STRETCH ANIMATION ---
            UpdateStretch();
        }

        public void SetTransitionAscentVisual(bool active)
        {
            transitionAscentVisual = active;
            if (active)
            {
                transform.localRotation = Quaternion.identity;
                if (spriteRenderer != null) spriteRenderer.flipY = false;
            }
        }

        #region Decoupled Squash & Stretch API

        /// <summary>
        /// Applies squash/stretch using a configured preset (Landing, Dart, Hurt, Leap).
        /// </summary>
        public void ApplyStretch(StretchPreset preset)
        {
            switch (preset)
            {
                case StretchPreset.Landing:
                    ApplyLandingStretch();
                    break;
                case StretchPreset.Dart:
                    ApplyDartStretch();
                    break;
                case StretchPreset.Stomp:
                    ApplyStompStretch();
                    break;
                case StretchPreset.CeilingBump:
                    ApplyCeilingBumpStretch();
                    break;
                case StretchPreset.Hurt:
                    ApplyHurtStretch();
                    break;
                case StretchPreset.Leap:
                    ApplyLeapStretch();
                    break;
            }
        }

        /// <summary>
        /// Triggers impact squash stretch for landing on ground.
        /// </summary>
        public void ApplyLandingStretch()
        {
            ApplyStretch(landingStretch);
        }

        /// <summary>
        /// Triggers forward elongation stretch for dart boost.
        /// </summary>
        public void ApplyDartStretch()
        {
            ApplyStretch(dartStretch);
        }

        /// <summary>
        /// Triggers forward elongation stretch for stomping an enemy (mirrors dart stretch).
        /// </summary>
        public void ApplyStompStretch()
        {
            ApplyStretch(stompStretch ?? dartStretch);
        }

        /// <summary>
        /// Triggers ceiling bonk squash stretch for bumping into a ceiling or block.
        /// </summary>
        public void ApplyCeilingBumpStretch()
        {
            ApplyStretch(ceilingBumpStretch);
        }

        /// <summary>
        /// Triggers damage shockwave stretch for taking damage.
        /// </summary>
        public void ApplyHurtStretch()
        {
            ApplyStretch(hurtStretch);
        }

        /// <summary>
        /// Triggers vertical stretch for leap launch.
        /// </summary>
        public void ApplyLeapStretch()
        {
            ApplyStretch(leapStretch);
        }

        /// <summary>
        /// Applies stretch with explicit settings struct/class.
        /// </summary>
        public void ApplyStretch(StretchSettings settings)
        {
            if (settings == null) return;
            ApplyStretch(settings.targetScale, settings.duration, settings.curve);
        }

        /// <summary>
        /// Highly versatile, decoupled stretch function compatible with ANY case:
        /// Specify targetScaleMultiplier (e.g. (1.3, 0.7)), duration in seconds, and an optional animation curve.
        /// </summary>
        public void ApplyStretch(Vector2 targetScaleMultiplier, float duration, AnimationCurve customCurve = null)
        {
            if (!enableStretch || duration <= 0f) return;

            EnsureBaseScale();

            currentTargetStretch = targetScaleMultiplier;
            currentStretchDuration = duration;
            currentStretchCurve = customCurve ?? StretchSettings.CreateDefaultDecayCurve();
            stretchTimer = 0f;
            isStretchActive = true;
        }

        /// <summary>
        /// Resets active stretch immediately back to base scale.
        /// </summary>
        public void ResetStretch()
        {
            EnsureBaseScale();
            isStretchActive = false;
            stretchTimer = 0f;
            transform.localScale = baseScale;
        }

        private void UpdateStretch()
        {
            EnsureBaseScale();

            if (!enableStretch) return;

            if (movement != null && movement.IsDartWindup)
            {
                isStretchActive = false;
                float windupProgress = movement.DartWindupProgress;
                float windupIntensity = chargedWindupCurve != null ? chargedWindupCurve.Evaluate(windupProgress) : windupProgress;
                Vector2 windupScale = Vector2.LerpUnclamped(Vector2.one, chargedWindupScale, windupIntensity);
                transform.localScale = new Vector3(baseScale.x * windupScale.x, baseScale.y * windupScale.y, baseScale.z);
                return;
            }

            if (!isStretchActive) return;

            stretchTimer += Time.deltaTime;
            float progress = currentStretchDuration > 0f ? Mathf.Clamp01(stretchTimer / currentStretchDuration) : 1f;

            float intensity = currentStretchCurve != null ? currentStretchCurve.Evaluate(progress) : (1f - progress);

            Vector2 scaleMultiplier = Vector2.LerpUnclamped(Vector2.one, currentTargetStretch, intensity);
            transform.localScale = new Vector3(baseScale.x * scaleMultiplier.x, baseScale.y * scaleMultiplier.y, baseScale.z);

            if (progress >= 1f)
            {
                isStretchActive = false;
                transform.localScale = baseScale;
            }
        }

        private void UpdateDartMovementFeedback(bool isDarting)
        {
            if (enableDartGlow)
            {
                if (isDarting)
                    EnsureDartGlow();
                if (dartGlowObject != null)
                {
                    dartGlowObject.transform.position = transform.position;
                    dartGlowObject.transform.localScale = Vector3.one * dartGlowSize;
                    float targetAlpha = isDarting ? dartGlowAlpha : 0f;
                    currentDartGlowAlpha = Mathf.MoveTowards(currentDartGlowAlpha, targetAlpha, dartGlowFadeSpeed * Time.deltaTime);
                    Color color = Color.white;
                    color.a = currentDartGlowAlpha;
                    dartGlowRenderer.color = color;
                    dartGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
                    dartGlowRenderer.sortingOrder = spriteRenderer.sortingOrder - 2;
                }
            }
            else if (dartGlowObject != null)
            {
                DestroyDartGlow();
            }

            if (!enableDartAfterimages || !isDarting || spriteRenderer == null)
            {
                nextDartAfterimageTime = 0f;
                return;
            }

            if (Time.time < nextDartAfterimageTime) return;
            SpawnDartAfterimage();
            nextDartAfterimageTime = Time.time + dartAfterimageInterval;
        }

        private void SpawnDartAfterimage()
        {
            var ghost = new GameObject("Koi Dart Afterimage");
            ghost.transform.position = transform.position;
            ghost.transform.rotation = transform.rotation;
            ghost.transform.localScale = transform.lossyScale;

            var ghostRenderer = ghost.AddComponent<SpriteRenderer>();
            ghostRenderer.sprite = spriteRenderer.sprite;
            ghostRenderer.flipX = spriteRenderer.flipX;
            ghostRenderer.flipY = spriteRenderer.flipY;
            ghostRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
            ghostRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
            ghostRenderer.color = dartAfterimageColor;
            StartCoroutine(FadeDartAfterimage(ghostRenderer, dartAfterimageDuration));
        }

        private IEnumerator FadeDartAfterimage(SpriteRenderer ghostRenderer, float duration)
        {
            Color baseColor = ghostRenderer.color;
            float elapsed = 0f;
            while (elapsed < duration && ghostRenderer != null)
            {
                elapsed += Time.deltaTime;
                Color color = baseColor;
                color.a = baseColor.a * (1f - Mathf.Clamp01(elapsed / duration));
                ghostRenderer.color = color;
                yield return null;
            }

            if (ghostRenderer != null)
                Destroy(ghostRenderer.gameObject);
        }

        private void EnsureDartGlow()
        {
            if (dartGlowObject != null || spriteRenderer == null) return;
            if (dartGlowSprite == null) dartGlowSprite = CreateDartGlowSprite();

            dartGlowObject = new GameObject("Koi Dart Glow");
            dartGlowObject.layer = gameObject.layer;
            dartGlowObject.transform.position = transform.position;
            dartGlowRenderer = dartGlowObject.AddComponent<SpriteRenderer>();
            dartGlowRenderer.sprite = dartGlowSprite;
            dartGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
            dartGlowRenderer.sortingOrder = spriteRenderer.sortingOrder - 2;
            dartGlowRenderer.color = new Color(1f, 1f, 1f, 0f);
        }

        private void DestroyDartGlow()
        {
            if (dartGlowObject != null)
                Destroy(dartGlowObject);
            dartGlowObject = null;
            dartGlowRenderer = null;
            currentDartGlowAlpha = 0f;
        }

        private void PlayStaminaRecoveryFlash()
        {
            if (spriteRenderer == null || staminaRecoveryFlashDuration <= 0f) return;
            StopStaminaRecoveryFlash();

            staminaRecoveryFlashObject = new GameObject("Koi Stamina Recovery Flash");
            staminaRecoveryFlashObject.transform.position = transform.position;
            var renderer = staminaRecoveryFlashObject.AddComponent<SpriteRenderer>();
            renderer.sprite = dartGlowSprite != null ? dartGlowSprite : (dartGlowSprite = CreateDartGlowSprite());
            renderer.sortingLayerID = spriteRenderer.sortingLayerID;
            renderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            staminaRecoveryFlashCoroutine = StartCoroutine(AnimateStaminaRecoveryFlash(renderer));
        }

        private IEnumerator AnimateStaminaRecoveryFlash(SpriteRenderer renderer)
        {
            float elapsed = 0f;
            while (elapsed < staminaRecoveryFlashDuration && renderer != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / staminaRecoveryFlashDuration);
                var flashTransform = renderer.transform;
                flashTransform.position = transform.position;
                float size = Mathf.Lerp(dartGlowSize, staminaRecoveryFlashSize, t);
                flashTransform.localScale = Vector3.one * size;

                Color color = staminaRecoveryFlashColor;
                color.a *= staminaRecoveryFlashAlpha * (1f - t);
                renderer.color = color;
                yield return null;
            }

            if (renderer != null)
                Destroy(renderer.gameObject);
            staminaRecoveryFlashObject = null;
            staminaRecoveryFlashCoroutine = null;
        }

        private void StopStaminaRecoveryFlash()
        {
            if (staminaRecoveryFlashCoroutine != null)
                StopCoroutine(staminaRecoveryFlashCoroutine);
            if (staminaRecoveryFlashObject != null)
                Destroy(staminaRecoveryFlashObject);
            staminaRecoveryFlashCoroutine = null;
            staminaRecoveryFlashObject = null;
        }

        private static Sprite CreateDartGlowSprite()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Koi Dart Glow Texture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxDistance = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center) / maxDistance;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2f) * 0.65f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = "Koi Dart Glow";
            return sprite;
        }

        private void InitializeDefaultCurves()
        {
            if (landingStretch == null) landingStretch = new StretchSettings(new Vector2(1.28f, 0.72f), 0.18f);
            if (landingStretch.curve == null || landingStretch.curve.length == 0)
                landingStretch.curve = StretchSettings.CreateLandingSquashCurve();

            if (dartStretch == null) dartStretch = new StretchSettings(new Vector2(0.78f, 1.35f), 0.22f);
            if (dartStretch.curve == null || dartStretch.curve.length == 0)
                dartStretch.curve = StretchSettings.CreateDefaultDecayCurve();

            if (stompStretch == null) stompStretch = new StretchSettings(new Vector2(0.78f, 1.35f), 0.22f);
            if (stompStretch.curve == null || stompStretch.curve.length == 0)
                stompStretch.curve = StretchSettings.CreateDefaultDecayCurve();

            if (ceilingBumpStretch == null) ceilingBumpStretch = new StretchSettings(new Vector2(1.25f, 0.75f), 0.18f);
            if (ceilingBumpStretch.curve == null || ceilingBumpStretch.curve.length == 0)
                ceilingBumpStretch.curve = StretchSettings.CreateLandingSquashCurve();

            if (hurtStretch == null) hurtStretch = new StretchSettings(new Vector2(1.35f, 1.35f), 0.35f);
            if (hurtStretch.curve == null || hurtStretch.curve.length == 0)
                hurtStretch.curve = StretchSettings.CreateHurtPulseCurve();

            if (leapStretch == null) leapStretch = new StretchSettings(new Vector2(0.82f, 1.35f), 0.35f);
            if (leapStretch.curve == null || leapStretch.curve.length == 0)
                leapStretch.curve = StretchSettings.CreateDefaultDecayCurve();
        }

        #endregion

        public void SetSwimFrames(Sprite[] frames)
        {
            swimFrames = frames;
            currentFrameIndex = 0;
            frameTimer = 0f;
        }

        public void SetLeapFrames(Sprite[] frames)
        {
            leapFrames = frames;
            currentLeapFrameIndex = 0;
            leapFrameTimer = 0f;
        }

        public void SetCrawlFrames(Sprite[] frames)
        {
            crawlFrames = frames;
            currentCrawlFrameIndex = 0;
            crawlFrameTimer = 0f;
        }

        public void SetStunFrames(Sprite[] frames)
        {
            stunFrames = frames;
            currentStunFrameIndex = 0;
            stunFrameTimer = 0f;
        }
    }

    public enum StretchPreset
    {
        Landing,
        Dart,
        Hurt,
        Leap,
        Stomp,
        CeilingBump
    }

    [System.Serializable]
    public class StretchSettings
    {
        [Tooltip("Target scale multiplier relative to base scale (e.g. X: 1.28, Y: 0.72 for landing squash)")]
        public Vector2 targetScale = Vector2.one;

        [Tooltip("Total duration of the stretch & recovery in seconds")]
        public float duration = 0.2f;

        [Tooltip("Curve mapping normalized time (0 to 1) to stretch intensity (1 = full targetScale, 0 = back to base scale)")]
        public AnimationCurve curve;

        public StretchSettings()
        {
            targetScale = Vector2.one;
            duration = 0.2f;
            curve = CreateDefaultDecayCurve();
        }

        public StretchSettings(Vector2 targetScale, float duration, AnimationCurve curve = null)
        {
            this.targetScale = targetScale;
            this.duration = duration;
            this.curve = curve ?? CreateDefaultDecayCurve();
        }

        public static AnimationCurve CreateDefaultDecayCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1f, -2.5f, -2.5f),
                new Keyframe(0.6f, 0.12f, -0.4f, -0.4f),
                new Keyframe(1f, 0f, 0f, 0f)
            );
        }

        public static AnimationCurve CreateLandingSquashCurve()
        {
            // Impact squash with subtle spring rebound before settling
            return new AnimationCurve(
                new Keyframe(0f, 1f, -1.5f, -1.5f),
                new Keyframe(0.45f, 0.1f, -1.0f, -1.0f),
                new Keyframe(0.75f, -0.08f, 0.3f, 0.3f),
                new Keyframe(1f, 0f, 0f, 0f)
            );
        }

        public static AnimationCurve CreateHurtPulseCurve()
        {
            // Impact wave: rapid expansion to peak, oscillation, then settling
            return new AnimationCurve(
                new Keyframe(0f, 0.2f, 4f, 4f),
                new Keyframe(0.2f, 1f, 0f, 0f),
                new Keyframe(0.55f, -0.15f, -0.8f, -0.8f),
                new Keyframe(0.8f, 0.05f, 0.2f, 0.2f),
                new Keyframe(1f, 0f, 0f, 0f)
            );
        }
    }
}
