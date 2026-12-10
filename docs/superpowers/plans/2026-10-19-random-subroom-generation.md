# Random Subroom Generation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Generate one persistent, randomly selected Style Change, Shop, or Gambling placeholder room per requesting chunk doorway, using the matching Left/Right prefab.

**Architecture:** Keep room selection and instantiation in a focused generation pass. A stage catalog supplies six explicit room prefab references; chunk bindings own the generated instances and paired doorways. Both waterfall generation entry points build and validate a complete inactive replacement before replacing the previous stage.

**Tech Stack:** Unity 6, C#, ScriptableObjects, existing Physics2D/player/Input System, Unity Editor/MCP asset tooling, existing static Editor check classes and coroutine integration checks. No new packages.

**Spec:** `docs/superpowers/specs/2026-10-19-random-subroom-generation-design.md`

## Global Constraints

- Generation and placeholder interiors only; style pickups, item selection, purchases, gambling rules, and all associated UI are deferred.
- Left/Right always refers to the doorway's side of the main waterfall.
- Selection is uniform across the three types, followed by the matching side reference.
- Generate one room instance per requesting entrance for that stage generation. Doorway entry and revisits do not roll again or instantiate duplicates.
- Room choices must not consume the chunk-selection stream or alter the selected waterfall chunk layout.
- Existing fixed room pairs remain supported.
- Keep metadata, binding, pause groups, doors, and anchors outside switchable content roots.
- Preserve active player states, stamina rules, combo protection, camera lock/bounds, frozen return doorways, stage-transition guards, and existing events.
- Failed replacement must retain the previous live stage. No incomplete entrance becomes available to the player.
- Use the current shared checkout and preserve unrelated local edits. Stage only task-owned files/hunks when committing.

## Review Focus

1. Editor-generated instances survive serialization/domain reload: entering Play registers the same links instead of generating duplicates. Covered in Tasks 2 and 5.
2. Multiple bindings and doorways have stable enumeration: the same seed reproduces choices without relying on object names or instance IDs. Covered in Task 3.
3. A broken prefab after earlier successful room creations must roll back the entire replacement and leave no registered staging objects. Covered in Task 3.
4. Left denotes a room left of the waterfall, whose return doorway is on its right-facing edge. Side metadata alone must not pass a visually reversed asset. Covered in Tasks 4 and 5.
5. Disabling an entrance during a real fade must cancel the coroutine, release the appropriate freeze, and prevent a delayed teleport. Covered in Task 5.

## File map

New runtime files under `Assets/Scripts/Subrooms/`:

- `SubroomSide.cs`: `Left`, `Right` enum.
- `SubroomKind.cs`: `StyleChange`, `Shop`, `Gambling` enum.
- `SubroomPrefabDefinition.cs`: room identity, explicit prefab contract, validation.
- `SubroomCatalogSO.cs`: three typed pairs of Left/Right prefab references and uniform selection.
- `SubroomGeneratedLink.cs`: serializable entrance-to-generated-instance ownership record.
- `SubroomGenerationPass.cs`: deterministic selection, validation, instantiation, alignment and pairing for already placed chunks.

Modify `SubroomTrigger.cs`, `SubroomChunkBinding.cs`, and `SubroomController.cs` for generated links/lifecycle; `Waterfall/StageConfigSO.cs` for the catalog; `Waterfall/WaterfallGenerator.cs` for transactional generation in Edit and Play modes. Keep player, camera and gameplay content implementations unchanged unless a focused regression reveals an integration defect.

Tests under `Assets/Tests/Editor/`: create `SubroomCatalogChecks.cs`, `SubroomGenerationChecks.cs`, and `SubroomGeneratedTravelChecks.cs`. Update existing subroom scene/prefab checks that assume globally unique demonstration object names or an embedded room. Include all new Unity assets' `.meta` files.

## Verification commands

Use Unity MCP `refresh_unity(scope="all", mode="force", compile="request", wait_for_ready=true)` after script edits, wait for compilation readiness, then `read_console(types=["error","warning"])` before using new types. Validate modified scripts with `validate_script`.

