# Project Koi - Game Architecture & Context

> Complete documentation of the mechanics, systems, physics, and gameplay loop of **Project Koi**.

See full agent instructions and technical breakdown in [AGENTS.md](file:///f:/Unity/Projects/ProjectKoi/AGENTS.md).

---

## High-Level Summary
**Project Koi** is a 2D vertical action platformer inspired by Downwell. Players control a Koi fish navigating vertical waterfall. The game combines fast-paced vertical maneuvering (Darts & Leaps), tight air control, stamina management, and enemy stomping.

### Key Systems
1. **Movement & Physics** ([`KoiMovement.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiMovement.cs)):
   - Manual asymmetrical gravity (rising vs falling speeds).
   - Horizontal responsive steering with state multipliers.
   - Retained universal facing direction (locked during hurt/stun/invincibility).
   - Coyote time and input buffering.
   - Mario-style ceiling bump detection with hit-stop hang buffer (`bumpHangDuration = 0.08s`) and gravity acceleration delay to eliminate unnatural instant snaps.
2. **Abilities & Economy** ([`KoiStamina.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiStamina.cs)):
   - 8 discrete stamina charges.
   - Dart (1 charge): quick upward boost.
   - Leap (2 charges): powerful leap that phases through soft water currents.
   - Instant refill upon touching ground or stomping enemies.
3. **Combat & Stomp System** ([`IStompable.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Core/IStompable.cs), [`EnemyBase.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Predators/EnemyBase.cs), [`StompReceiver2D.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Predators/StompReceiver2D.cs)):
   - Single point of truth stomp detection: landing on enemies from above (airborne) or having an enemy collide from below (grounded or airborne) deals damage, launches player upwards (`bouncePower`), refills stamina, and immediately disables enemy colliders to eliminate race condition damage. Horizontal collisions on the same ground level correctly deal contact damage to the player instead of false-stomping.
4. **Visuals & Animation** ([`KoiSpriteAnimator.cs`](file:///f:/Unity/Projects/ProjectKoi/Assets/Scripts/Player/KoiSpriteAnimator.cs)):
   - Multi-state frame animation (Swim, Crawl, Leap, Stun).
   - Banking steer tilt in mid-air.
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
   - Bottom-up vertical stage stacking (10 chunks, 15 units height per chunk = 150 units total height).
   - Playable width clamped strictly within $[-3.0, +3.0]$ ($6.0$ units wide).
   - Zero-offset stacking: Each chunk prefab enforces `Entry` at local `(0, 0, 0)` and `Exit` at local `(0, 15, 0)`. Positioning Chunk $N+1$ at Chunk $N$'s `Exit.position` aligns the path seamlessly.
   - ScriptableObject driven with difficulty curves, spawn rules, and consecutive caps.
   - Continuous outer borders dynamically span the full 150 units while chunks supply internal platforms, rocks, and ledges.
   - Editor inspector tooling provides instant "Generate Stage" and "Clear Stage" controls and visual Scene Gizmos.

