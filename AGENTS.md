# Project Koi - Game Context & Architecture Guide

> **Note for AI Agents & New Chats**: This file serves as the definitive Single Source of Truth for the design, architecture, gameplay mechanics, and recent implementations in **Project Koi**. Read this first to get full context on the repository.

---

## 1. Game Overview
* **Title**: Project Koi
* **Engine**: Unity 2D (Unity 6 / 2022+ compatible, using modern Unity Input System and Physics2D)
* **Genre**: 2D Precision Vertical Action Platformer (Downwell-inspired aquatic mechanics)
* **Core Fantasy**: You control a nimble Koi fish navigating treacherous waterways and vertical waterfall, leaping upstream/downstream, dodging obstacles, stomping aquatic predators, and managing stamina charges.

---

## 2. Core Gameplay Mechanics

### 2.1 Asymmetric Downwell Gravity & Movement ([`KoiMovement.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiMovement.cs))
* **Custom Physics**: Built without Unity's standard `gravityScale` (set to `0f`). Gravity is manually calculated in `FixedUpdate` with custom asymmetrical curves (`baseGravity`, `fallGravityMult`, `maxFallSpeed`).
* **Horizontal Steering**: Responsive air/ground steering with smooth interpolation (`steerSpeed`, `steerSmoothFactor`). Steering multipliers adjust responsiveness per state (`groundSteerMult`, `leapSteerMult`, `hurtSteerMult`).
* **Universal Retained Facing Direction**:
  * Tracked as `facingDir` (`1` = right, `-1` = left).
  * Retained even when standing still or falling vertically without input.
  * **Locked State**: Facing direction is strictly locked when `isHurt`, `isStunned`, or while `health.IsInvincible` is active, preventing accidental direction flips during damage recovery.
* **Precision Controls**:
  * Coyote time window (`coyoteTime = 0.10s`).
  * Input buffering for jumps/darts (`dartBufferTime = 0.12s`).
  * **Ceiling Bump & Hit-Stop Mechanics**:
    * Hit-stop hang duration (`bumpHangDuration = 0.08s`) buffers vertical momentum against ceilings/blocks (`velocity.y = 0f`), canceling darts and temporarily bypassing gravity acceleration to eliminate unnatural instant snaps.
    * After the hang expires, layer-specific downward recoil (`pendingRecoil`) smoothly takes effect.
    * Bumping triggers `OnCeilingBumped` event and optional `bumpSfx`.
    * Tracked via `movement.IsBumping`.
  * Camera horizontal boundary clamping.

### 2.2 Dart & Leap Actions
* **Dart**: Quick, snappy vertical boost (`dartBoostPower`) consuming 1 stamina charge. Used for mid-air adjustments and rapid ascent.
* **Leap**: High-power vertical burst (`leapBoostPower`) consuming 2 stamina charges. While leaping, the player phases through soft terrain (`phaseThroughLayer`, e.g., waterfalls/currents) while still colliding with solid obstacles (`solidLayers`).

### 2.3 Stamina & Charge Economy ([`KoiStamina.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiStamina.cs))
* Fixed charge pool (`maxStamina = 8`).
* Consumed by Darts (1) and Leaps (2).
* **Refill Mechanics**: Refills to full instantly upon:
  1. Touching the ground (`isGrounded` on `Ground` or `SolidObstacle` layers).
  2. Successfully stomping/bouncing on an enemy (`IStompable`).
