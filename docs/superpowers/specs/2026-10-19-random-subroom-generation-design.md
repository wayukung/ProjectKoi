# Random subroom generation by doorway side

Date: 2026-10-19
Status: Approved and implemented; verification recorded in the implementation plan.

## Purpose and scope

After waterfall chunks are generated, populate each random-room doorway with a separately authored subroom prefab matching the doorway's side. The three room types are Style Change, Shop, and Gambling. Each has a Left and Right variant.

This change implements generation, linking, and placeholder interiors only. The user explicitly deferred style pickups, item selection, purchases, gambling rules, and all associated UI. Future content components can read the room type or be attached to the room content root without becoming dependencies of the generator or transition controller.

Preserve existing doorway freeze, black fades, fixed subroom cameras, destination-specific movement bounds, combo protection, active player states, and return to the originating doorway.

## Approach

Use a stage-referenced catalog of explicit prefab references and a generation pass that runs after chunk selection/placement and before the new stage becomes interactive.

Alternatives considered:

- Embedding all six variants in every chunk would duplicate inactive content and keep chunk authoring coupled to room contents.
- A flat pool of room prefabs would make room-type probabilities change whenever more variants were added. Selecting the type first keeps the initial three types equally likely.
- A catalog plus a separate generation pass keeps chunks small, room content reusable, and room selection independent of chunk selection. This is the selected design.

## Authoring contracts

### Doorways inside chunk prefabs

The existing chunk-side doorway gains a serialized Left/Right side field. Left/Right always refers to the doorway's side of the main waterfall, not the position of the return door inside the subroom.

A random-room doorway also has an explicit room spawn anchor, placed outside the main playable corridor on its authored side, and an explicit main return anchor inside its own trigger. These anchors remain children of the chunk prefab, so repeated chunk instances have independent world positions.

Keep a distinction between chunk entrances that request a random room and room return doorways. Return doorways never request another generated room. Existing fixed room pairs remain supported; migrating the current demo explicitly opts its entrance into random generation.

### Room catalog

A `SubroomCatalogSO` asset contains one definition for each of the three room types, with explicit Left and Right prefab references. Initially there are exactly six room prefabs. Selection is uniform across the three types, followed by the matching side reference; no weights or content-specific eligibility rules are introduced in this pass.

`StageConfigSO` holds the explicit catalog reference. Chunks contain local doorway/anchor references, not scene controller references or copies of the catalog. The current `StageConfig_Stage1` is wired to the new catalog; all six entries of `RunConfig_Default` currently share that stage configuration.

### Room prefab

Each prefab contains:

- A root component identifying its room type and side.
- Its `SubroomRoom`, explicit camera-center anchor, and pause group.
- A visual/content root containing placeholder floor, boundary colliders, and a visible type label.
- Its explicit return doorway and arrival anchor inside that doorway.
- An alignment anchor defining where the prefab attaches to the chunk's off-corridor room spawn anchor.

The generator translates the prefab to align these anchors in world space. It does not infer attachment points from object names or mirror arbitrary transforms at runtime. Left and Right are separately authored prefab variants; shared content may use a common prefab base.

Keep metadata, binding, pause groups, doors, and anchors outside switchable content roots, following the existing reusable-room contract. Each placeholder has enough walkable ground to stand, land, Dart and Leap, plus boundaries that keep the player inside it. The three interiors are distinguishable by labels and simple placeholder visuals, not implemented gameplay.

## Generation flow

1. Select and instantiate the stage's chunk prefabs using the existing chunk selection rules.
2. Collect random-room entrance references from the spawned chunk bindings in stable chunk order and local doorway-list order.
3. Validate the referenced catalog and required prefab contracts before committing a replacement stage. Validate side, return door, arrival anchor, room reference, camera center, alignment anchor, and content/pause references.
4. For each entrance, choose one of Style Change, Shop, or Gambling with equal probability; select that type's matching side prefab.
5. Instantiate the selected room as a child owned by that chunk instance, align it to the explicit room spawn anchor, and create the runtime entrance/return links. Do not mutate the source prefab asset's serialized references.
6. Add the room and its return doorway to that chunk binding's runtime registration. Hide dormant room content and pause its participants before the player can interact with the stage.
7. Commit the completed stage, then continue existing player placement, borders, and stage lifecycle events.

