# Point System Design

Date: 2026-10-17
Status: Prepared for user review; implementation has not started.

## Goal and agreed behavior

Give enemy kills a collectible reward and show the current balance at the top
right of the screen. Points are a run currency suitable for a later shop:
collected points persist between stages and reset when a new run starts. There
is no saved balance between game sessions.

- Use the existing `Assets/VFX/PointOrb.prefab`, including its sprite and glow material.
- Each enemy kill drops one orb with a configurable integer point value.
- Default enemy reward is 1 point; reward 0 disables the drop.
- Award points upon collection, never upon spawning or attracting an orb.
- Orbs scatter slightly, fall, and collide with Ground, Border, and SolidObstacle.
- Koi attracts nearby orbs smoothly within a configurable range.
- Attraction continues to respect terrain; orbs cannot collect through a wall.
- Show the orb icon and balance at the top right on the existing Canvas.
- Preserve collected balance through normal stage changes and completion.
- Discard uncollected orbs when the stage is successfully replaced or the run completes.
- Reset balance and discard remaining orbs when Restart begins a new run.

The last two lifecycle rules and the 1-point default are proposed defaults from
the design discussion. The user explicitly selected reset-per-run currency and
approved the size rule below.

## Orb size

For positive value `v`, set all three local scale components to:

`2.5 + (v - 1) * 0.25`

| Points | Local scale |
| --- | --- |
| 1 | 2.5 |
| 2 | 2.75 |
| 3 | 3.0 |
| 5 | 3.5 |

This is an additive 0.25 increment, not multiplication by 1.25. Apply the
formula from the base each time, never cumulatively. The CircleCollider2D
scales with the orb. The default physics radius is 0.04 local units (0.1 world
units at base scale).

## Approach and alternatives

Recommended: a plain C# wallet, a scene-level point service, a separate enemy
drop component, physical orb behavior, a player collector, and an event-driven
HUD. This keeps economy rules independent of combat, movement, and rendering.

Putting balance and drop spawning directly in KoiMovement would use fewer
components but couple the future shop to movement physics. A global saved
currency singleton would add persistence and lifecycle complexity outside the
requested run-based behavior. Neither is needed here.

## Current project integration

- EnemyBase.OnDeath is shared by Dart, Stomp, and TakeDamage kills and already
  guards repeated death with isDestroyed. Add one instance death event inside
  that guard; do not spawn drops from collision callbacks or OnDestroy.
- The orb prefab currently contains Transform and SpriteRenderer. Add a
  Dynamic Rigidbody2D, a solid CircleCollider2D, and PointOrb behavior.
- The player root survives same-scene stage replacement. PointCollector belongs
  on that root, independent of the body animation.
- SampleScene already has a Canvas and LevelTransitionController. Reuse the
  existing OnStageStarted and OnRunCompleted events; preserve transition timing.
- Existing enemy prefabs are under Assets/Prefabs/Enemies. Locate legacy
  StaticEnemy and ChasingEnemy prefabs by their EnemyBase component too, and wire
  all authored enemy prefabs used by the project.
- Keep existing dirty gameplay, scene, shader, and material edits intact.

## Components and contracts

All economy gameplay components use namespace `KoiGame.Points`; the HUD uses
`KoiGame.UI`.

### PointWallet

Plain C# object with `int Balance`, `event Action<int> BalanceChanged`,
`bool AddPoints(int amount)`, `bool TrySpend(int amount)`, and `void Reset()`.
Reject nonpositive additions/spending, insufficient funds, and addition overflow
without changing balance or emitting a notification. Successful changes emit
exactly one notification with the new balance. Reset emits only if it changes
the balance. This is the later shop's spending interface.

### PointSystem

One explicit component on a new SampleScene root named PointSystem. Holds the
wallet, orb prefab, collector, and transition-controller references; owns the
registry of live orbs. Public contracts: `PointWallet Wallet`,
`PointOrb SpawnPointOrb(Vector2 position, int value)`, `void ClearOrbs()`,
and `void BeginNewRun()`. Internal `RegisterOrb(PointOrb orb)` and
`UnregisterOrb(PointOrb orb)` maintain the registry for both spawned and placed
orbs. Spawn returns null for invalid value or missing prefab
and awards nothing. ClearOrbs disables registered orbs before deferred Destroy.

Initialize the wallet before any consumers use it. Subscribe/unsubscribe to
transition events with component lifetime. Successful OnStageStarted clears
orbs while preserving balance, except stage 1-1 which calls BeginNewRun.
OnRunCompleted clears orbs and keeps the earned balance visible. Initial scene
load starts at zero even if initial stage events precede PointSystem's OnEnable.
Failed generation emits no stage-start event and therefore keeps existing orbs
and balance. Avoid a persistent singleton and static mutable wallet state.

### EnemyPointDrop and EnemyBase event

Add `public event Action<EnemyBase> Killed` to EnemyBase. Invoke once after
marking death and disabling hurtboxes, before Destroy. Normal destruction,
stage clearing, and disabled staging candidates must never emit it.

EnemyPointDrop subscribes to its owner's event and exposes `pointValue` with
default 1. Resolve the scene PointSystem on demand if no explicit reference is
provided (prefabs cannot reference scene objects). Spawn one orb at the dead
enemy's world position, outside the enemy/chunk hierarchy. Reward 0 creates no
orb. Missing service creates no drop and reports a useful warning once.
The component has its own one-shot guard in addition to the base death guard.