* Synchronized with UI via [`StaminaUIBar.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/UI/StaminaUIBar.cs).

### 2.4 Stomp & Bounce Mechanics ([`IStompable.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Core/IStompable.cs), [`StompReceiver2D.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Predators/StompReceiver2D.cs))
* Stomps occur when the player impacts an enemy from above, or an enemy moves into the player from below:
  * Evaluated via `EnemyBase.IsValidStomp(player)`: player is not hurt/dead, downward or neutral vertical velocity (`vel.y <= maxUpwardStompVelocity`), and player's feet/bottom are vertically above the enemy's center (`playerBottom >= enemyCenterY - 0.05f`).
  * **Airborne & Grounded Compatibility**: Works when the player lands on an enemy from above while airborne, **and** when the player is grounded and an enemy rises/swims into the player from below.
  * **Side-Collision Protection**: Horizontal collisions on the same ground level (e.g. crawling into an enemy) fail the vertical test because the player's feet are at the enemy's base, correctly dealing contact damage to the player instead of falsely stomping.
  * Damages or instantly destroys the enemy.
  * Launches the Koi upward with `bouncePower`.
  * Instantly refills all stamina charges.
  * Plays dedicated stomp SFX with pitch variation.
* **Single Point of Truth (Race Condition Elimination)**:
  * Stomp detection is evaluated before contact damage.
  * When an enemy is stomped, its colliders are immediately disabled (`colliders[i].enabled = false`) in the same physics step to prevent double-damage/mutual-kill bugs.

### 2.5 Hurt & Landing Recovery States
* **Damage Taken**:
  * Upward fling impulse (`hurtUpwardImpulse`) and horizontal recoil away from damage source (`hurtHorizontalRecoil`).
  * While hurt in mid-air, continuous spin rotation and asymmetrical sine-wave body scaling are applied (`hurtScaleAmplitude`, `hurtScaleUpTime`).
  * **Immediate Normal Reset on Ground Landing**: Touching the ground immediately terminates the hurt state (`EndHurt()`), removing all hurt locks and stun. The Koi instantly returns to the normal grounded crawling/idle state with full control.
  * **Persistent Invincibility**: Invincibility frames (`KoiHealth.IsInvincible`, `invincibilityTimer = 1.8s`) persist independently after landing, continuing alpha blinking and damage immunity.

### 2.6 Chunk-Based Procedural Waterfall Generation ([`LevelChunk.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/LevelChunk.cs), [`WaterfallGenerator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/WaterfallGenerator.cs))
* **Bottom-Up Upstream Ascent**: Stages progress vertically along $+Y$, stacking 10 chunks sequentially ($N = 0 \dots 9$, total height $150$ units).
* **Strict Anchor Alignment Formula**:
  * Each chunk prefab root has an `Entry` child at local `(0, 0, 0)` and an `Exit` child at local `(0, 15, 0)` ($height = 15$ units, playable width $X \in [-3.0, +3.0]$, total width 6 units).
  * Because `Entry` is at local `(0, 0, 0)`, Chunk $N+1$'s root transform is positioned directly at Chunk $N$'s `Exit.position` (`chunkNext.transform.position = chunkPrev.ExitPosition`), guaranteeing exact alignment without offset math.
* **ScriptableObject Architecture**:
  * [`ChunkDataSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/ChunkDataSO.cs): Classifies chunk prefabs into categories (`Start`, `Standard`, `Challenge`, `Rest`, `Summit`), assigns difficulty (1–5), selection weight, slot constraints (`minStageIndex`–`maxStageIndex`), and consecutive spawn caps.
  * [`StageConfigSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/StageConfigSO.cs): Defines the stage composition with `startChunkPool` (Slot 0), `middleChunkPool` (Slots 1–8), and `endChunkPool` (Slot 9 Summit).
* **Continuous Outer Borders**: Continuous border walls (`BorderLeft`, `BorderRight`) automatically scale across the entire $150$-unit stage height, while chunks contain internal platforms, hazards, and ledges.
* **Editor Tooling & Visual Feedback**: Custom inspector ([`WaterfallGeneratorEditor.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/Editor/WaterfallGeneratorEditor.cs)) provides one-click **Generate Stage** and **Clear Stage** buttons. Scene view gizmos display green Entry spheres, red Exit spheres, cyan flow vectors, and yellow playable boundaries ($6.0 \times 15.0$).

---

## 3. Visual & Animation Architecture ([`KoiSpriteAnimator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiSpriteAnimator.cs))

* **Sprite Sheets**:
  * Swim frames (`KoiSwimming.png`)
  * Crawl frames (`KoiCrawling.png`)
  * Leap frames (`KoiLeaping.png`)
  * Stun frames (fallback to crawl/swim base frame if not set)
* **Rotations & Tilts**:
  * **Air Steering Tilt**: Decoupled $\pm 20^\circ$ banking tilt when steering left/right in air (disabled during hurt).
  * **360 Continuous Spin**: Continuous full rotation during Leaping and airborne Hurt states.
  * **Vertical Flip on Descent**: Flips `spriteRenderer.flipY = true` when falling (`vel.y < -0.1f`), suppressed during hurt and during ceiling bumps (`movement.IsBumping`).
  * **Invincibility Blinking**: High-frequency alpha flashing during iframe recovery.
  * **Dynamic Order in Layer**: KoiBody's `sortingOrder` dynamically elevates to `3` during **Grounded (Idle & Crawling)**, **Leaping**, and **Hurt** states (default `1` during airborne swimming/falling).