Invoke static checks through `execute_code`, for example `return KoiGame.Tests.SubroomCatalogChecks.Run();`. Coroutine checks expose `public static IEnumerator Run()` and `public static string LastResult`; start them on the scene `SubroomController` and read the result after completion. A passing result must explicitly contain zero failures; console errors also fail verification. Stop Play before authoring/saving assets.

### Task 1: Define and validate room selection contracts

**Files:** Create the side/kind enums, `SubroomPrefabDefinition.cs`, `SubroomCatalogSO.cs`, and `SubroomCatalogChecks.cs`; modify `Assets/Scripts/Waterfall/StageConfigSO.cs`.

**Interfaces:** `SubroomPrefabDefinition` exposes `Kind`, `Side`, `Room`, `ReturnDoorway`, `AlignmentAnchor`, and `bool Validate(out string error)`. `SubroomCatalogSO` exposes `bool Validate(out string error)` and `bool TrySelect(SubroomSide side, System.Random random, out SubroomPrefabDefinition prefab, out string error)`. Add serialized `StageConfigSO.subroomCatalog` with the public type `SubroomCatalogSO`.

- [x] Write checks `SelectsAllThreeTypesForEachSide`, `RejectsDuplicateOrMissingType`, and `RejectsMismatchedPrefabContract`. Supply controlled `System.Random` instances returning 0, 1, and 2; assert selection requests `Next(3)` and yields StyleChange, Shop, Gambling respectively for both sides. Missing anchors, out-of-prefab references, duplicate types, null variants, and mismatched Kind/Side must identify the offending contract in the error.
- [x] Run `SubroomCatalogChecks.Run()` and observe the expected missing-contract failure before implementing the runtime types. Reflection-based discovery can keep this initial test compilable, following existing check patterns.
- [x] Implement the exact interfaces. Store one serialized pair per enum kind; expose no buying, gambling, style mutation, probability weights or player-state APIs. Validate the six entries before selecting; never choose an opposite-side fallback.
- [x] Run the catalog checks to zero failures, compile/validate scripts, and commit only these files and metadata as `feat: define side-specific subroom catalog`.

### Task 2: Persist generated instance links and extend registration

**Files:** Create `SubroomGeneratedLink.cs`; modify `SubroomTrigger.cs`, `SubroomChunkBinding.cs`, `SubroomController.cs`; start `SubroomGenerationChecks.cs`.

**Interfaces:** Add `SubroomTrigger.IsRandomEntrance`, `Side`, `RoomSpawnAnchor`, and `MainReturnAnchor`. Add `void ConfigurePair(SubroomRoom source, SubroomRoom destination, SubroomTrigger arrival, Transform arrivalAnchor)` operating on scene instances only. Keep `Bind` for the controller/main-world endpoint. `SubroomGeneratedLink` serializes `Entrance` and `Instance` (`SubroomPrefabDefinition`). `SubroomChunkBinding` exposes `GeneratedLinks` as `IReadOnlyList<SubroomGeneratedLink>`, `IEnumerable<SubroomRoom> EnumerateRooms()`, `IEnumerable<SubroomTrigger> EnumerateDoorways()`, and `bool TryAddGeneratedRoom(SubroomTrigger entrance, SubroomPrefabDefinition instance, out string error)`.

- [x] Write `GeneratedPairsStayLocalAcrossClones`, `DuplicateGenerationDoesNotAddAnotherInstance`, and `SerializedLinksRestoreAfterReload`. Assert each exit points to its own entrance/MainReturnAnchor; existing fixed-room arrays still work; return doors never become random entrances. Save/load a temporary prefab or scene using Unity Editor tooling to prove persistence of generated-instance records and pair references.
- [x] Run these checks and observe the missing generated-link behavior before implementing it.
- [x] Implement persistent generated records separately from existing fixed-room arrays. Pair the entrance with the spawned room's return doorway/arrival anchor, and the return with the entrance's MainReturnAnchor; do not mutate prefab assets. Make controller registration/removal iterate both fixed and generated rooms/doors. Reject cross-binding ownership and duplicate entrance records.
- [x] Verify that activation/deactivation only registers/unregisters; it never selects or spawns. Disabled generated chunks retain their instances for reactivation. Run the new checks and existing fixed-pair checks, validate scripts, and commit as `feat: bind generated subrooms to their owning chunk`.

