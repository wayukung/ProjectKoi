# Directional Dart and Leap — architecture and implementation plan

Date: 2026-10-16
Status: Implemented on feature/directional-dart-leap. Unity MCP regression checks: 22 passed, 0 failed. See directional-controls-progress.md for review decisions and calibration evidence.

## 1. Recommendation

Introduce a small aiming component and adapt the existing movement controller to launch Dart and Leap along a normalized, upward-only direction, locked when each action starts. Keep physics and combat state in KoiMovement and visuals in their existing components.

This replaces airborne platformer steering with deliberate aimed bursts while retaining A/D ground walking, existing ability feedback, contact rules, and passive falling.

## 2. Scope, constraints, and confirmed decisions

### Required and confirmed

- Retain A/D walking only while grounded and neither Dart nor Leap is active. Preserve existing hurt/stun and collision-recovery locks. Disable A/D steering in the air, during phase recovery, and during bursts, even if the ground probe still touches terrain.
- A/D affects ground walking only: it never changes selected aim, locked launch direction, burst speed, or burst distance. Disable other horizontal movement bindings; the controller left stick remains direction-only.
- Mouse cursor and controller left stick select direction only. Cursor distance and stick magnitude never scale speed or range.
- Allow angles from 0 to 180 degrees in world XY: right, up, and left. Exactly horizontal shots are allowed; downward launches are not.
- Lock direction at actual launch. Moving the cursor or stick during a burst prepares the next action without bending the current one.
- Keep Dart tap/hold behavior and calibrate travel distance against the current game. The user chose this over fixed bursts or retaining the old acceleration unchanged.
- Apply no world gravity during active Dart or Leap. Resume the existing custom gravity afterward; Rigidbody2D.gravityScale remains zero.
- Preserve exit momentum and apply passive horizontal slowdown after the action. Aiming while falling does not steer the Koi.

### Repository and Unity evidence

The current MapMockup player and KoiPlayer prefab both have:

| Setting | Current value |
| --- | --- |
| Dart launch speed | 11.5 units/s |
| Dart minimum release speed | 5 units/s |
| Dart hold acceleration | 10 units/s² |
| Dart maximum hold time | 0.15 s |
| Early-release multiplier | 0.45 |
| Leap speed | 3 units/s |
| Leap duration | 0.9 s |
| Base gravity outside actions | 21 units/s² |

The fixed timestep is 0.02 s. The current Dart applies gravity while active, and Leap already suppresses it. Dart terminates on a Y-velocity test; Leap can extend its state while inside soft terrain. Both need attention for horizontal launches.

KoiStamina currently routes both actions through TryConsumeDart; this differs from the older documentation describing Leap costing two charges. Preserve current runtime costs and charge capacity. No stamina rebalance is included.

### Proposed defaults for review

- Keep existing action buttons: left click / W / Up / controller South / D-pad Up for Dart; right click / Space / controller shoulder / West for Leap. Keep A/D for gated ground walking; remove other horizontal movement bindings.
- Below-player aim clamps to the nearest horizontal edge: below-right becomes right; below-left becomes left. Directly below or zero-length aim retains the last valid direction, initially up.
- Neutral controller stick retains its last aim. Apply a deadzone before normalizing so stick drift does not change aim.
- The most recently used aiming device owns aim. Only actual mouse movement or stick input outside its deadzone changes device ownership; clicking an action button alone does not switch it.
- Use the user-supplied Assets/Scripts/Player/Direction_Arrow.png for a small aim arrow on the Koi so controller users can see their selected direction. Preserve its existing asset GUID and use its imported sprite. Extend the existing debug HUD with aim angle, active action, speed, and action time.
- Dart visual orientation follows the launched direction. Leap retains its existing spin around an aim-oriented base. Rotate the visual child, never the physics root or ground probe.

## 3. Architecture and runtime ownership

### KoiAim2D — new, input and aim only

