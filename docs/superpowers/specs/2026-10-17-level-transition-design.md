# Level and stage transitions

Status: Written specification approved by the user on 2026-10-17.

## Outcome

Project Koi has two levels, each containing three stages. Every stage contains
12 chunks: one start, ten middle chunks, and one summit. Reaching the summit
finish area advances the run through 1-1, 1-2, 1-3, 2-1, 2-2, and 2-3. Clearing
2-3 shows a completion screen instead of generating another stage.

The player remains in the same Unity scene. Each transition fades to black,
replaces the generated stage, returns the player to its start, resets the camera,
and fades back into gameplay. Health carries over and stamina refills.

## Existing integration

- `WaterfallGenerator` already builds stages from `StageConfigSO` pools.
- `Assets/Data/Waterfall/StageConfig_Stage1.asset` already specifies 12 chunks.
- `Chunk_End_Summit.prefab` contains `GrandSummitLanding` at local Y 13.5.
- `SampleScene` is the build-enabled gameplay scene and contains the generator.
- Generation currently moves the player's Transform directly. Transition
  placement must instead clear the movement controller's internal velocity and
  action state, as well as the Rigidbody velocity.
- `KoiCameraController` follows in LateUpdate. Shake has its own temporary
  position offset; clear that offset before snapping the camera.
- Leap currently excludes all physics layers except Border and SolidObstacle.
  Summit detection must work during Leap even when trigger callbacks are excluded.

## Components and ownership

### Run configuration and progression

Add a `RunConfigSO` containing two named levels, each with three stage-config
references. Each of the six slots can use a distinct configuration. Initially
all six reference the existing stage configuration, giving newly randomized
layouts with the available content rather than inventing new levels or difficulty.

Add `LevelTransitionController` alongside the existing generator in SampleScene.
It owns the current level/stage indices and one transition at a time. It exposes
stage-started and run-completed events and readable progression state.

Initialization uses the first configured stage and has one generation owner;
the existing generator's automatic Start generation must not generate a second
layout. Other scenes without this controller retain their existing behavior.

### Summit trigger

Add a `StageExitTrigger` to an editable BoxCollider2D trigger child positioned
above `GrandSummitLanding`, with a visible Scene-view gizmo. Keep the platform's
solid collider intact. Size the child in world-scale-independent coordinates
so the platform's scale does not unintentionally enlarge its detection region.

Bind each generated summit trigger to its owning controller and stage generation.
Only the current stage can request completion. Recognize the configured player's
movement component/Rigidbody instead of relying on a Player tag or layer (the
current player is Untagged on Default).

Use a single explicit collider-overlap check owned by the exit trigger so reaching
it while Leaping is detected regardless of collider layer exclusions. Do not add
a second competing trigger-completion path. Ignore enemies, dead players,
unbound prefab previews, and stale stage triggers.

### Fade and completion UI

Add a dedicated screen-space overlay with a full-screen black Image and
CanvasGroup. Fade with unscaled time, defaulting to 0.35 seconds each way and a
0.1-second black hold. Make these durations editable. Block UI input while covered.

After clearing 2-3, fade to black and show a simple completion screen with the
message "Run Complete" / "All 6 stages cleared" and a Restart button. Restart
resets progression, health, and stamina and generates stage 1-1 through the same
transition flow. It supports mouse and controller UI selection using the modern
Input System. No new menu scene, persistence, or rewards system is introduced.

## Transition sequence

1. Accept the current summit request once and latch transition state immediately.
2. Suspend player input/movement and Rigidbody simulation, and prevent damage
   during the fade. Clear buffered actions so held/queued input cannot launch
   unexpectedly when control returns. Preserve health and existing recovery
   invincibility independently of transition protection.
3. Fade to black. Player and physics stay suspended throughout the replacement
   and fade-in; no damage or falling can occur behind the overlay.
4. Resolve the next stage config; validate configuration and prepare a complete
   12-chunk replacement before discarding the current layout. Deactivate old
   chunks before deferred Destroy so their colliders cannot interfere with spawn.
   A failed replacement must not advance indices or leave a partial playable stage.
5. Teleport to the generated start Entry plus the existing spawn offset. Reset
   Dart/Leap/phase/hurt/bump state, internal and Rigidbody velocities, cooldowns,
   grounded/coyote history, and buffered input. Retain aim and facing. Refill
   stamina; preserve health for normal advancement.
6. Clear camera shake, reset camera smoothing velocity, and snap follow position
   to the new player spawn while the screen is black.
7. Commit progression, hold black briefly, fade in, then restore simulation,
   input, and normal damage rules. Release the transition latch last.

On the sixth clear, steps 4-7 instead show the completion UI over black, keep
the player suspended, and emit run-completed once. Do not wrap indices or
generate a seventh stage.

## Failure and lifecycle behavior

Validate required references and all six 12-chunk configurations before starting
the run. Invalid setup logs an actionable error instead of beginning a fade.
If generation fails during advancement, retain the old complete stage, restore
control and the visible screen, and allow a later retry without advancing indices.
Disabling or destroying the controller during a transition must release its own
player locks and restore the overlay/simulation state it changed.

Avoid global Time.timeScale changes. Keep camera, UI, player state, and generation
responsibilities separate. No duplicate enemy-contact or combat logic is added.

## Verification

Use Unity MCP for compilation, console checks, and focused Play Mode checks:

- Initial generation happens once and produces exactly 12 chunks.
- The summit area works with normal motion, Dart, and Leap.
- Enemy contacts and multiple player colliders cannot advance progression twice.
- All five normal transitions advance in order, including 1-3 to 2-1.
- Old chunks are removed, new chunks are aligned, and player/camera start correctly.
- Health carries over; stamina refills; no action, phase, hurt, velocity, or input
  buffer leaks across stages; no damage is taken during fades.
- The sixth clear shows completion once, with no seventh layout.
- Restart returns to 1-1 with restored health and stamina.
- Invalid setup/generation failure and controller interruption restore safe state.
- Existing directional-control and camera-follow checks still pass.

## Scope limits

This introduces the progression framework and uses the existing chunk content.
Distinct stage difficulty/content, bosses, timers, scores, shops, save/resume,
and polished victory artwork remain separate tasks.