### Task 3: Populate rooms in both stage generation paths

**Files:** Create `SubroomGenerationPass.cs`; modify `WaterfallGenerator.cs`; extend `SubroomGenerationChecks.cs`.

**Interfaces:** `SubroomGenerationPass.TryPopulate(IReadOnlyList<LevelChunk> chunks, SubroomCatalogSO catalog, int roomSeed, out string error)` validates and populates inactive chunk instances. `SubroomGenerationPass.CreateSeed(UnityEngine.Random.State state)` computes a stable seed from the captured state without advancing Unity random. Preserve the public `WaterfallGenerator.TryGenerateStage(StageConfigSO config, out string error, bool positionPlayer = true)`, `GenerateStage()`, and `ClearStage()` APIs.

- [x] Write `SameInputsReproduceRoomsWithoutChangingChunks`, `MultipleDoorwaysUseStableOrder`, `EditorAndRuntimeBothPopulateRooms`, and `BadRoomRollsBackWholeReplacement`. Compare chunk identities before/after room population with identical generation inputs; assert unchanged Unity random state. Exercise multiple bindings in stable transform sibling order and each binding's explicit doorway-list order. Inject a broken second room after a valid first one and assert the prior stage and registrations remain intact.
- [x] Run the checks and observe the absent room pass and destructive editor replacement failures.
- [x] Implement the room pass: collect only opted-in chunk entrances, validate all necessary contracts, then select with one local `System.Random(roomSeed)`. Skip already populated entrances without consuming another random choice. Parent instances beneath their owning binding, translate alignment anchor onto RoomSpawnAnchor, hide dormant content, and use Task 2's linking contract. Reject random entrances without a binding, spawn anchor or inside-trigger return anchor.
- [x] Derive the room seed through a documented, deterministic integer hash of `JsonUtility.ToJson(capturedRandomState)`; do not use process-dependent string hashing or an extra Unity random draw. Perform the room pass after all chunks have been selected/placed and before activation.
- [x] Make `GenerateStage()` a seed-handling wrapper around the common transactional builder used by `TryGenerateStage`. Build under an inactive staging root, retain the old chunks until validation and population succeed, and commit all prepared replacements together. Use mode-aware destruction: `DestroyImmediate` in Edit mode, disable then `Destroy` in Play mode. Preserve player placement, border adjustment, chunk names/data, selection rules, RNG restoration and stage events; handle no-doorway stages without requiring a catalog.
- [x] Run the new checks in Edit and Play modes, existing generation/transition checks, and script validation. Commit as `feat: generate random subrooms transactionally with stages`.

### Task 4: Author six placeholders and wire the shipped configuration

**Files:** Create `Assets/Prefabs/Subrooms/Subroom_StyleChange_Left.prefab`, `Subroom_StyleChange_Right.prefab`, `Subroom_Shop_Left.prefab`, `Subroom_Shop_Right.prefab`, `Subroom_Gambling_Left.prefab`, `Subroom_Gambling_Right.prefab`; create `Assets/Data/Subrooms/SubroomCatalog_Default.asset`. Modify `SubroomChunkModule.prefab` into the reusable Left entrance module and add `SubroomChunkModule_Right.prefab`. Migrate `Assets/Prefabs/Waterfall/Chunk_Subroom_Demo.prefab`, add `Chunk_Subroom_Right.prefab`, retain `ChunkData_Mid_Subroom.asset` for Left, add `ChunkData_Mid_Subroom_Right.asset`, and update `StageConfig_Stage1.asset`, `SampleScene.unity`, subroom scene/prefab checks, and `docs/subroom-prefabs.md`.

**Interfaces:** All six room assets satisfy Task 1's prefab contract. Both entrance modules expose Task 2's fields and work without serialized scene-object references. Stage config uses the catalog and both doorway-bearing chunk data assets.