Both `Generate Stage` in the editor and runtime `TryGenerateStage` must perform the room pass. An editor-generated stage retains its selected room instances when Play begins; registration does not reroll or duplicate them. Manually placing a chunk does not silently generate content during `OnEnable`; the generator or explicit generation tooling owns creation, while activation owns registration only.

Use a separate deterministic room-selection random stream derived from the generation operation's seed/state. Room choices must not consume the chunk-selection stream or alter the selected waterfall chunk layout. Repeating the same generation inputs yields the same room choices. A new stage-generation operation can select new rooms.

## Lifetime and interaction

- Generate one room instance per requesting entrance for that stage generation. Doorway entry and revisits do not roll again or instantiate duplicates.
- Two copies of the same chunk prefab have independently selected and linked room instances. Multiple requesting doorways in one chunk each have their own room instance.
- Every return door goes to the particular chunk entrance that spawned its room, using that entrance's main return anchor. It must not resolve to a shared main-world default anchor.
- Selection type is independent between entrances; this pass does not guarantee a minimum room count, all three types per stage, or nonrepeating adjacent types. The existing stage pool still determines how many entrance-bearing chunks appear.
- The camera locks to the generated destination room's explicit center and uses its horizontal bounds. Returning restores main-world camera follow and bounds.
- Main-world participants stay frozen during a visit. Landing resets remain suppressed in any doorway and throughout any subroom visit. Ground landing still refills stamina; Dart and Leap still consume charges.
- Room state persists while revisiting it. Future content components own their own item stock, pickup state, and gambling state.
- Deactivation unregisters the chunk's fixed and generated room links. Destruction/regeneration removes its generated room instances. Existing cancellation behavior must prevent stale teleports, stuck fades, or permanent freeze when an entrance or room disappears during a transfer.

## Failure behavior

A stage with no requesting doorways does not require a catalog. A stage with requesting doorways requires all three room types and both side variants to have valid prefab contracts; missing configuration produces an actionable error naming the entry/prefab/field. It does not substitute the opposite side or silently drop a room type.

If selection, validation, instantiation, or runtime linking fails, remove the attempted replacement chunks/rooms and keep the previous live stage intact. Editor generation validates before clearing the previous result. No incomplete entrance becomes available to the player.

Multiple rooms must occupy distinct authored spawn locations. The author is responsible for placing spawn anchors far enough apart and outside the waterfall corridor; the generator aligns explicit anchors rather than implementing spatial packing.

## Integration and migration

- Extend doorway metadata with side and random-entrance authoring fields.
- Add room prefab metadata and a catalog asset type; keep content interactions out of these components.
- Extend chunk bindings to include generated rooms and runtime paired links alongside existing fixed pairs.
- Integrate room generation with both existing waterfall generation paths before activation/commit. Keep existing stage-transition conflict guards and events.
- Replace the fixed embedded room in `Chunk_Subroom_Demo` with requesting entrance metadata; provide reusable Left and Right chunk entrance variants so both sides are demonstrated.
- Wire the actual stage configuration and chunk data/pools to the new reusable generation setup. Retain the existing ordinary chunk options and total chunk count.
- Migrate SampleScene's demonstration to an explicitly generated setup so its doorway remains functional and does not depend on an obsolete embedded destination.

## Verification

Use deterministic checks and real Unity generation/travel tests:

1. A Left entrance only receives a Left room; Right only receives Right, across all three types.
2. Exercise all six prefab contracts and confirm the catalog references real assets.
3. Room selection is deterministic for repeated seeds and does not change the chunk sequence. Verify the three type choices through controlled random inputs instead of a flaky statistical probability threshold.
4. Two instances of one chunk and multiple doorways in one chunk receive distinct instance-local return links.
5. Generate through the actual configured stage in editor and Play mode, including the transactional runtime path. Verify instantiated rooms and bound doors, not just pool membership.
6. Enter and leave generated rooms through full fades and physics steps. Check correct camera/bounds, main-world freezing, combo preservation, stamina behavior, and placement inside the originating frozen doorway.
7. Revisit a room without rerolling or duplicating it. Disable/re-enable a generated chunk without creating another room.
8. Regenerate/clear a stage and interrupt a real transfer during chunk removal. Check removal of rooms/registrations and absence of stale teleports or stuck fade/freeze state.
9. Reject missing/mismatched catalog entries or broken prefab references while preserving the previous stage.
10. Run existing subroom, movement, combo, camera-shake, destructible, and stage-transition checks; validate modified scripts and check Unity console.
