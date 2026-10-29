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
* **Ground Walking**: A/D steering uses `steerSpeed`, `steerSmoothFactor`, and `groundSteerMult` only when `CanWalk` is true (grounded, outside Dart/Leap/phase recovery/hurt/stun/bump). A/D never affects aim or airborne motion. Passive horizontal slowdown applies outside active bursts.
* **Directional Aim**: `KoiAim2D` reads cursor world direction or controller left stick, normalizes after the stick deadzone, and clamps to 0–180° (right/up/left). Neutral or directly-down input retains the last valid aim. `ActionDirection` locks at launch. `KoiAimIndicator` uses `Direction_Arrow.png` independently of body spin/stretch.
* **Universal Retained Facing Direction**:
  * Tracked as `facingDir` (`1` = right, `-1` = left).
  * Retained even when standing still or falling vertically without input.
  * **Locked State**: Facing direction is strictly locked when `isHurt`, `isStunned`, or while `health.IsInvincible` is active, preventing accidental direction flips during damage recovery.
* **Precision Controls**:
  * Coyote time window (`coyoteTime = 0.10s`).
  * Input buffering for jumps/darts (`dartBufferTime = 0.12s`).
  * **Ceiling Bump & Hit-Stop Mechanics**:
    * Currently disabled for directional-control testing (`enableBumping = false`). Impacts do not end Dart/Leap, erase action momentum, apply recoil, or emit bump feedback. Physics still blocks passage through solids and allows sliding along them; action timers/hold rules continue normally. Script bounds limit actual movement without changing action momentum. Existing settings remain available to re-enable in the Inspector.
    * Hit-stop hang duration (`bumpHangDuration`, currently 0.11s on the player prefab) buffers vertical momentum against ceilings/blocks (`velocity.y = 0f`), canceling darts and temporarily bypassing gravity acceleration to eliminate unnatural instant snaps when bumping is enabled.
    * After the hang expires, layer-specific downward recoil (`pendingRecoil`) smoothly takes effect.
    * Bumping triggers `OnCeilingBumped` event and optional `bumpSfx`.
    * Tracked via `movement.IsBumping`.
  * Camera horizontal boundary clamping.
* **Camera shake**: [`KoiCameraShake.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Camera/KoiCameraShake.cs) applies position-only Perlin-noise offset from accumulated trauma. Automatic shake occurs only on confirmed enemy/destructible kills (via `KoiMovement.OnAttackHit`, emitted once by `EnemyBase` attack resolution) and actual player damage. Dart/Leap launch, empty bounces, and harmless contact do not shake. `hitTrauma` controls successful-hit strength (migrated from `stompTrauma`); `damageTrauma` controls incoming-damage strength. The component removes its previous offset before camera follow updates, so shake decays back to the normal tracked position and never rotates the camera.

### 2.2 Dart & Leap Actions
* **Dart**: Aimed burst with tap/hold duration, locked launch direction, and no world gravity while active. A calibrated scalar speed profile (`dartProfileDeceleration`) preserves the previous vertical tap/hold travel. The final release step remains attack-active through physics callbacks. Player collider sweeps resolve Dart enemies through `EnemyBase.TryResolvePlayerContact` and stop at blocking terrain.
* **Leap**: Aimed burst at `leapBoostPower` for `leapDuration`, with locked direction and no world gravity. Passes soft terrain while Border/SolidObstacle remain solid. Natural action exit retains momentum and resumes gravity/passive horizontal slowdown.
* **Phase Recovery**: `IsPhasing` includes active Leap and bounded terrain-exit recovery. After propulsion ends, gravity resumes; full-collider penetration checks delay collision restoration until clear. Recovery validates a previous safe position or searches locally; if no safe position exists, it retries while retaining exclusions rather than restoring collisions inside terrain. Health and enemy safe-passage rules recognize this state.
* **Current Cost**: `KoiStamina.TryConsumeLeap()` currently delegates to `TryConsumeDart()`; both consume one charge. This control migration preserves the current charge capacity and costs.

### 2.3 Stamina & Charge Economy ([`KoiStamina.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiStamina.cs))
* Charge capacity is serialized on `KoiStamina` (`maxCharges`; current default 3).
* Current implementation consumes one charge for either Dart or Leap.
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

