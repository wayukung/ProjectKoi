# Level Transition Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Advance through six 12-chunk stages using summit detection, black fades, safe player relocation, and a completion screen after 2-3.

**Architecture:** A scene-owned transition controller coordinates configuration, generation, player suspension, camera reset, and UI. The generator prepares complete replacements before swapping layouts. Summit overlap detection works independently of Leap collision exclusions.

**Tech Stack:** Unity 6, C#, Physics2D, uGUI, TextMeshPro, Unity Input System; existing project dependencies only.

**Spec:** `docs/superpowers/specs/2026-10-17-level-transition-design.md`

## Global Constraints

- Two levels, each containing three stages; 12 chunks per stage.
- Same-scene progression: 1-1, 1-2, 1-3, 2-1, 2-2, 2-3, completion.
- Health carries over and stamina refills during normal advancement.
- Fade durations default to 0.35 seconds each way and a 0.1-second black hold, using unscaled time.
- Completion copy: "Run Complete" and "All 6 stages cleared"; Restart returns to 1-1 with restored health and stamina.
- No global Time.timeScale changes, extra dependencies, default player gravity, or duplicate combat logic.
- Preserve existing unrelated working-tree edits. Restrict any commits to this feature's files/hunks; no automatic merge or push.
- Use Unity MCP to validate scripts/check compilation and inspect console before using new components.

## Review Focus

- Leap excludes trigger callbacks: real collider overlap must still complete the stage (Task 5).
- A failed replacement must retain the old complete stage and permit retry (Tasks 2 and 5).
- A buffered or held action must not fire on transition release (Task 3).
- Disabling the controller mid-fade must release its own locks and restore simulation/UI (Task 5).
- Camera shake offsets must not survive snapping to a new stage (Task 3).

## File map

- Create `Assets/Scripts/Waterfall/RunConfigSO.cs`: two levels, six ordered stage references and validation.
- Modify `Assets/Scripts/Waterfall/WaterfallGenerator.cs`: transactional generation and public start placement.
- Modify `Assets/Scripts/Waterfall/StageConfigSO.cs`: 12-chunk defaults and accurate pool tooltips.
- Modify `Assets/Scripts/Player/KoiMovement.cs`: transition suspension and safe stage reset.
- Modify `Assets/Scripts/Player/KoiHealth.cs`: transition protection separate from recovery invincibility.
- Modify `Assets/Scripts/Camera/KoiCameraController.cs`: immediate follow snap with cleared smoothing.
- Modify `Assets/Scripts/Camera/KoiCameraShake.cs`: explicit clear API, with no rotation.
- Create `Assets/Scripts/UI/StageTransitionView.cs`: black fade and completion controls.
- Create `Assets/Scripts/Waterfall/LevelTransitionController.cs`: lifecycle and progression coordinator.
- Create `Assets/Scripts/Waterfall/StageExitTrigger.cs`: one authoritative summit overlap detector.
- Create `Assets/Data/Waterfall/RunConfig_Default.asset` and `Assets/Prefabs/UI/StageTransitionOverlay.prefab`.
- Modify `Assets/Prefabs/Waterfall/Chunk_End_Summit.prefab` and `Assets/Scenes/SampleScene.unity` for wiring.
- Create `Assets/Tests/Editor/LevelTransitionChecks.cs`: focused Unity integration checks.
- Update `AGENTS.md` and `PROJECT_CONTEXT.md` with final setup and 12-chunk progression.

## Verification convention

Use `KoiGame.Tests.LevelTransitionChecks.Run()` from Unity MCP execute_code in Play Mode, matching the existing directional check runner style. Async frame-based checks use `BeginPlayModeChecks()` and `PlayModeCheckReport` after completion. Each assertion throws with its check name on failure; reports include counts and cleanup. Own test objects/references explicitly; restore modified simulation, input devices, and scene state in finally/teardown. Run new relevant checks after each task; run the complete suite at Task 6.

### Task 1: Ordered run configuration

**Files:** Create `RunConfigSO.cs`; extend `LevelTransitionChecks.cs`.

**Interfaces:**
- `RunConfigSO.StageCount` returns 6 for valid configuration.
- `StageConfigSO GetStage(int stageIndex)` takes a zero-based flattened index; rejects out-of-range indices.
- `bool Validate(out string error)` requires exactly two level entries, three stages each, non-null stage references, 12 chunks each, and nonempty usable start/middle/end pools.
- Serializable level entries contain a display name and `StageConfigSO[] stages`.

- [ ] Write `ConfigRejectsMissingOrWrongStageCounts` and `ConfigOrdersAllSixStages` with these assertions:
  ```csharp
  Assert(validConfig.StageCount == 6);
  Assert(validConfig.GetStage(3) == level2Stage1);
  Assert(!configWith11Chunks.Validate(out _));
  Assert(!configWithMissingSummitPool.Validate(out _));
  ```
