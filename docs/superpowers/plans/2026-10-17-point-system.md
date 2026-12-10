# Point System Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. Execution method is awaiting user selection.

**Goal:** Add physical enemy reward orbs, smooth nearby collection, and a run-based point balance displayed at the top right and usable by a later shop.

**Architecture:** PointWallet holds economy rules independently of Unity. PointSystem owns the run wallet and live drops; EnemyPointDrop translates a guarded enemy death event into a physical orb. PointCollector supplies player eligibility and ranges; PointOrb handles movement/collection; PointHUD observes balance changes.

**Tech Stack:** Unity 6, C#, Rigidbody2D/Physics2D, existing Unity UI Canvas/Image/Text, Unity MCP. Preserve the project's established Unity 2022 conditional velocity API.

**Spec:** [Point System Design](../specs/2026-10-17-point-system-design.md)

## Global Constraints

- Points persist between stages and reset when a new run starts; no saved currency.
- Each enemy kill drops one orb with a configurable integer point value; default 1, zero disables drops.
- Award only on collection, exactly once per orb.
- Scale each axis to `2.5 + (value - 1) * 0.25` for positive values.
- Orbs collide with Ground, Border, and SolidObstacle during falling and attraction.
- Preserve Assets/VFX/PointOrb.prefab's sprite and material.
- Keep economy, physics, rendering, and combat responsibilities separate.
- Explicitly serialize scene/prefab references and tuning; do not rely on changed field initializers updating existing components.
- Validate modified scripts with Unity MCP or the Unity console; preserve all pre-existing workspace edits.
- This plan prepares a spending interface; it does not build the shop.

## Review Focus

1. Repeated Dart/Stomp callbacks and chunk destruction must not create duplicate or cleanup-generated rewards (Task 3).
2. High-speed attraction against thin terrain must not tunnel or award through a wall (Task 2).
3. Dead, disabled, missing, or transitioning collectors must not receive points (Tasks 2 and 4).
4. Failed stage replacement must preserve existing orbs and balance; restart must clear both (Task 4).
5. Serialized timing/tuning and inactive HUD re-enable must behave according to the active scene values (Tasks 4 and 5).

## File Map

