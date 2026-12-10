# Dart Styles Implementation Plan

> **For agentic workers:** Implement the tasks in order in the current workspace. Follow the approved spec. Do not add or run tests unless requested; validate changed scripts and assets in Unity.

**Goal:** Add configurable Default, Explosive + Ricochet, and Charged Dart styles with style-specific charge capacities.

**Architecture:** `DartStyleConfig` is the player-selected asset containing a base capacity, multiplier, and a serialized `DartStyleRule` ScriptableObject. Each rule implements `IDartStyleRule`; `KoiMovement` owns physics and calls the rule at input, launch, and collision boundaries. `KoiStamina` gets its max charge count from the selected config and retains full refill on landing and stomp.

**Tech Stack:** Unity 6, C#, ScriptableObjects, Physics2D, Input System.

**Spec:** `docs/superpowers/specs/2026-10-29-dart-styles-design.md`

## Global Constraints

- Effective capacity is nearest whole number of base capacity multiplied by capacity multiplier, minimum one.
- Landing and successful stomps refill charges to full.
- Explosive + Ricochet burst resolves existing dart-kill targets at launch origin; wall ricochet excludes enemies.
- Explosive + Ricochet stuns player for 0.3 seconds at launch, then dart motion proceeds normally.
- Charged Dart spends one charge at wind-up start, remains in place for 0.3 seconds, faces mouse aim, and launches with increased dart power.
- Damage during Charged Dart wind-up reduces HP and starts I-frames but does not stun or cancel wind-up.
- Holding input does not increase Charged Dart power or travel.
- No tests are added or run unless the user requests them.

## Review Focus

- Missing or null style config: preserve a safe Default Dart behavior and three-charge baseline.
- Capacity scaling near half values or below one: round nearest and clamp to one.
- Charged Dart damage during wind-up: apply health damage and I-frames while preserving the wind-up timer and launch.
- Dart hits enemy near wall: only wall contacts ricochet; enemy contacts resolve once and terminate or pass according to the configured rule without enemy ricochet.
- Stamina refills after style selection: refill the selected capacity fully on both landing and stomp.

---

### Task 1: Define data-driven dart style contracts

**Files:**
- Create: `Assets/Scripts/Player/DartStyles/IDartStyleRule.cs`
- Create: `Assets/Scripts/Player/DartStyles/DartStyleRule.cs`
- Create: `Assets/Scripts/Player/DartStyles/DartStyleConfig.cs`
- Create matching Unity `.meta` files.

**Interfaces:**
- `DartStyleConfig`: serialized `DartStyleRule rule`, `int baseCapacity`, `float capacityMultiplier`; exposes `Rule` and `EffectiveCapacity`.
- `IDartStyleRule`: exposes `bool RequiresWindup`, `float WindupDuration`, `bool AllowsHold`, `float GetLaunchPower(float basePower)`, `void OnDartStarted(KoiMovement movement, Vector2 launchOrigin)`, `DartContactResponse OnWallContact(KoiMovement movement, Vector2 incomingDirection)`, and `DartContactResponse OnEnemyContact(KoiMovement movement, EnemyBase enemy)`. `DartContactResponse` has `Continue`, `Stop`, and `Reflect` values. Rule callbacks receive the `KoiMovement` context; the interface does not move the Rigidbody directly.
- `DartStyleRule`: abstract ScriptableObject base implementing `IDartStyleRule`, allowing Unity assets to reference concrete rules while `KoiMovement` consumes the interface.

- [ ] Implement the config capacity calculation with nearest rounding and minimum one; ensure missing rule can fall back to the standard behavior.
- [ ] Validate the new scripts in Unity and confirm the config type is visible to the editor.

### Task 2: Apply style capacity to stamina and player selection

**Files:**
- Modify: `Assets/Scripts/Player/KoiStamina.cs`
- Modify: `Assets/Scripts/Player/KoiMovement.cs`
- Modify: `Assets/Scripts/Player/KoiPlayer.prefab`
- Create: style config and rule assets under `Assets/Data/DartStyles/`.