- [ ] Run the focused checks; confirm failure due to the missing contract.
- [ ] Implement the configuration, validation messages, and bounds checks.
- [ ] Rerun focused checks; expect zero failures.

### Task 2: Safe stage replacement

**Files:** Modify `WaterfallGenerator.cs` and `StageConfigSO.cs`; extend checks.

**Interfaces:**
- `bool TryGenerateStage(StageConfigSO config, out string error, bool positionPlayer = true)` prepares a full replacement before committing; preserves previous stage/config on failure.
- `Vector3 PlayerStartPosition` returns Entry plus existing spawn offset with player Z preserved.
- `void PositionPlayerAtStart()` uses the movement reset API from Task 3 where available.
- `bool GenerateOnStart { get; set; }` lets the coordinator take generation ownership in Awake.
- Preserve `void GenerateStage()`, `RegenerateStage()`, `ClearStage()`, `ActiveChunks`, and existing editor buttons.

- [ ] Add `GenerationFailureRetainsPreviousLayout`, `ReplacementHas12AlignedChunks`, and `RemovedChunksAreImmediatelyInactive`.
  ```csharp
  Assert(!generator.TryGenerateStage(brokenConfig, out _));
  Assert(generator.ActiveChunks[0] == previousFirstChunk);
  Assert(previousFirstChunk.gameObject.activeInHierarchy);
  Assert(generator.TryGenerateStage(validConfig, out _));
  Assert(generator.ActiveChunks.Count == 12);
  Assert(!previousFirstChunk.gameObject.activeInHierarchy);
  ```
- [ ] Run focused checks and confirm failing replacement behavior.
- [ ] Build candidate chunks under an inactive temporary root; clean candidates on failure. Only swap on complete success, deactivate old chunks before Destroy, publish the new list/config, adjust borders, and optionally position the player. Restore Unity Random.state after seeded selection to avoid changing unrelated random behavior.
- [ ] Keep automatic generation behavior in scenes without the coordinator. Change the StageConfigSO default to 12 and describe middle/final slots relative to totalChunks.
- [ ] Rerun checks; verify all adjacent Exit/Entry pairs match and old chunks disappear after a frame.

### Task 3: Player suspension and camera reset

**Files:** Modify movement, health, follow camera, shake; extend checks.

**Interfaces:**
- `KoiMovement.SetTransitionSuspended(bool suspended)` owns a distinct input/movement gate and restores the Rigidbody simulated state it captured on entry.
- `KoiMovement.ResetForStage(Vector2 position)` resets transient movement/action/recovery/input state while preserving facing/aim.
- `KoiMovement.IsTransitionSuspended` reports this gate; `KoiHealth.IsInvincible` includes it.
- `KoiCameraController.SnapToTarget()` zeros smoothing velocities and sets the current follow position immediately.
- `KoiCameraShake.ClearShake()` removes the applied offset and resets trauma.

- [ ] Add `TransitionBlocksInputAndDamage`, `StageResetClearsTransientState`, `HeldActionRequiresReleaseAfterTransition`, and `CameraSnapClearsShake`.
  ```csharp
  Assert(!health.TakeDamage(testDamage)); // while suspended
  Assert(movement.Velocity == Vector2.zero); // after ResetForStage
  Assert(!movement.IsPhasing && !movement.IsHurt && !movement.IsBumping);
  Assert(health.CurrentHealth == previousHealth);
  Assert(shake.Trauma == 0f);
  ```
- [ ] Confirm failures with existing movement/camera APIs.
- [ ] Implement suspension guards in Update/FixedUpdate, clear buffers, and require action buttons to release before accepting fresh presses. Reset hurt/stun, Dart/Leap/phase/bump, action timers/cooldowns, grounding history, collider exclusions and body scale in ResetForStage; zero internal and Rigidbody velocity and sync the teleport.
- [ ] Add health protection through the distinct movement flag, leaving existing recovery invincibility independent. Implement camera clear then snap without any rotation changes.
- [ ] Rerun checks, including originally disabled Rigidbody simulation restoration and retained health/aim/facing.

### Task 4: Fade and completion view

**Files:** Create `StageTransitionView.cs`, overlay prefab; extend async checks.

**Interfaces:**
- `IEnumerator FadeTo(float alpha, float duration)` uses unscaledDeltaTime and clamps endpoint exactly, including zero duration.
- `void ShowCompletion(Action restart)` displays approved copy, binds one Restart callback and selects the button for controller input.
- `void ResetView()` hides completion, clears callbacks, and restores transparent/nonblocking overlay.
- Expose readable `Alpha` and `CompletionVisible` for diagnostics.