### 2.6 Enemy Types, Contact Rules, and Point Drops
* `EnemyBase` is the shared health, contact, stomp, dart-kill, collider, and SFX implementation. It exposes a one-shot `Killed` event after the enemy is marked dead and its colliders are disabled.
* Four configured enemy variants are available:
  * `StompPatrolEnemy`: patrols left/right and dies to a valid stomp.
  * `StompChasingEnemy`: follows the player in X and Y and dies to a valid stomp.
  * `DartPatrolEnemy`: patrols left/right and dies only while the player is `IsDarting`; it cannot be stomped and does not bounce or refill stamina when killed.
  * `DartChasingEnemy`: follows the player in X and Y and dies only while the player is `IsDarting`.
* Leap/phase passage remains safe through both enemy kill methods. A non-dart contact with a Dart enemy damages the player; a valid stomp is the only kill route for Stomp enemies.
* `EnemyPointDrop` is attached to the enemy prefabs. Its `pointValue` controls whether a kill drops an orb (`0` disables the drop), and it spawns one [`PointOrb`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Points/PointOrb.cs) per kill.
* `DestructibleObject` (`Assets/Prefabs/Destructibles/DestructibleObject.prefab`) is a stationary, harmless target on the `Enemy` layer with a trigger collider. It accepts either Dart or a valid stomp through `EnemyKillMethod.StompOrDart` and the shared `EnemyBase.TryResolvePlayerContact` path. Both attacks emit the existing one-shot `Killed` event and drop points through `EnemyPointDrop`; only stomping bounces the player and refills stamina. Ordinary contact has no effect, and Leap/phase recovery passes safely. `CanBeDarted` controls inclusion in player Dart sweeps. The orange square on its `Body` child is a replaceable placeholder visual.

### 2.7 Chunk-Based Procedural Waterfall Generation ([`LevelChunk.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/LevelChunk.cs), [`WaterfallGenerator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/WaterfallGenerator.cs))
* **Bottom-Up Upstream Ascent**: Stages progress vertically along $+Y$, stacking a configurable number of chunks. The current `StageConfig_Stage1` asset uses 10 chunks; the generator accepts any valid configuration with at least two chunks.
* **Strict Anchor Alignment Formula**:
  * Each chunk prefab root has an `Entry` child at local `(0, 0, 0)` and an `Exit` child at local `(0, 15, 0)` ($height = 15$ units, playable width $X \in [-3.0, +3.0]$, total width 6 units).
  * Because `Entry` is at local `(0, 0, 0)`, Chunk $N+1$'s root transform is positioned directly at Chunk $N$'s `Exit.position` (`chunkNext.transform.position = chunkPrev.ExitPosition`), guaranteeing exact alignment without offset math.
* **ScriptableObject Architecture**:
  * [`ChunkDataSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/ChunkDataSO.cs): Classifies chunk prefabs into categories (`Start`, `Standard`, `Challenge`, `Rest`, `Summit`), assigns difficulty (1–5), selection weight, slot constraints (`minStageIndex`–`maxStageIndex`), and consecutive spawn caps.
  * [`StageConfigSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/StageConfigSO.cs): Defines the stage composition with start, middle, and summit pools for the configured chunk count.