**Interfaces:**
- `KoiMovement.ActiveDartStyle` exposes the selected config to stamina and dart execution.
- `KoiStamina.InitializeCapacity(int capacity)` updates max and current charges for the selected style; landing/stomp refill paths continue to fill to max.

- [ ] Add the selected style config reference to the player prefab, defaulting to a normal Dart config with capacity three.
- [ ] Initialize `KoiStamina` from the selected style; preserve full recharge at the existing ground and stomp refill sites.
- [ ] Create Default, Explosive + Ricochet, and Charged Dart configs with tunable base capacities and multipliers; set default multiplier to 1.
- [ ] Validate script compilation and inspect prefab/config references in Unity.

### Task 3: Route existing dart lifecycle through the style rule

**Files:**
- Modify: `Assets/Scripts/Player/KoiMovement.cs`
- Create: `Assets/Scripts/Player/DartStyles/DefaultDartRule.cs`
- Create matching Unity `.meta` file.

**Interfaces:**
- `KoiMovement` delegates wind-up, launch power, hold, launch, and contact decisions to `IDartStyleRule`.
- Existing default behavior remains: aimed launch, existing hold profile, current enemy kill contacts, and blocking terrain behavior.

- [ ] Replace direct dart-specific configuration reads with calls to the selected rule while retaining physics ownership in `KoiMovement`.
- [ ] Preserve Dart and Leap charge use and existing input buffering/cooldown behavior.
- [ ] Validate compilation and inspect the default style's configured values against the current player prefab values.

### Task 4: Implement Explosive + Ricochet

**Files:**
- Create: `Assets/Scripts/Player/DartStyles/ExplosiveRicochetDartRule.cs`
- Modify: `Assets/Scripts/Player/KoiMovement.cs` for rule-requested wall bounce and launch stun hooks.
- Create matching Unity `.meta` file.

**Interfaces:**
- Rule uses its `DartStyleConfig` for capacity and an authored blast radius; movement performs ricochet only for solid wall contacts and applies launch stun.

- [ ] Resolve enemies and destructibles within blast radius at the pre-movement launch origin through their existing dart kill path, once per target.
- [ ] Apply the 0.3-second launch stun, then continue normal dart movement.
- [ ] Reflect the dart direction and preserve remaining dart travel on wall contact; exclude enemies from reflection.
- [ ] Validate compilation and inspect blast/rule asset references in Unity.

### Task 5: Implement Charged Dart

**Files:**
- Create: `Assets/Scripts/Player/DartStyles/ChargedDartRule.cs`
- Modify: `Assets/Scripts/Player/KoiMovement.cs` for stationary aim-following wind-up, charge reservation, and non-stunning damage handling.
- Modify: `Assets/Scripts/Player/KoiHealth.cs` only if needed to distinguish a damage event that should not trigger hurt movement.
- Create matching Unity `.meta` file.

**Interfaces:**
- Rule requests a fixed 0.3-second wind-up and an increased launch power; `KoiMovement` reads aim continuously and prevents movement until launch.

- [ ] Consume the charge when wind-up begins and launch after 0.3 seconds if the player remains active.
- [ ] Keep player position fixed and face current mouse aim during wind-up.
- [ ] Permit damage and I-frame activation while suppressing hurt/stun movement and wind-up cancellation.
- [ ] Ignore continued button hold for charge and distance scaling.
- [ ] Validate compilation and inspect style config values in Unity.

### Task 6: Final integration check

**Files:**
- Review: `Assets/Scripts/Player/KoiPlayer.prefab`, `Assets/Data/DartStyles/`, and all modified scripts.

- [ ] Confirm no duplicate charge consumption between style wind-up and the common launch path.
- [ ] Confirm all three configs are usable from the prefab, default selection remains ordinary Dart, and each style capacity is correctly serialized.
- [ ] Run Unity script validation and check the Unity console for compile errors; do not run tests unless requested.