- [ ] Add `FadeEndsAtExactAlpha`, `CompletionRestartInvokesOnce`, and `ResetViewReleasesInputBlocking` with assertions for 0/1 alpha, one callback, and hidden completion.
- [ ] Confirm failures, then implement full-screen ScreenSpaceOverlay canvas/Image/CanvasGroup with high sorting order and a completion panel. Keep UI references serialized in the reusable prefab.
- [ ] Verify opaque fade blocks raycasts, transparent gameplay does not, zero-duration fades finish, and repeated ShowCompletion calls do not accumulate button callbacks.

### Task 5: Progression coordinator and summit detection

**Files:** Create controller and trigger scripts; extend async checks.

**Interfaces:**
- Controller exposes `CurrentLevel`, `CurrentStage` (one-based), `IsTransitioning`, `IsCompleted`, `OnStageStarted(int level, int stage)` and `OnRunCompleted()`.
- `bool RequestStageClear(StageExitTrigger source, KoiMovement player)` validates the bound generation/player/alive state and latches immediately.
- `void RestartRun()` acts once from completion, resetting progression/health/stamina.
- `StageExitTrigger.Bind(LevelTransitionController owner, int generationId)` binds generated exits; explicit OverlapCollider queries compare colliders to the configured player Rigidbody. No OnTriggerEnter2D completion path.

- [ ] Add async checks `ProgressesThroughSixStages`, `LeapOverlapCompletesStage`, `DuplicateAndStaleExitRequestsIgnored`, `CompletionDoesNotGenerateSeventhStage`, `RestartRestoresRun`, `FailedGenerationRestoresControl`, and `InterruptedFadeRestoresState`.
  ```csharp
  Assert(level == 2 && stage == 1); // after third clear
  Assert(controller.IsCompleted); // after sixth clear
  Assert(runCompletedEvents == 1 && generatedStageCount == 6);
  Assert(playerHealth.CurrentHealth == playerHealth.MaxHealth); // restart
  Assert(!movement.IsTransitionSuspended); // interrupted transition
  ```
- [ ] Run checks and confirm missing coordinator behavior.
- [ ] Implement the approved sequence using Tasks 1-4 APIs: suspend, fade, prepare/swap, reset/refill, clear/snap camera, publish indices/events, hold, fade in, restore control. Completion stays covered and suspended. Validate setup before taking ownership of generation.
- [ ] Bind only newly generated exits, match current generation/player, and detect Leap via explicit physics query. Scan configured player's colliders, ignoring inactive/disabled colliders; filter out enemies and dead players.
- [ ] Capture and restore original simulation/overlay/lock state on cancellation, disable, destroy, or failure; stop the coordinator coroutine explicitly on disable. Failed advancement keeps indices and old stage and permits retry without queued duplicate transitions.
- [ ] Rerun all progression checks with real frame advancement and Physics2D overlap; verify health carryover, full stamina, no falling/damage during both fades, and one initial generation.

### Task 6: Prefab/scene wiring and final verification

**Files:** Summit prefab, run asset, overlay prefab, SampleScene, checks and context docs.

- [ ] Inspect loaded Unity scenes and unsaved state through MCP before mutations; preserve unrelated scene changes and save only intentional target assets.
- [ ] Add a `StageExit` trigger child beneath `GrandSummitLanding`; compensate parent scale so its initial world size is 5.8 by 1.0 units, centered 0.9 units above the landing surface. Keep its solid collider unchanged; add editable gizmo visualization.
- [ ] Create RunConfig_Default with six references to StageConfig_Stage1. Attach the coordinator alongside the SampleScene generator; explicitly wire player, camera, shake and overlay. Leave other scenes unchanged.
- [ ] Instantiate/wire the overlay prefab in SampleScene. Replace that scene's legacy StandaloneInputModule with InputSystemUIInputModule configured with default UI actions, without adding a second EventSystem.
- [ ] Compile/validate scripts in Unity. Run `LevelTransitionChecks.Run()` and `BeginPlayModeChecks()`; expect all checks passed with no leftover test objects, locks or overlays.
- [ ] Run existing `DirectionalControlsChecks.Run()` in Play Mode; expect no regressions. Check Unity console for feature-related errors and warnings.
- [ ] Visually inspect actual fade coverage, camera reset and final completion screen; verify mouse Restart and controller submit with a virtual gamepad where necessary.
- [ ] Update AGENTS.md/PROJECT_CONTEXT.md to 12 chunks, 180 units, six-stage progression, scene setup, and trigger placement/testing guidance. Record results in this plan, explicitly distinguishing automated checks from visual checks.
- [ ] Review only feature diffs for accidental asset rewrites; hand off exact modified files and validation outcomes without merging or pushing.

## Execution handoff

Recommended: Native execution in this chat, followed by an independent whole-feature review. The six tasks share tightly coupled Unity lifecycle and asset wiring; one implementer can keep those interfaces consistent while the final review checks the full transition flow.

Status: Plan saved and self-reviewed against the approved specification; awaiting user plan review and execution-method selection.