Owns input-device selection, mouse-to-world conversion using the gameplay camera, stick deadzone, normalization, angle clamp, and last valid aim. Exposes AimDirection and AimAngle. Missing camera or disconnected input retains the last valid direction instead of producing invalid values.

The movement controller continues to own action-button buffering in this change. The existing code polls Input System devices directly; retain that approach rather than migrating all inputs to the separate Input Actions asset at the same time.

### KoiMovement — action state and physics

Owns the action launch direction, scalar action speed, timers, transitions, velocity, collision response, and public combat state.

At a valid action launch:

1. Validate health, recovery, stamina, cooldown, and existing action-transition rules.
2. Consume the existing stamina cost once.
3. Snapshot KoiAim2D.AimDirection when the buffered action actually executes.
4. Replace both velocity components with launchDirection × actionSpeed. Do not add old lateral or falling momentum to the new burst.
5. Establish IsDarting / IsLeaping before collision resolution and action events.

During a burst, derive the whole velocity vector from locked direction and scalar speed. Do not apply horizontal steering, passive drag, or gravity. Use elapsed time and button state to end Dart; do not require velocity.y > 0. Leap uses its timer.

After a natural action end, retain the final velocity vector, resume custom gravity, and damp horizontal velocity toward zero. Existing no-input slowdown is the starting calibration; aiming does not contribute any force. Ground contact can stop passive movement normally.

Ground walking is a separate gated branch: when grounded, not Darting/Leaping/phasing, and outside hurt/stun/bump recovery, apply A/D to horizontal velocity using existing ground steering tuning. Evaluate action launch before this branch so walking cannot overwrite a burst launched that step. Once the Koi leaves the ground, A/D contributes no force; passive horizontal slowdown takes over. While a burst ends in the air, holding A/D must not alter its exit momentum.

Keep existing IsDarting, IsLeaping, Velocity, FacingDir, and action events for consumers. Add read-only ActionDirection and IsPhasing only where necessary to make phase recovery explicit.

### Speed and distance calibration

Removing gravity while retaining the old Dart acceleration and duration would increase travel. Matching the old movement requires a calibrated scalar speed profile, not simply rotating the current velocity.y assignments.

Before changing behavior, record unobstructed old Dart traces for tap, intermediate hold, and full hold. Record active-action displacement, exit speed, and launch-to-apex height separately. Calibrate the new scalar speed/release curve against those traces, starting from the serialized launch speed of 11.5.

Acceptance: match vertical tap/hold reach and active-burst distance within a documented tolerance, initially 5%, and apply the same scalar action profile at every aim angle. Measure the active path length separately from passive travel after the action. Passive ballistic travel cannot be identical at every angle because gravity remains vertical and horizontal drag acts after the action.

Leap starts from its existing 3 units/s and 0.9 s nominal profile, approximately 2.7 units before passive travel in free space. Preserve that profile unless baseline measurement reveals a timestep discrepancy. Do not use source-code defaults as tuning values.

### Collisions and phase exit

Generalize the current ceiling-only boost interruption to directional collision checks. Solid impacts cancel propulsion, stop penetration, and apply existing hit-stop/recoil behavior in an appropriate impact direction. Ground blocks Dart as today; Leap passes soft terrain and still collides with Border/SolidObstacle. Existing camera boundary clamps count as a blocked burst when aimed into a boundary.

Only evaluate actual blocking contacts; enemy hurtbox triggers are combat contacts. Combat decisions stay in EnemyBase.TryResolvePlayerContact. Check Dart contact priority throughout the active physics step, including quick taps and action-ending steps, using one consistent state snapshot rather than separate player damage logic.

For Leap ending inside soft terrain, separate timed propulsion from phase recovery. IsLeaping ends with propulsion; collision exclusions and safe passage can persist briefly through IsPhasing while gravity resumes. Restore normal collision once clear. Include a bounded fallback to the last safe non-overlapping position so the Koi cannot remain stuck or invulnerable indefinitely. KoiHealth and enemy safe-passage checks must recognize phase recovery consistently.