| File | Action and responsibility |
| --- | --- |
| Assets/Scripts/Points/PointWallet.cs | Create: balance and safe spending API |
| Assets/Scripts/Points/PointSystem.cs | Create: scene service, spawn registry, run lifecycle |
| Assets/Scripts/Points/PointCollector.cs | Create: player target, collection eligibility and ranges |
| Assets/Scripts/Points/PointOrb.cs | Create: physical scatter, attraction, value, scaling, pickup |
| Assets/Scripts/Points/EnemyPointDrop.cs | Create: per-enemy reward and event subscription |
| Assets/Scripts/UI/PointHUD.cs | Create: event-driven counter |
| Assets/Scripts/Predators/EnemyBase.cs | Modify: single guarded instance death event |
| Assets/VFX/PointOrb.prefab | Modify: physics and orb component; retain art/material |
| Assets/Scripts/Player/KoiPlayer.prefab | Modify: PointCollector |
| Assets/Prefabs/Enemies/*.prefab | Modify: EnemyPointDrop and serialized default value |
| Legacy enemy prefab paths discovered by EnemyBase component | Modify: EnemyPointDrop for StaticEnemy and ChasingEnemy too |
| ProjectSettings/TagManager.asset | Modify: dedicated PointOrb layer in an unused slot |
| ProjectSettings/Physics2DSettings.asset | Modify: PointOrb collision pairs only |
| Assets/Scenes/SampleScene.unity | Modify: explicit service/collector wiring and top-right HUD |
| Assets/Tests/Editor/PointSystemChecks.cs | Create: focused checks using existing static-check harness convention |
| AGENTS.md and PROJECT_CONTEXT.md | Modify: economy rules, configuration locations, verification |

Unity generates matching .meta files. Do not create a second orb material or a
second Canvas. No changes to KoiMovement or transition timings are planned.

## Verification Harness

Extend one Editor-only static harness as tasks progress:

- `KoiGame.Tests.PointSystemChecks.RunWalletChecks() -> string`
- `KoiGame.Tests.PointSystemChecks.RunPlayModeChecks(PointSystem system) -> IEnumerator`
- `KoiGame.Tests.PointSystemChecks.LastPlayModeReport -> string`

Use local fixture objects and temporary cloned assets. Restore test overrides in
finally blocks and delete fixtures after assertions. Do not mutate saved reward,
range, or stage configurations merely to run checks.

Wallet invocation through Unity MCP execute_code:

```csharp
return KoiGame.Tests.PointSystemChecks.RunWalletChecks();
```

Play Mode invocation on the scene service:

```csharp
var system = UnityEngine.Object.FindAnyObjectByType<KoiGame.Points.PointSystem>();
system.StartCoroutine(KoiGame.Tests.PointSystemChecks.RunPlayModeChecks(system));
return "Point system checks started";
```

Read LastPlayModeReport after completion. Required success output is the
applicable check group with `0 failed`; the report must explicitly remain
`running` until all coroutine assertions finish. Log each failure with its name.

### Task 1: Run wallet and service boundary

**Files:** PointWallet.cs, PointSystem.cs, PointSystemChecks.cs.

**Interfaces:**
- Produce PointWallet: `int Balance`, `event Action<int> BalanceChanged`, `bool AddPoints(int amount)`, `bool TrySpend(int amount)`, `void Reset()`.
- Produce PointSystem: `PointWallet Wallet`, `void BeginNewRun()`; later tasks extend this same service.

- [ ] Write wallet checks: initial 0; AddPoints(5) gives 5; TrySpend(2) gives 3; insufficient and nonpositive operations change nothing; exactly one notification per successful change; Reset emits only when necessary; adding beyond int.MaxValue is rejected without wraparound.
- [ ] Run checks against the new contracts and record the expected failure before implementation.
- [ ] Implement the plain wallet and scene service initialization. BeginNewRun resets the existing wallet instance, so subscribers retain their reference.
- [ ] Run RunWalletChecks through Unity MCP and confirm 0 failed; validate both scripts and inspect compilation output.
- [ ] Review the diff for unrelated changes; record task verification. If committing, stage only task-owned files and their .meta files, never the existing dirty workspace wholesale.

### Task 2: Physical orb and collector

**Files:** PointOrb.cs, PointCollector.cs, PointSystem.cs, PointOrb.prefab, KoiPlayer.prefab, TagManager.asset, Physics2DSettings.asset, PointSystemChecks.cs.

**Interfaces:**
- Consume PointSystem.Wallet and PointWallet.AddPoints.
- Produce PointCollector: `bool CanCollect`, `Vector2 CollectionPosition`, `float AttractionRange`, `float CollectionRange`; serialize service and player references.
- Produce PointOrb: `int PointValue`, `void Initialize(PointSystem owner, PointCollector collector, int value)`.
- Extend PointSystem: `PointOrb SpawnPointOrb(Vector2 position, int value)`, `void ClearOrbs()`, `internal void RegisterOrb(PointOrb orb)`, `internal void UnregisterOrb(PointOrb orb)`.

- [ ] Add coroutine checks for scale/value pairs (1,2,3,5), delayed attraction, no attraction outside range, collection once, and a placed test orb initialized at Start.
- [ ] Add terrain fixtures separately on Ground, Border, and SolidObstacle: falling orb rests outside each collider; attracted orb stays outside each; a fast orb at a thin wall cannot tunnel or collect through it. Assert no force is applied to player/enemy bodies.
- [ ] Add eligibility checks for hurt and Leap (allowed), and death, disable, missing target, and transition suspension (not allowed).
- [ ] Run the new checks to establish failing behavior before implementing the components.
- [ ] Implement the spec's scatter, explicit gravity, capped velocity, smooth acceleration, terrain-respecting pickup, and one-shot collection. For rejected wallet addition, leave the orb uncollected and release its collection guard.
- [ ] Add PointOrb layer using the current unused slot discovered through Unity MCP. Allow its terrain pairs only; leave all other pre-existing layer relationships untouched.
- [ ] Use Unity MCP prefab editing to add a solid CircleCollider2D, continuous Dynamic Rigidbody2D with gravityScale 0 and frozen rotation, and PointOrb. Save explicit initial settings from the spec, including local scale 2.5 and radius 0.04.
- [ ] Add and configure PointCollector on KoiPlayer with attraction range 2.5 and collection range 0.18. Implement selected gizmos. Scene references are wired in Task 5.
- [ ] Run the physical/collector checks and confirm 0 failed; validate all changed scripts. Review only this task's changes.

### Task 3: Enemy rewards through one guarded death event

**Files:** EnemyBase.cs, EnemyPointDrop.cs, enemy prefabs, PointSystemChecks.cs.

**Interfaces:**
- Consume PointSystem.SpawnPointOrb(Vector2,int).
- Add EnemyBase instance event `public event Action<EnemyBase> Killed`.
- Produce EnemyPointDrop with serialized `pointValue` (default 1, minimum 0) and optional scene PointSystem reference.

- [ ] Add checks: lethal TakeDamage, valid Stomp, and active Dart kill each produce one orb; nonlethal damage produces none; repeated callbacks produce one; Destroy/disable/chunk clear produce none; value 0 produces none; value 5 produces one orb worth 5 at scale 3.5.
- [ ] Run those checks and record the expected failure.
- [ ] Emit Killed only inside OnDeath's existing isDestroyed guard after disabling enemy hurtboxes and before Destroy. Do not introduce additional contact or attack detection.
- [ ] Implement EnemyPointDrop lifetime subscription and a one-shot guard. Resolve the scene PointSystem on demand when the prefab reference is empty. Handle missing service safely with a useful single warning.
- [ ] Use Unity MCP to find every authored EnemyBase prefab, including legacy StaticEnemy/ChasingEnemy and four Dart/Stomp variants. Add EnemyPointDrop and serialize Point Value = 1. Preserve combat, SFX, speed, and art settings.
- [ ] Run reward checks, validate EnemyBase/EnemyPointDrop, and confirm no new combat regression or duplicate award. Review the affected prefab diff.

### Task 4: Stage cleanup and run reset

**Files:** PointSystem.cs, PointSystemChecks.cs. Consume existing LevelTransitionController events without changing fade sequencing.

**Interfaces:**
- Consume OnStageStarted(int level,int stage), OnRunCompleted, PointCollector.CanCollect, and PointSystem.ClearOrbs.
- Complete PointSystem.BeginNewRun: clear all registered orbs, then reset wallet.

- [ ] Add lifecycle checks: normal stage start clears live drops and retains points; stage 1-1 clears drops and resets points; completion clears drops and retains points; re-enabling the service does not add duplicate subscriptions.
- [ ] Add a failed-generation integration check with a temporary invalid next-stage config: no stage-start event, existing drops and balance retained, normal collection resumes after suspension is lifted. Restore original config.
- [ ] Run the new checks before lifecycle implementation and record failures.
- [ ] Subscribe to explicitly wired transition events in OnEnable, unsubscribe in OnDisable, and implement rules from the spec. Registry cleanup must disable colliders/physics before deferred Destroy and tolerate already-destroyed orbs.
- [ ] Run lifecycle checks and the existing transition check harness. Verify by a real stage transition, final completion, and Restart in Play Mode; restore the original run configuration afterward.
- [ ] Validate changed scripts and inspect Unity console; record evidence and review the focused diff.

### Task 5: HUD and complete SampleScene wiring

**Files:** PointHUD.cs, SampleScene.unity, PointSystemChecks.cs, AGENTS.md, PROJECT_CONTEXT.md.

**Interfaces:**
- Consume PointSystem.Wallet, PointWallet.BalanceChanged, PointOrb prefab, and scene collector/controller references.
- Produce PointHUD with serialized PointSystem, Image, and Unity UI Text references.

- [ ] Add HUD checks: initial 0; collect value 5 displays 5; spend 2 displays 3; disabled/re-enabled HUD refreshes to current balance without duplicate UI or event handlers; new run displays 0.
- [ ] Run the checks before implementing the HUD and record the expected failures.
- [ ] Implement PointHUD event subscription, initial display, re-enable refresh, and cleanup. Use the existing legacy Unity UI convention.
- [ ] Use Unity MCP to author PointSystem root and explicit service/collector/controller references in SampleScene. Ensure the scene's existing KoiPlayer prefab instance has PointCollector and its required references.
- [ ] Author Canvas/PointHUD: top-right anchors, 220 x 56 size, (-24,-24) offset, 36 x 36 orb icon, right-aligned white 32-point number. Preserve existing overlays and make their draw order higher than this HUD.
- [ ] Ensure the existing placed PointOrb test instance receives new prefab behavior; check for overrides that suppress components/settings. Preserve its intended test placement.
- [ ] Save scene/prefabs. Reload and inspect actual serialized references and tuning through Unity MCP before Play Mode; do not infer settings from source defaults.
- [ ] Run all wallet/play-mode/HUD checks and relevant existing combat/transition checks, validate changed scripts, and inspect Unity console. Use bounded waits with progress updates.
- [ ] Visually inspect a real enemy kill, scattered falling orb, smooth moving-player pickup, terrain obstruction, top-right HUD at two aspect ratios, stage transition, and Restart. Report any visual check that could not be performed separately from automated checks.
- [ ] Update AGENTS.md and PROJECT_CONTEXT.md with lifecycle, value/scale formula, shop API, and exact Inspector locations. Record checks and known limitations in the execution ledger.

## Final Review and Handoff

- [ ] Self-check plan implementation against every acceptance item in the spec.
- [ ] Follow the selected execution skill's review requirements and address material findings; do not claim completed QA from source validation alone.
- [ ] Inspect `git diff --check` for owned changes and separate existing Unity serialization whitespace from introduced errors.
- [ ] Deliver a short user summary: what works, where to tune reward/range/physics/HUD, verification performed, and remaining limitations.

Recommended execution: Native in the current session. The five tasks share
service and lifecycle contracts, so implementing them sequentially keeps scene
wiring and physics verification coordinated. Subagent-driven execution is also
available if the user prefers independent task review.