* **Decoupled Squash & Stretch System**:
  * Purely managed by `KoiSpriteAnimator` to keep physics and visual deformation decoupled.
  * Multiplies against `baseScale` (`(7, 7, 7)` on `KoiBody`) using configured `StretchSettings` (target scale multiplier, duration, and animation curve).
  * **Automatic Triggers**:
    * **Darting** (`dartStretch`: snappy forward burst `(0.78f, 1.35f)`, `0.22s`)
    * **Stomping** (`stompStretch`: matching forward burst `(0.78f, 1.35f)`, `0.22s`)
    * **Ceiling Bump** (`ceilingBumpStretch`: bonk squash `(1.25f, 0.75f)`, `0.18s`)
  * Landing, leaping, and hurt states do not trigger stretch (leaping and hurt retain their dedicated sine/asymmetrical scale dynamics in [`KoiMovement.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiMovement.cs)).
  * **Versatile External API**:
    * `ApplyStretch(StretchPreset preset)`
    * `ApplyDartStretch()`, `ApplyStompStretch()`, `ApplyCeilingBumpStretch()`, `ApplyLandingStretch()`, `ApplyHurtStretch()`, `ApplyLeapStretch()`
    * `ApplyStretch(Vector2 targetScaleMultiplier, float duration, AnimationCurve customCurve = null)`
    * `ApplyStretch(StretchSettings settings)`
    * `ResetStretch()`
  * **Event Driven**: Subscribed to `movement.OnDartStarted`, `movement.OnStomped`, and `movement.OnCeilingBumped`.

---

## 4. Layer & Collision Matrix Conventions
* `Ground`: Walkable terrain and platforms.
* `SolidObstacle`: Destructible or solid hazard obstacles (recharges stamina when landed upon).
* `Border`: Screen edge boundaries.
* `Water / PhaseThrough`: Currents and waterfalls passable during Leaps.
* `Enemy`: Predators (`EnemyBase`, `StaticEnemy`, `ChasingEnemy`).
* `Player`: Player character prefab (`KoiPlayer.prefab`).

---

## 5. Directory Structure & Key Files
```
Assets/Scripts/
├── Audio/
│   ├── BGMManager.cs               # Music controller and crossfades
│   └── *.mp3 / *.wav               # SFX assets (jump, stomp, hurt, explosion)
├── Camera/
│   └── KoiCameraController.cs      # Smooth 2D follow camera with deadzone and lookahead
├── Core/
│   ├── DamageInfo.cs               # Struct containing damage amount, knockback, source
│   ├── IDamageable.cs              # Interface for anything that takes damage
│   └── IStompable.cs               # Interface for enemies/objects that can be stomped
├── Player/
│   ├── KoiHealth.cs                # Health pool, damage handling, invincibility timer
│   ├── KoiMovement.cs              # Downwell physics, input handling, hurt/stun logic
│   ├── KoiSpriteAnimator.cs        # Frame animation, 360 twist, banking tilt, flip logic
│   ├── KoiStamina.cs               # 8-segment stamina charge pool and recharge triggers
│   └── KoiPlayer.prefab            # Main player prefab
├── Predators/
│   ├── EnemyBase.cs                # Base predator class with health, damage, collider management
│   ├── StaticEnemy.cs              # Stationary hazard/enemy
│   ├── ChasingEnemy.cs             # Pathing/tracking enemy
│   └── StompReceiver2D.cs          # Stomp hit detector (Single Point of Truth)
├── UI/
│   └── StaminaUIBar.cs             # HUD stamina segments renderer
└── Waterfall/
    ├── ChunkDataSO.cs              # ScriptableObject defining chunk metadata & spawn rules
    ├── LevelChunk.cs               # Component on chunk prefabs with Entry (0,0) & Exit anchors
    ├── StageConfigSO.cs            # ScriptableObject defining 10-chunk stage composition & pools
    ├── WaterfallGenerator.cs       # Procedural generator stacking 10 chunks bottom-to-up
    └── Editor/
        └── WaterfallGeneratorEditor.cs # Inspector buttons (Generate / Clear Stage)
```

---

## 6. Development Rules & Best Practices
1. **Single Point of Truth**: Always avoid duplicate trigger checks between Player and Enemies to prevent physics race conditions.
2. **Decoupled Architecture**: Keep physics logic (`KoiMovement`), visual rendering (`KoiSpriteAnimator`), and health/state (`KoiHealth`) decoupled via C# events (`OnDamageTaken`, `OnInvincibilityStateChanged`, etc.).
3. **No Unity Default Gravity**: Always implement gravity in `KoiMovement` via `FixedUpdate` velocity manipulation to preserve tight Downwell feel.
4. **Script Validation**: Always validate modified scripts using `validate_script` or check Unity console after changes.
