# Project Koi - Game Architecture & Context

> Complete documentation of the mechanics, systems, physics, and gameplay loop of **Project Koi**.

See full agent instructions and technical breakdown in [AGENTS.md](file:///f:/Unity/Projects/ProjectKoi/AGENTS.md).

---

## High-Level Summary
**Project Koi** is a 2D vertical action game inspired by Downwell. Players control a Koi fish navigating a vertical waterfall with cursor/stick-aimed Darts and Leaps, A/D ground walking, stamina management, and enemy stomping.

### Key Systems
1. **Movement & Physics** ([`KoiMovement.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiMovement.cs)):
   - Manual asymmetrical gravity (rising vs falling speeds).
   - A/D ground walking only outside actions and recovery; no airborne steering. Cursor/left stick selects normalized upper-hemisphere aim, locked at action launch.
   - No gravity or drag during active Dart/Leap; momentum, custom gravity, and passive horizontal slowdown resume afterward.
   - Directional collider sweeps block terrain and resolve fast Dart enemy contacts through the shared enemy resolver.
   - Retained universal facing direction (locked during hurt/stun/invincibility).
   - Coyote time and input buffering.
   - Collision hit-stop/recoil is currently disabled via `enableBumping = false`. Blocking impacts preserve Dart/Leap state, timers, and action momentum; solid physics prevents penetration and allows wall sliding. Gravity resumes only when the action normally ends. Existing bump settings remain available for later tuning.
   - `KoiCameraController` follows the player with separate vertical smoothing, fall catch-up, horizontal bounds, and explicit lock/snap methods used by transitions. `KoiCameraShake` adds position-only trauma-based shake and removes its previous offset before camera tracking, so the camera returns to its normal position without rotation.
2. **Abilities & Economy** ([`KoiStamina.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiStamina.cs)):
   - Serialized discrete charges (current default 3); both actions currently consume one charge through the existing stamina API.
   - Dart: directional tap/hold burst calibrated to legacy vertical travel, with contact protection through its final travel step.
   - Leap: directional timed burst that phases through soft terrain; full-collider phase recovery restores collision safely and keeps enemy immunity consistent.
   - Instant refill upon touching ground or stomping enemies.
3. **Combat & Stomp System** ([`IStompable.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Core/IStompable.cs), [`EnemyBase.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Predators/EnemyBase.cs), [`StompReceiver2D.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Predators/StompReceiver2D.cs)):
   - Single point of truth stomp detection: landing on enemies from above (airborne) or having an enemy collide from below (grounded or airborne) deals damage, launches player upwards (`bouncePower`), refills stamina, and immediately disables enemy colliders to eliminate race condition damage. Horizontal collisions on the same ground level correctly deal contact damage to the player instead of false-stomping.
   - The four configured variants are `StompPatrolEnemy`, `StompChasingEnemy`, `DartPatrolEnemy`, and `DartChasingEnemy`. Patrol variants reverse at their patrol limits and solid terrain; chasing variants follow the player in both X and Y. Dart variants can only be killed while `KoiMovement.IsDarting`, cannot be stomped, and do not trigger stomp bounce or stamina refill. Leap/phase passage remains safe through both methods.
   - `EnemyBase.Killed` is emitted once after death state and colliders are committed, allowing `EnemyPointDrop` to spawn one point orb per kill.
4. **Visuals & Animation** ([`KoiSpriteAnimator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiSpriteAnimator.cs)):
   - Multi-state frame animation (Swim, Crawl, Leap, Stun).
   - Banking steer tilt in mid-air.
   - Active bursts align to their locked direction; the supplied Direction_Arrow.png displays live next-shot aim independently of KoiBody spin/stretch.
   - Full 360-degree twist during Leaps and airborne Hurt.
   - Vertical descent flip (suppressed while hurt and during ceiling bumps).
   - Invincibility blinking.
   - Dynamic Order in Layer (switches to 3 during Grounded [Idle & Crawling], Leaping, and Hurt states; default 1).
   - Decoupled Squash & Stretch system: automatic stretch triggers on Dart boost, Stomping (forward elongation burst), and Ceiling Bumps (bonk squash), with customizable animation curves and versatile public API. Landing, leaping, and hurt do not trigger stretch; leaping and hurt retain their dedicated sine wave scaling in KoiMovement.
5. **Damage & Recovery** ([`KoiHealth.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiHealth.cs)):
   - Event-driven damage pipeline (`IDamageable`, `DamageInfo`).
   - Upward fling & horizontal recoil with mid-air hurt spin and body stretch.
   - Touching ground immediately resets hurt/stun to the normal grounded state with full crawling control.
   - Persistent invincibility frames (1.8s) remain active after landing with alpha blinking.
6. **Procedural Waterfall Generation** ([`LevelChunk.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/LevelChunk.cs), [`WaterfallGenerator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/WaterfallGenerator.cs), [`ChunkDataSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/ChunkDataSO.cs), [`StageConfigSO.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Waterfall/StageConfigSO.cs)):
   - Bottom-up vertical stage stacking with a configurable chunk count. The current `StageConfig_Stage1` asset uses 10 chunks at 15 units per chunk; the generator validates the required pools for the configured count.
   - Playable width clamped strictly within $[-3.0, +3.0]$ ($6.0$ units wide).
   - Zero-offset stacking: Each chunk prefab enforces `Entry` at local `(0, 0, 0)` and `Exit` at local `(0, 15, 0)`. Positioning Chunk $N+1$ at Chunk $N$'s `Exit.position` aligns the path seamlessly.
   - ScriptableObject driven with difficulty curves, spawn rules, and consecutive caps.
   - Continuous outer borders dynamically span the generated stage height while chunks supply internal platforms, rocks, and ledges.
   - Editor inspector tooling provides instant "Generate Stage" and "Clear Stage" controls and visual Scene Gizmos.
7. **Level Transition** (`RunConfigSO`, `LevelTransitionController`, `StageExitTrigger`, `StageTransitionView`):
   - Two levels × three stages; each stage may use its own configurable chunk count. The current default run reuses `StageConfig_Stage1` across all six slots, with that asset currently set to 10 chunks.
   - Summit trigger is embedded in `Chunk_End_Summit` and is evaluated by explicit overlap so Leap completion remains reliable.
   - Entering the summit trigger locks the camera, raises Koi with the swimming animation while the screen fades to black, then holds black before replacing the stage. Every non-final transition shows a `LEVEL N-M CLEARED` interstitial after a 0.2-second black delay. Same-scene replacement resets player/camera, refills stamina, and preserves health. Clearing 2-3 displays completion; Restart returns to 1-1.
   - Stage spawn offset is 0.8 world units above the Entry anchor to keep Koi clear of the base collider.

8. **Point System** (`PointSystem`, `PointWallet`, `PointOrb`, `PointCollector`, `EnemyPointDrop`, `PointHUD`):
   - The wallet resets when a new run starts at 1-1 and persists through stage transitions and the six-stage run. It exposes `TrySpend` for the future shop and does not save between game sessions.
   - Enemy kills spawn one `PointOrb` using the enemy's configurable `pointValue`; a value of zero disables the drop. Orb scale is `2.5 + (pointValue - 1) * 0.25`.
   - Orbs use dynamic Rigidbody2D physics, zero Unity gravity with custom fall gravity, and a CircleCollider2D. Their layer collides only with `Ground`, `Border`, and `SolidObstacle` while loose. They scatter on spawn, wait briefly, then disable their collider and accelerate toward the player once suction begins, so obstacles cannot pin an attracted orb.
   - `KoiPlayer` owns `PointCollector`. Current defaults are 2.5-unit attraction range, 0.18-unit collection range, 0.12-second orb attraction delay, 30 acceleration, and 12 maximum attraction speed; all are Inspector-configurable.
   - `PointHUD` displays the current balance at the top-right of the existing Canvas.

### Directional control verification

Open `Assets/Scenes/DirectionalControlsTestScene.unity` to test the player and four enemy variants with the aim/velocity/state HUD. `Assets/Tests/Editor/DirectionalControlsChecks.cs` exposes `KoiGame.Tests.DirectionalControlsChecks.Run()` through Unity MCP during play mode. It checks launch angles, direction locking, ground-only A/D, motion baselines, enemy sweeps, phase exits, input switching, and arrow wiring. The design and execution notes live under `docs/plans/`.

### Point system verification

`Assets/Tests/Editor/PointSystemChecks.cs` exposes `KoiGame.Tests.PointSystemChecks.RunWalletChecks()` through Unity MCP. The wallet checks cover add, spend, rejection, notifications, and reset. Unity play-mode startup has been checked with the point system wired into `SampleScene` and no console errors.