Horizontal launches must not trigger a false landing solely because the feet probe still touches the launch surface. Preserve real supported ground contact for stamina without repeatedly canceling an active horizontal burst. Review the existing grounded refill cooldown with ground-level horizontal shots.

### Animation and feedback

KoiSpriteAnimator reads ActionDirection for active bursts and preserves event-driven squash/stretch, Leap spin, hurt animation, SFX, and sorting. Falling and grounded visuals use passive state; remove the assumption that velocity.x always means steering or crawling.

The aim arrow reads the live next-shot direction. Use Direction_Arrow.png on a dedicated visual child anchored to the player root, separate from KoiBody, so Leap spin and squash/stretch do not rotate or distort the aiming indicator. Configure its rotation offset to account for the artwork's native downward-pointing chevron; verify it points right at 0°, up at 90°, and left at 180°. Keep scale and offset adjustable for this small sprite.

Grounded A/D walking retains crawl animation and facing; it does not rotate the aim arrow. Debug HUD labels distinguish live aim from locked action direction and include ground-walk eligibility so tests can prove the action does not steer after launch.

## 4. Diagrams

Input and ownership:

```mermaid
flowchart LR
    Mouse["Mouse cursor"] --> Aim["KoiAim2D: normalize and clamp aim"]
    Stick["Controller left stick"] --> Aim
    Walk["A/D: gated ground walking only"] --> Move
    Buttons["Dart and Leap buttons"] --> Move["KoiMovement: launch, state, velocity"]
    Aim -->|"Snapshot at launch"| Move
    Move --> Physics["Physics2D and directional collisions"]
    Physics --> Combat["EnemyBase: shared contact resolver"]
    Move --> Visual["KoiSpriteAnimator"]
    Aim --> Arrow["Aim arrow"]
    Move --> HUD["Debug indicator"]
```

Action lifecycle:

```mermaid
stateDiagram-v2
    [*] --> Passive
    Passive --> Dart: Valid Dart launch
    Passive --> Leap: Valid Leap launch
    Dart --> Passive: Release or duration ends
    Dart --> Leap: Existing valid Leap transition
    Dart --> Dart: Existing valid repeat Dart
    Leap --> Passive: Timer ends and clear of terrain
    Leap --> PhaseRecovery: Timer ends inside soft terrain
    PhaseRecovery --> Passive: Clear or safe fallback
    Dart --> Bump: Blocking impact
    Leap --> Bump: Solid impact
    Bump --> Passive: Hit-stop and recoil
    Dart --> Hurt: Contact damage accepted
    Passive --> Hurt: Contact damage accepted
    Hurt --> Passive: Recovery or landing
```

Gravity applies in Passive, Hurt, and PhaseRecovery. Bump retains the existing temporary hit-stop exception; Dart and Leap never apply gravity.

## 5. Decisions and alternatives

| Decision | Chosen approach | Alternative | Reason and consequence |
| --- | --- | --- | --- |
| Aim ownership | Separate small component | Add more input state directly to KoiMovement | Keeps conversion and device switching independently testable |
| Ground movement | A/D only while grounded and outside actions/recovery, confirmed | Remove all walking or retain airborne steering | Supports ground positioning without affecting aim or bursts |
| Direction during action | Lock at launch, confirmed | Continuous steering | Predictable straight bursts; cursor movement only affects next launch |
| Dart range | Preserve tap/hold reach, confirmed | Fixed-distance action or unchanged acceleration | Keeps existing expression; requires measured calibration |
| Gravity | Suppress during timed propulsion | Apply gravity then compensate | Clear physics rule and reliable horizontal action state |
| Action exit | Retain momentum with drag, confirmed | Stop velocity immediately | Preserves continuity; passive travel is tracked separately |
| Lower-half aim | Clamp to nearest horizontal edge | Mirror upward or reject | Matches a 0–180 clamp; zero-length/directly-down fallback is explicit |
| Leap overlap | Separate phase recovery from propulsion | Extend active Leap indefinitely | Restores gravity on time and avoids infinite horizontal phasing |