- [x] Add checks asserting all six assets exist, have matching Kind/Side, and reference only their own prefab hierarchy plus persistent resources. Check Left content lies left of the waterfall with its return on the room's right-facing edge; Right is the converse. Assert the actual stage middle pool includes both entrance-bearing chunk assets and the catalog is assigned.
- [x] Run asset/config checks before creating or migrating assets and observe expected missing assets/configuration failures.
- [x] Author placeholders through Unity prefab tooling. Provide walkable Ground floor, solid boundaries, a visible type label, explicit room center/alignment/arrival anchors and exit trigger, with landing/action space. Author reusable variant assets without runtime mirroring or content gameplay components. Keep each room's pause metadata outside its content root.
- [x] Remove embedded fixed-room content from the random entrance modules, preserve prefab GUIDs for migrated assets, and author off-corridor room spawn anchors on the matching side. Keep MainReturnAnchor inside its own entrance trigger. Author the Right chunk variant with corresponding local references.
- [x] Wire `SubroomCatalog_Default` into the actual stage config and add the Right chunk data to its middle pool. Preserve ordinary chunk choices and totalChunks. Split the previous subroom selection weight 15 equally between Left and Right (7.5 each), retaining middle-slot eligibility and maxConsecutiveSpawns 1.
- [x] Migrate SampleScene to generated doorway-bearing chunks, removing the obsolete standalone fixed demo room/module and clearing its stale references. Generate an editor preview explicitly through the generator; verify entering Play binds or replaces it through the generation lifecycle without duplicating rooms. Update scene checks to use owned bindings rather than globally unique door names. Update the authoring guide with the side/catalog workflow and deferred-content scope.
- [x] Run asset/config checks, generate a real stage using `StageConfig_Stage1`, and inspect both Left and Right interiors/camera framing in Unity. Commit only owned assets, metadata, config hunks, checks and guide as `feat: add left and right subroom placeholders to generation`.

### Task 5: Verify travel, preservation, regeneration and cancellation

**Files:** Create `SubroomGeneratedTravelChecks.cs`; extend `SubroomGenerationChecks.cs` and adjust `SubroomPrefabChecks.cs` where its saved-asset expectations changed.

**Interfaces:** `SubroomGeneratedTravelChecks.Run()` returns `IEnumerator`; `LastResult` reports completion/failure. Tests use Task 3's actual generation API and Task 4's real assets, alongside the current `SubroomController` transition flow.

- [x] Add `EveryKindAndSideCompletesRoundTrip`, `RevisitDoesNotReroll`, `RegenerationRemovesOwnedRooms`, and `RemovingChunkDuringRealFadeCancelsTeleport`. Use controlled selections to exercise all six variants; use two copies of one chunk and two entrances in one chunk. Before product fixes, observe any failing integration assertion rather than editing expectations to fit the defect.
- [x] Drive full black fades and actual physics steps. Assert player stays at the destination, camera settles at that room's center, and return lands inside the particular source doorway with main-world groups frozen. Move out and verify release. Seed a nonzero combo, land in the room/doorway without resetting it, and verify stamina refills on landing and drains on Dart/Leap.
- [x] Revisit and disable/re-enable without changing instance IDs or room Kind. Save/reload an editor-generated stage and verify the same instances/links. Generate again and clear; check old room roots and registrations disappear. Remove a selected chunk during a real running fade, wait past fade duration, and verify no late teleport, stuck overlay, player suspension, camera lock, or freeze.
- [x] Run `SubroomCatalogChecks.Run()`, `SubroomGenerationChecks.Run()`, the new coroutine checks, and existing SubroomFoundation/WorldPause/Controller/Scene/Prefab checks. Run ComboChecks (8), CameraShakeChecks (10), DestructibleObjectChecks (7), DirectionalControlsChecks (24), and LevelTransitionChecks (2); all must have zero failures. Validate modified scripts and inspect the Unity console.
- [x] Request a focused independent code review of generation transaction boundaries, serialized prefab links, side conventions and cancellation. Fix confirmed important issues and rerun the checks that cover them. Commit only the task's final verification/fixes as `test: verify generated subroom travel and lifecycle`.
- [x] Stop Play, save intended editor changes, ensure no temporary test roots/assets remain, and report the actual configured prefab/catalog paths plus fresh verification results. Do not claim a guaranteed subroom in every random stage; doorway-bearing chunk selection remains probabilistic.

