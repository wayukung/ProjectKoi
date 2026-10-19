# Subrooms design

Date: 2026-10-19
Status: Ready for written-spec review; implementation has not started.

## Intended behavior

Subrooms give the player a deliberate break from the main waterfall without ending their airborne combo. A doorway is both an interaction area and a temporary world freeze. The player can move within it, leave it, or choose to enter the subroom. Returning places the player inside that same frozen doorway so the main world does not immediately resume.

Use explicit Inspector references for room content, paired doorway triggers, player arrival anchors, and the subroom camera-center anchor. Keep the existing player, HUD, point wallet, and stage progression alive in the same scene.

The player remains fully active in doorway areas and the subroom: walking, gravity, hurt recovery, invincibility timers, animation, aiming, Dart, Leap, stamina consumption, and landing refills continue normally. Only the brief opaque room-transfer sequence suspends player input and simulation to prevent movement during relocation.

## State flow

| State | Main world | Active room | Player | Combo landing reset | Camera |
| --- | --- | --- | --- | --- | --- |
| Main gameplay | Running | Main | Normal | Enabled | Existing follow |
| Main doorway occupied | Frozen | Main | Normal | Suppressed | Existing follow |
| Fading/transferring | Frozen | Source then destination | Briefly suspended | Suppressed | Set under black |
| Inside subroom, outside doorway | Preserved/frozen | Subroom running | Normal | Suppressed | Fixed at room center |
| Subroom exit doorway occupied | Frozen | Subroom frozen | Normal | Suppressed | Fixed at room center |
| Returned to main doorway | Frozen | Main | Normal | Suppressed | Restored main framing |
| Player leaves main doorway | Running | Main | Normal | Enabled for next landing | Existing follow |

The main world stays preserved during a subroom visit. The subroom's own contents run normally away from its doorway; the same doorway-freeze rule applies when preparing to leave it. Music and HUD remain active.

## Interaction rules

- Physical overlap with a doorway immediately enters the decision state. Walking out without interacting restores the applicable room's simulation.
- Keyboard E and gamepad west button (Xbox X) confirm interaction. A small HUD prompt shows the available action while a valid doorway is occupied.
- Use a fresh press after doorway entry/arrival; holding the button through a transfer cannot immediately send the player back.
- Resolve overlap explicitly using the player's body collider as well as ordinary trigger notifications, following the existing `StageExitTrigger` approach. Leap can exclude trigger callbacks and must still detect doorway occupancy.
- Freeze/combo protection must become effective before the landing check for the physics step that enters the area. Landing and entering in the same step must preserve the combo.
- During overlap with multiple doorways, keep one deterministic selected doorway and retain protection until the player has left all relevant areas. Multiple collider callbacks cannot start multiple fades.
- Main return arrival anchors must be inside the originating doorway. Subroom arrival anchors must be inside the destination exit doorway, initially offering the same safe decision period. Leaving that doorway resumes subroom simulation.

## Components and ownership

### SubroomController

A persistent scene component owns the active room, selected doorway, transition lock, saved return doorway, and combo protection. It uses explicit references to player movement, combo counter, camera controller, camera shake, and the existing transition view. It does not live beneath either switchable content root.

It performs one room transfer at a time:

1. Validate the source, destination, arrival anchor, camera anchor, player eligibility, and stage-transition availability before changing state.
2. Keep world freeze and combo protection acquired. Require release of interaction input before the next confirmation.
3. Briefly suspend player simulation/input and fade to black through `StageTransitionView.FadeTo`.
4. Switch visible room content, relocate the existing player, clear obsolete action/phase momentum safely, and set the camera under black. Do not call `ResetForStage`, reset health, refill stamina, regenerate chunks, or emit stage/run events.
5. Restore player simulation/input, fade in, and explicitly establish destination doorway occupancy. The player can move and choose what to do while the destination world remains frozen.

The main level's progression and generated content are preserved. Subroom transfers and stage transitions are mutually exclusive so they cannot share the fade or move the player concurrently.

### Subroom / doorway authoring

Each subroom definition holds its content root, fixed camera-center anchor, arrival anchor, and return doorway. Each paired `SubroomTrigger` holds its trigger collider and explicit controller/destination references. The main doorway also supplies an arrival anchor for return.

