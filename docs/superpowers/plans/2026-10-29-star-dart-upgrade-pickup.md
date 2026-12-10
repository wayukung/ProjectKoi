# Star Dart Upgrade Pickup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Create a reusable star pickup that grants a different random dart style, +1 maximum HP and 1 HP heal, and +1 run-scoped maximum/current charge.

**Architecture:** The pickup holds an explicit list of style configs and applies upgrades through player APIs. Health and stamina keep run-scoped bonuses separate from their configured/style-derived bases; the existing restart path clears bonuses and restores the player's configured starting style, while stage transitions preserve them.

**Tech Stack:** Unity 2D, C#, ScriptableObject dart styles, prefab asset, SpriteRenderer, trigger collider.

**Spec:** `docs/superpowers/specs/2026-10-29-star-dart-upgrade-pickup-design.md`

## Global Constraints

- Preserve each DartStyleConfig's effective base capacity and add the pickup capacity as a separate run bonus.
- A style roll excludes the currently active style when at least one other valid style is assigned.
- Maximum health increases by 1 and current health gains 1, capped at the new maximum.
- A pickup charge upgrade increases max charges and current charges by 1.
- Health and capacity bonuses persist through stage changes and reset when RestartRun is called.
- Use the project's native Unity Input/Physics2D and event-driven health UI patterns; add no external dependencies.
- Do not add or run automated tests; verify compilation and Unity console only.

## Review Focus

- Empty or null style list: still grant the two stat upgrades once without throwing.
- One valid style matching the active style: keep that style and still grant stats.
- Switching to a style with lower or higher base capacity: preserve current charges within the new maximum and retain run bonus.
- Repeated trigger callbacks: apply pickup only once.
- Stage transition versus run restart: preserve bonuses on stage changes and clear them only on restart.

---

### Task 1: Add run-scoped health upgrade APIs

**Files:**
- Modify: `Assets/Scripts/Player/KoiHealth.cs`

**Interfaces:**
- Produce `AddRunMaxHealth(int amount, int healAmount)`: increase run max HP and heal by the specified amount, capped at the new maximum.
- Produce `ResetRunHealth()`: clear run max-HP bonuses, restore configured base max HP, and refill health.
- Preserve `ResetHealth()` behavior for existing callers unless moved to the run reset path.

- [x] Store the configured starting max HP and run bonus separately.
- [x] Raise `OnHealthChanged` with the final current/max values after upgrades and run reset.
- [x] Keep death and invincibility semantics unchanged.
- [x] Validate the script and inspect the diff.

### Task 2: Support style changes and run-scoped charge capacity upgrades

**Files:**
- Modify: `Assets/Scripts/Player/KoiMovement.cs`
- Modify: `Assets/Scripts/Player/KoiStamina.cs`

**Interfaces:**
- Produce `KoiMovement.ApplyDartStyle(DartStyleConfig style)`: set the active style and update stamina's style-derived base capacity.
- Produce `KoiMovement.ResetRunDartUpgrades()`: restore the configured starting style and clear the stamina run bonus.
- Produce `KoiStamina.AddRunCapacity(int amount)`: grow run max charges and current charges by the amount.
- Produce `KoiStamina.SetStyleCapacity(int capacity)`: update style-derived capacity while preserving current charges up to the new maximum.
- Produce `KoiStamina.ResetRunCapacityBonus(int styleCapacity)`: clear bonus and reset base capacity/current charges.

- [x] Keep style base capacity and run bonus distinct so subsequent style changes preserve the bonus.
- [x] Capture the starting style before any pickup can change it.
- [x] Ensure normal stage refill continues to refill the complete upgraded capacity.
- [x] Validate scripts and inspect the diff.

### Task 3: Implement and create the reusable pickup prefab

**Files:**
- Create: `Assets/Scripts/Player/StarDartUpgradePickup.cs`
- Create: `Assets/Scripts/Player/StarDartUpgradePickup.cs.meta` (Unity-generated)
- Create: `Assets/Prefabs/Pickups/StarDartUpgradePickup.prefab`
- Create: `Assets/Prefabs/Pickups/StarDartUpgradePickup.prefab.meta` (Unity-generated)

**Interfaces:**
- Consume `KoiMovement.ApplyDartStyle`, `KoiMovement.ActiveDartStyle`, `KoiHealth.AddRunMaxHealth`, and `KoiStamina.AddRunCapacity`.
- Serialize a list of `DartStyleConfig` assets and upgrade amounts (defaults: +1 max HP, +1 HP, +1 charge).

- [x] Select uniformly from valid non-active styles; if none exist, leave the style unchanged but still apply stat upgrades.
- [x] On first `KoiMovement` trigger only, apply style and stats, then destroy the pickup.
- [x] Create a prefab with `SpriteRenderer` referencing `Assets/Arts/StarPixel.png`, a trigger collider, and the pickup component.
- [x] Assign the three existing style configs to the prefab list.
- [x] Inspect prefab hierarchy and component references in Unity.

### Task 4: Reset upgrades on run restart and verify Unity state

**Files:**
- Modify: `Assets/Scripts/Waterfall/LevelTransitionController.cs`

- [x] In `RestartRun`, call the movement and health run-reset APIs before generating the new run; preserve existing stage-transition behavior.
- [x] Request Unity script compilation and validate modified scripts.
- [x] Confirm Unity console has no compile errors and the prefab asset references its sprite and all three dart styles.

---

**Verification:** Use Unity MCP script validation, compilation, console error query, and prefab inspection. No automated test suite is added or run.