## Execution handoff

Recommended: **Native execution in this session**, followed by one independent review. The five tasks share serialized contracts and generation/registration ordering, so one implementer can keep those changes consistent without repeated context handoffs. Subagent-driven execution remains available if the user prefers a review after every task.

Approved by the user and implemented natively in the connected Unity checkout.

## Execution record

# SDD ledger — plan: docs/superpowers/plans/2026-10-19-random-subroom-generation.md

Spec: docs/superpowers/specs/2026-10-19-random-subroom-generation-design.md (approved).
Execution: Native; user authorized implementation. BASE d619932.
Tasks: 1 contracts; 2 persistent links; 3 transactional generation; 4 six assets and actual configuration; 5 travel/regression/review.
Pre-flight 1→2: metadata/catalog types consumed by generated records; signatures consistent.
Pre-flight 2→3: binding ownership/serialized links used by population before activation; fixed arrays retained.
Pre-flight 3→4→5: both generation paths use actual catalog/config; asset tests must not rely on legacy unique doorway names.
Setup: approved plan explicitly keeps current Unity-connected checkout (feature/directional-dart-leap); preserve unrelated dirty edits.
Ruling: use the existing feature checkout as required by approved plan rather than a disconnected worktree — Unity MCP and uncommitted prerequisite prefabs belong to this checkout — cost if wrong: changes share the current feature branch.
Ruling: record Unity MCP red/green evidence directly in this ledger rather than shell-only task-done helpers — tests execute inside the connected Unity Editor — cost if wrong: helper automation is replaced by equivalent explicit records.
Task 1: complete — SubroomCatalogChecks RED missing contracts → GREEN all six choices and malformed catalogs; Unity console 0 errors. StageConfig catalog field remains unstaged with pre-existing edits for scoped integration commit.
Task 2: complete — RunLinks RED missing registration → GREEN clone/save/reload and duplicate checks; legacy SubroomPrefabChecks and WorldPauseChecks pass in Play. Persistent per-instance pair fields and generated ownership records are serialized.
Task 3: complete — generation pass RED missing → GREEN Edit+Play Run(), including deterministic choice/order, isolated RNG, both APIs, missing catalog and broken second entrance rollback, ClearStage; LevelTransitionChecks 2/2. Generator prerequisite transactional changes were already present uncommitted from this chat and are retained.
Task 4: complete — asset checks RED missing six-room catalog → GREEN six variants/physical edge/floor/label/catalog/pool. Actual SampleScene editor preview generated 10 chunks with both sides (seed 2). Extra regression RED editor-paused participant persisted disabled → GREEN by pausing only at runtime and hiding editor content. Partial index staging preserves unrelated StageConfig default/count edits.
Task 5: checks complete — GeneratedTravelChecks PASS 6/6 sides/kinds with full fades/physics, Dart+Leap costs, refill on actual landing, combo, freeze, revisit/reactivation, running fade cancellation. Full suite GREEN catalog/generation/assets + 5 legacy subroom groups + combo8/camera10/destructible7/directional24/transition2. Independent final review pending.
Final: fixed room-only removal during fade/visit — four real disable/destruction cases RED (late teleport)→GREEN, including camera/player/combo unlock; full suite green.
Final: fixed unusable return prefab contracts — catalog malformed-return check RED (random return accepted)→GREEN for random/disabled/inactive return doors and disabled collider; full suite green.
Final: isolated generator fixture now disables auto-position and asserts scene player is unchanged. Restored editor player position/body scale; saved SampleScene has no incidental diff. No temporary roots/assets remain.
Final verification: Edit catalog/link save+reload/generation/assets pass; Play catalog/generation/assets + five legacy subroom groups pass; six actual variants round-trip plus four room-only removal cases pass; combo 8/8, camera 10/10, destructible 7/7, directional 24/24, transitions 2/2. Modified scripts validate with zero errors; Unity console zero errors. Independent review complete; no deferred minors.