Author the player, camera, HUD, transition controller, and subroom controller outside room content roots. Do not deactivate the waterfall generator or level-transition controller merely to hide the main room, since their lifecycle methods manage stage state. Preserve all existing generated chunks and their runtime state while away.

Provide reusable doorway/room prefabs and a small linked demonstration room in `SampleScene`. Keep the demonstration separate from procedural chunk selection; future chunk authors can reuse the same explicit-link setup.

### World simulation freeze

Keep Unity time scale and the normal physics tick running. Freeze only world participants in explicitly configured room content, with the existing player and scene/UI services excluded.

The freeze owner preserves and restores participant state rather than resetting it: Rigidbody2D motion, enemy AI progression, point-orb motion/attraction timers, Animator playback, and particle playback. Keep terrain collision available to the player. Paused colliders must remain usable by the existing attack/physics queries; freezing must not remove terrain or turn off the player's normal gameplay state.

Use a focused pause mechanism for world participants rather than disabling every MonoBehaviour in the scene. Existing enemy, orb, and future hazard behavior can participate through a shared pause contract. Bodies spawned while a room is frozen must join the freeze before advancing simulation. Previously disabled or paused components must stay that way after release.

### Combo protection

Extend `KoiComboCounter` with scoped landing-reset suppression. Its landing handler checks this protection before calling the existing `ResetCombo()` method. Do not suppress `KoiMovement.OnLanded`, stop ground detection, disable the counter, or restore an old count afterward.

Confirmed kills still increment through `OnAttackHit`. Landing still refills stamina and completes hurt recovery. Suppression is held while any doorway is occupied, throughout both transfer fades, and throughout the subroom visit. Release it only after the player leaves the main return doorway. The next actual unprotected landing resumes the existing combo reset rule; releasing protection does not itself cash out or reset the combo.

### Camera

Use the explicit room-center anchor for the subroom camera position, preserving camera depth. Add an explicit-position lock to `KoiCameraController` and lock before player simulation resumes. Movement and jumps inside the subroom do not change the tracked base camera position. Existing temporary combat shake can still offset that base position and must settle back to the room center.

On return, clear stale shake, release the subroom camera lock, and restore main-room framing before fading in. Doorway freeze does not disable the player's camera-based movement bounds or its normal follow behavior in the main room.

## Failure and lifecycle rules

- Missing or invalid links keep the player in the current room and do not begin a partial transfer.
- Ignore confirmation when dead, already suspended by another transition, or while the stage controller is transitioning/completed.
- Disabling/destroying the controller releases its freeze and combo-protection ownership, restores any player suspension it acquired, clears its prompt/fade, and restores a valid camera state. Do not release another owner's pause or transition state.
- A destroyed doorway, destroyed room root, or interrupted coroutine must not leave the world permanently frozen or the player permanently suspended.
- Subroom entry and exit preserve health, points, charge count, combo count, and stage identity. Normal player actions and landings may still affect health/charges according to their existing rules.

## Verification

Add Unity integration checks covering:

1. Doorway entry freezes moving enemies, orbs, world animation, and timers while player motion/animation/physics continue.
2. Landing inside the doorway and subroom refills stamina without clearing an existing combo; Dart and Leap each consume a charge.
3. Confirmed kills in protected states still increment exactly once. Damage does not clear the combo.
4. E and gamepad west-button presses each start one transfer; unrelated input and a held arrival button do not transfer.
5. Full forward/return travel fades through black, preserves main-world state, and returns inside the frozen main doorway.
6. Leaving the main doorway releases freeze/protection; the next normal ground landing resets the combo.
7. Entering a doorway and landing in the same physics step preserves the combo. Leap overlap detection and multiple player colliders work.
8. The subroom camera remains at its explicit center while the player moves and shakes only temporarily for existing combat feedback.
9. Invalid references, overlapping doorway requests, stage-transition conflicts, and controller interruption restore valid ownership/state.
10. Existing combo, camera-shake, destructible, movement, point-wallet, and stage-transition checks remain passing.

Validate all modified scripts through Unity MCP, inspect the console, and visually verify the interaction prompt, both fade directions, fixed room framing, and return decision state.