* **Continuous Outer Borders**: Continuous border walls (`BorderLeft`, `BorderRight`) automatically scale across the generated stage height, while chunks contain internal platforms, hazards, and ledges.
* **Editor Tooling & Visual Feedback**: Custom inspector ([`WaterfallGeneratorEditor.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/Editor/WaterfallGeneratorEditor.cs)) provides one-click **Generate Stage** and **Clear Stage** buttons. Scene view gizmos display green Entry spheres, red Exit spheres, cyan flow vectors, and yellow playable boundaries ($6.0 \times 15.0$).

### 2.8 Level and Stage Transition
* `RunConfigSO` defines two levels with three stages each. The current default asset reuses `StageConfig_Stage1` in all six slots; each stage's chunk count remains configurable and the current asset uses 10 chunks.
* `LevelTransitionController` owns progression from 1-1 through 2-3. `StageExitTrigger` is part of `Chunk_End_Summit` and uses explicit collider overlap so a Leap can complete a stage even when trigger callbacks are excluded.
* A same-scene transition fades to black, suspends player simulation/input, regenerates the configured number of chunks, resets the player and camera, refills stamina, then fades in. Health carries across normal transitions.
* Clearing 2-3 shows the `Run Complete` overlay and a Restart button. Restart returns to 1-1 with restored health and stamina.

### 2.9 Point System
* [`PointSystem.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Points/PointSystem.cs) owns a run-scoped [`PointWallet`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Points/PointWallet.cs). Points reset at the start of 1-1 and persist across normal stage transitions and the six-stage run. The wallet exposes `TrySpend` for the future shop.
* [`PointOrb.prefab`](file:///f:/Unity/Projects/ProjectKoi/Assets/VFX/PointOrb.prefab) uses a dynamic Rigidbody2D with zero Unity gravity and a CircleCollider2D. It collides with `Ground`, `Border`, and `SolidObstacle` while loose, scatters from the enemy death position, then disables its collider and accelerates toward the player after a delay once suction begins, allowing the attracted orb to pass through obstacles.
* [`PointCollector.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Points/PointCollector.cs) is attached to `KoiPlayer`. The Inspector controls attraction range and collection range. Current defaults are 2.5 and 0.18 units; the orb controls attraction delay, gravity, acceleration, and maximum attraction speed.
* Orb scale is `2.5 + (pointValue - 1) * 0.25`, so higher-value drops are visibly larger. [`PointHUD.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/UI/PointHUD.cs) displays the current balance in the top-right of the existing Canvas.

---

### 2.10 Combo Counter
* `KoiComboCounter` is attached to `KoiPlayer.prefab`. It starts at zero and adds one for each confirmed enemy kill or destructible destruction through `KoiMovement.OnAttackHit`, independently of point value. Existing one-shot contact resolution prevents duplicate counts.
* The combo continues through Dart, Leap, enemy stomps, and incoming damage. `KoiMovement.OnLanded` calls the public `ResetCombo()` method on landing on `Ground` or `SolidObstacle`. Reset currently only clears the count and publishes `CountChanged`; it grants no rewards or player-state changes.
* `ComboHUD` listens to `CountChanged` and displays `COMBO 0` at the top-center of the existing Canvas in `SampleScene`. Its reusable prefab is `Assets/Prefabs/UI/ComboHUD.prefab`. The UI refreshes from the current count when enabled.

### 2.11 Subrooms
* `SubroomController` owns explicit main-room/subroom references, paired `SubroomTrigger` doorways, fade transfer, combo landing-reset suppression, and stage-transition conflict guards. Doorway overlap is polled through explicit player-collider distance checks so Leap/trigger callback exclusions do not bypass it.
* `SubroomWorldPauseGroup` freezes only explicitly assigned participant behaviours, rigidbodies, and shader pause participants, preserving their prior enabled/simulated states. The linked waterfall shader pauses its `_RippleSpeed` property through `SubroomShaderPauseParticipant`. Player physics, stamina, action timers, health recovery, HUD, and Unity time remain active while a doorway or subroom is occupied.
* The subroom camera uses `KoiCameraController.LockPositionAt` with the room's explicit center anchor. Main-room follow is restored on return. Keyboard `E` and gamepad west/X confirm after a fresh release.
* `SubroomPromptHUD` shows `E / X ENTER ROOM` while a doorway decision is active. `SampleScene` contains the linked demonstration room and both return/entry anchors.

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
* `PointOrb`: Collectible point drops; physics collision is enabled only against `Ground`, `Border`, and `SolidObstacle`.

---

## 5. Directory Structure & Key Files
```
Assets/Scripts/
├── Audio/
│   ├── BGMManager.cs               # Music controller and crossfades
│   └── *.mp3 / *.wav               # SFX assets (jump, stomp, hurt, explosion)
├── Camera/
│   ├── KoiCameraController.cs      # Smooth 2D follow camera with deadzone and bounds
│   └── KoiCameraShake.cs           # Position-only trauma-based shake
├── Core/
│   ├── DamageInfo.cs               # Struct containing damage amount, knockback, source
│   ├── IDamageable.cs              # Interface for anything that takes damage
│   └── IStompable.cs               # Interface for enemies/objects that can be stomped
├── Player/
│   ├── KoiHealth.cs                # Health pool, damage handling, invincibility timer
│   ├── KoiMovement.cs              # Downwell physics, input handling, hurt/stun logic
│   ├── KoiSpriteAnimator.cs        # Frame animation, 360 twist, banking tilt, flip logic
│   ├── KoiStamina.cs               # 8-segment stamina charge pool and recharge triggers
│   ├── KoiComboCounter.cs          # Kill combo counter, reset on ground landing
│   └── KoiPlayer.prefab            # Main player prefab
├── Predators/
│   ├── EnemyBase.cs                # Base predator class with health, damage, collider management
│   ├── StaticEnemy.cs              # Stationary hazard/enemy
│   ├── ChasingEnemy.cs             # Pathing/tracking enemy
│   └── StompReceiver2D.cs          # Stomp hit detector (Single Point of Truth)
├── Points/
│   ├── PointWallet.cs               # Run-scoped balance and shop-facing spend API
│   ├── PointSystem.cs               # Orb spawning, cleanup, and stage/run lifecycle
│   ├── PointOrb.cs                   # Physics, attraction, collection, and scaling
│   ├── PointCollector.cs             # Player collection range and eligibility
│   └── EnemyPointDrop.cs             # Enemy death-to-orb bridge
├── UI/
│   ├── StaminaUIBar.cs               # HUD stamina segments renderer
│   ├── PointHUD.cs                   # Top-right point balance display
│   ├── ComboHUD.cs                   # Top-center combo counter display
│   └── StageTransitionView.cs        # Fade, cleared interstitial, and completion overlay
└── Waterfall/
    ├── ChunkDataSO.cs              # ScriptableObject defining chunk metadata & spawn rules
    ├── LevelChunk.cs               # Component on chunk prefabs with Entry (0,0) & Exit anchors
    ├── StageConfigSO.cs            # ScriptableObject defining configurable stage composition & pools
    ├── WaterfallGenerator.cs       # Procedural generator stacking configured chunks bottom-to-up
    ├── RunConfigSO.cs              # Two-level, three-stage run definition
    ├── LevelTransitionController.cs # Stage progression and same-scene replacement
    └── Editor/
        └── WaterfallGeneratorEditor.cs # Inspector buttons (Generate / Clear Stage)
```

---

## 6. Development Rules & Best Practices
1. **Single Point of Truth**: Always avoid duplicate trigger checks between Player and Enemies to prevent physics race conditions.
2. **Decoupled Architecture**: Keep physics logic (`KoiMovement`), visual rendering (`KoiSpriteAnimator`), and health/state (`KoiHealth`) decoupled via C# events (`OnDamageTaken`, `OnInvincibilityStateChanged`, etc.).
3. **No Unity Default Gravity**: Always implement gravity in `KoiMovement` via `FixedUpdate` velocity manipulation to preserve tight Downwell feel.
4. **Event-driven lifecycle**: Keep stage transitions and enemy death integration on their existing events (`OnStageStarted`, `OnRunCompleted`, and `EnemyBase.Killed`) so point state has one owner and no duplicate trigger paths.
5. **Script Validation**: Always validate modified scripts using `validate_script` or check Unity console after changes.
