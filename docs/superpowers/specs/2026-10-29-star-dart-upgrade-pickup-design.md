# Star Dart Upgrade Pickup Design

**Date:** 2026-10-29

## Intent

Add a reusable star pickup prefab using `Assets/Arts/StarPixel.png`. On player contact, it changes the player's dart style to a randomly selected different style, increases maximum health by one and heals one HP, and adds one charge of run-scoped maximum stamina capacity.

## Goals and boundaries

- The prefab owns a trigger collider and a configurable list of dart styles; it is not placed into a scene by this change.
- A pickup excludes the active style from its random selection when another valid style is available.
- Health and charge upgrades persist across stage transitions and return to their configured starting values when the run is restarted.
- The capacity bonus is separate from a style's own capacity so style swaps cannot erase the pickup upgrade. Style swaps preserve current charges, clamped to the new capacity; collecting the charge upgrade also adds one current charge.
- Health increase heals exactly one HP, capped at the new maximum.
- Repeated pickup contacts cannot grant the same pickup twice.

## Approaches considered

1. **Serialized style list on the pickup (selected):** Explicit, reusable, and designer-configurable. The pickup can select a new style without loading assets dynamically.
2. **Runtime asset discovery:** Automatically finds every style asset, but creates a hidden project-wide dependency and makes the pickup's possible outcomes less visible in the Inspector.
3. **Change the player's style capacity directly:** Small initial change, but a later style change would overwrite the added capacity. This conflicts with the desired persistent upgrade.

## Implementation outline

- Add player APIs for changing style and applying run-scoped health and stamina capacity bonuses.
- Reset bonuses through the existing new-run restart path while preserving them during ordinary stage transitions.
- Add a configurable star pickup behaviour and prefab with `StarPixel.png`, a trigger collider, and the three current style assets.
- Keep item effects and style choice isolated from the later shop/gambling systems.

## Calls left to implementation

- Use the existing `KoiHealth` and `KoiStamina` events so HUDs refresh through their current update paths.
- Use a trigger collider on the pickup and detect `KoiMovement` on the touching player.
- The pickup destroys itself after the successful grant; it does not add collection audio or animation in this step.
