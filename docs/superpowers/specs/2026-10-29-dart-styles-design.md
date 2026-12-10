# Dart Styles Design

## Intent

Add configurable dart styles to Project Koi. The player prefab selects the active style, and the existing movement system delegates dart-specific behavior through an interface so future styles can be added without growing a style switch in `KoiMovement`.

## Design

- `DartStyleConfig` is a ScriptableObject assigned on the player prefab. It references an implementation of the dart-style rule interface and defines that style's base charge capacity and capacity multiplier. Explosive + Ricochet also has a configurable blast radius.
- Effective charge capacity is the nearest whole number of `base capacity × capacity multiplier`, with a minimum of one. The default style preserves the current capacity of three.
- `KoiStamina` uses the active style's effective capacity. Landing and successful stomps continue to refill all charges.
- The dart rule interface supplies launch behavior and style-specific collision handling to `KoiMovement`; the normal Dart remains available as the default style.
- **Explosive + Ricochet:** create an area burst at the player's position when darting begins, resolving enemies and destructibles in range through their existing dart-kill path. The player is stunned and cannot control movement for 0.3 seconds at launch, then the dart proceeds normally. The dart can bounce from walls, never from enemies.
- **Charged Dart:** on input, spend a charge immediately, stay in place for a fixed 0.3-second wind-up, continuously face the mouse aim, then launch with increased dart power. Damage during wind-up still reduces HP and starts invincibility frames, but does not interrupt or stun the player (hyper armor). Holding the input does not extend range or charge power.

## Scope

Includes style configuration, player-prefab selection, stamina capacity integration, default style compatibility, and the two requested styles. Existing refill triggers remain unchanged. UI, style pickups, and additional styles are outside this change.

## Validation

Compile in Unity and verify the default, Explosive + Ricochet, and Charged Dart behaviors, including charge capacity/refill, launch timing, aim facing, wall bounce, and enemy collision behavior.