## 6. Dependencies and integration review

Use installed Unity Input System, Physics2D, and existing Unity Test Framework. No new packages, paid services, or network integrations are needed. Verify the installed camera conversion, collision casting, and layer-override APIs through Unity MCP during implementation.

KoiMovement remains the only writer of gameplay velocity. EnemyBase remains the combat decision owner. KoiHealth owns health/immunity; only its phase-recovery predicate changes. Preserve current audio assets and prefab references. Update prefab components and inspect scene overrides rather than rewriting scenes wholesale.

## 7. Implementation milestones and validation

1. **Baseline and migration safety.** Confirm a clean compile and record current tap/hold Dart and Leap trajectories in an isolated test setup. Capture prefab values and identify scene overrides. Define distance tolerance before tuning. Keep changes scoped to this mechanic; no unrelated merge cleanup or map edits.
2. **Aim input and ground walking.** Add KoiAim2D, normalize after deadzone, clamp upper hemisphere, handle neutral/invalid input, and device switching. Verify equal output direction for weak/strong stick input and near/far cursor positions. Gate A/D walking to grounded non-action state; remove airborne steering and other horizontal movement bindings.
3. **Directional physics.** Lock aim at actual launch, replace complete velocity vector, suppress gravity for both active actions, preserve tap/hold timing, and restore gravity/drag afterward. Calibrate against baseline; preserve existing ability transition and stamina rules.
4. **Collisions and combat.** Add directional blocking checks, phase exit recovery, and consistent action state through physics callbacks. Verify Dart kills from left/right/up, non-Dart damage, Stomp rules, Leap safe passage, quick taps, launch near ground, obstacle corners, and repeated bursts.
5. **Presentation and scene wiring.** Update directional sprite alignment and add the aim arrow using Assets/Scripts/Player/Direction_Arrow.png and its existing sprite import. Extend debug HUD. Wire KoiPlayer prefab and test scene, then check MapMockup and SampleScene overrides. Update project context to describe the resulting mechanics.
6. **Acceptance.** Use Unity MCP to validate scripts, check the Console, and exercise the test setup. Run focused aim and transition tests plus play tests at 0°, 45°, 90°, 135°, and 180°. Check mouse movement during action, neutral stick, missing camera, device changes, both action endpoints, and phase exit. Verify A/D walks on ground, has no effect in air or during either action, cannot overwrite a same-step launch, and resumes after a valid landing. Check that walking cannot change aim or range, and the arrow stays correctly oriented through Leap spin. Report measured baseline/new distances rather than only asserting the feel matches.

Suggested implementation files: new KoiAim2D.cs and aim indicator; KoiMovement.cs; KoiSpriteAnimator.cs; KoiDartDebugIndicator.cs; KoiHealth.cs; EnemyBase.cs for phase recovery and any state-snapshot integration; KoiStamina.cs only if the horizontal ground-contact test requires a refill guard; KoiPlayer.prefab and isolated control test scene. Camera script changes only if tests show conversion or follow assumptions need adaptation.

Rollback: revert this feature's code, prefab, and test-scene changes as a unit while preserving unrelated scene work. Retain baseline measurements in the report. Do not delete current tuning fields or their serialized values until migration is verified.

## 8. Risks and approval checkpoint

- Speed history, action duration, and total reach cannot all remain numerically identical when an active force is removed without replacing its effect in the action speed profile. Tap/hold travel is the confirmed calibration priority.
- Horizontal actions reveal grounding and phase-overlap cases the current vertical code avoids.
- Physical Sprite rotation would change probe interpretation; only rotate visual children.
- The previous Dart contact inconsistency requires callback/transition tests, not just direct calls to the kill API.
- Proposed defaults for lower-half aim, arrow/visual treatment, and buttons remain open to revision.

The user approved implementation, including A/D ground walking and the supplied Direction_Arrow.png. Implementation and verification are recorded in directional-controls-progress.md; no merge or publish has been performed.