### PointCollector and PointOrb

PointCollector has explicit PointSystem, KoiMovement, KoiHealth, and body-collider
references, and exposes `bool CanCollect`, `Vector2 CollectionPosition`,
`float AttractionRange`, and `float CollectionRange`. Defaults: attraction
range 2.5 world units; collection range 0.18 world units. CanCollect requires
an active, living player outside transition suspension. Leap and hurt do not
prevent collection. Draw attraction and collection gizmos when selected.

PointOrb exposes `int PointValue` and
`void Initialize(PointSystem owner, PointCollector collector, int value)`.
Runtime spawn calls Initialize once; placed test orbs resolve the scene service
and collector at Start using their serialized pointValue (default 1).
The orb's FixedUpdate owns movement and collection:

1. Apply a small initial upward/lateral scatter and a 0.12-second attraction delay.
2. Outside attraction range, use downward acceleration and capped falling speed.
3. Inside range, accelerate the existing Rigidbody2D velocity toward Koi, capped
   at a configurable attraction speed. Do not teleport or lerp the transform.
4. Keep the solid collider enabled throughout attraction. Collect only within
   collection range of the player's body collider and with no intervening
   Ground, Border, or SolidObstacle. This prevents pickup through thin walls.
5. Latch collection before adding the orb's value, disable the collider and
   physics immediately, then unregister and destroy the orb. Repeated physics
   contacts must not award twice.

If wallet addition is rejected (for example, integer overflow), release the
collection latch and leave the orb uncollected. Award failures must not destroy
an orb or wrap the balance.

Use rb.gravityScale = 0 and explicit orb gravity in FixedUpdate. Player gravity
remains unchanged. Defaults for tuning: gravity 18, maximum fall speed 14,
attraction acceleration 30, maximum attraction speed 12, launch X in [-1.5,1.5],
launch Y in [2.5,4]. Units are world units and seconds. These are initial feel
settings for Inspector tuning, not changes to Koi movement.

Create a dedicated PointOrb layer using an unused index. Configure its collision
pairs to allow only Ground, Border, and SolidObstacle; disable orb-player,
orb-enemy, and orb-orb physical collisions. Preserve other layer pairs. Use
continuous collision detection and frozen Z rotation. Use the Unity 6/2022
conditional velocity API already established in this project.

When the collector is dead, disabled, missing, or transitioning, stop attraction
and awarding; the orb can continue normal falling physics until cleared. A
terrain obstruction may keep an attracted orb outside collection distance.

### PointHUD

Serialized PointSystem, Image, and Unity UI Text references. Subscribe to wallet
changes; render the initial balance immediately; unsubscribe on disable and
refresh on re-enable. Author the HUD in the scene so it is editable in the
Inspector. Use the orb sprite for the icon and plain decimal digits for balance.

Anchor a 220 x 56 container to top right, inset 24 units from top/right, on the
existing CanvasScaler's reference resolution. Use a 36 x 36 orb icon and
right-aligned white 32-point text. Let existing transition/completion overlays
render above the HUD. Keep the current world-space orb material unchanged.

## Configuration locations

| Location | Settings |
| --- | --- |
| Enemy prefab > EnemyPointDrop | Point Value |
| Assets/VFX/PointOrb.prefab > PointOrb | Gravity, fall cap, scatter, attraction acceleration/speed/delay, default test-orb value |
| KoiPlayer > PointCollector | Attraction Range, Collection Range |
| SampleScene > PointSystem | Orb Prefab, Collector, Transition Controller |
| Canvas > PointHUD | Icon, text, position and layout |

Wire serialized scene references explicitly and save their values; changes to
C# defaults must not be presented as changes to existing Inspector instances.

## Acceptance and verification

- Dart, Stomp, and direct lethal damage each create exactly one reward orb;
  repeated callbacks and nonlethal damage create no additional drops.
- Destroying or disabling an enemy during chunk clearing creates no reward.
- Values 1, 2, 3, and 5 yield scales 2.5, 2.75, 3.0, and 3.5 and award their
  exact values once. Zero reward creates nothing.
- Wallet tests cover notifications, spending, rejection, overflow, and reset.
- Orbs fall onto all three terrain layers, stay blocked by solids during
  attraction, and cause no force on Koi or enemies. Test a fast attracted orb
  against a thin border and overlapping pickup attempts at a wall.
- Outside range there is no attraction; within range collection is smooth.
  Test both stationary and moving Koi, plus Leap, hurt, death, and suspension.
- One placed prefab test orb works without enemy spawning and awards once.
- HUD starts at 0, updates after collecting/spending, and survives re-enable
  without duplicate notifications or duplicate UI objects.
- Successful stage swap removes uncollected orbs and preserves the balance;
  failed swap preserves both; completion preserves balance; Restart resets it.
- Validate changed scripts with Unity MCP and check the actual Unity console.
  Report compile warnings accurately and distinguish logic checks from visual QA.

## Scope boundary

This delivers run currency and a spending API. Shop screens, upgrades, price
tables, saved progression, pickup audio, object pooling, and automatic collection
of leftover stage rewards are future work.
