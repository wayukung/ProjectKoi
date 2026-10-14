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
        private bool isInvincibleBlinking;
        private float blinkTimer;

        // Decoupled rotation variables
        private float currentSteerTilt;
        private float currentLeapSpinSpeed;
        private float currentLeapTwist;
        private bool wasLeaping;
        private bool wasHurt;
        private bool wasGrounded;
        private bool wasDarting;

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
            if (health != null)
            {
                health.OnDamageTaken -= HandleDamageTaken;
                health.OnDamageTaken += HandleDamageTaken;
                health.OnInvincibilityStateChanged -= HandleInvincibilityChanged;
                health.OnInvincibilityStateChanged += HandleInvincibilityChanged;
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

            // --- 0. DAMAGE VISUAL TINT & BLINKING ---
            if (hitFlashTimer > 0f)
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
            bool isStunned = movement != null && movement.IsStunned;
            bool isSpinningState = isLeaping || (isHurt && !isStunned);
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

                bool shouldAnimate = isDarting || isMovingUp || isSteering;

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

            // --- 7. DECOUPLED SQUASH & STRETCH ANIMATION ---
            UpdateStretch();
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

            if (!enableStretch || !isStretchActive)
            {
                return;
            }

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
