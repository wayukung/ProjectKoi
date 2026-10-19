# Reusable subrooms in chunks

Use `Assets/Prefabs/Waterfall/Chunk_Subroom_Demo.prefab` for a Left entrance and `Chunk_Subroom_Right.prefab` for a Right entrance. Nest `Assets/Prefabs/Subrooms/SubroomChunkModule.prefab` or `SubroomChunkModule_Right.prefab` inside other chunks to reuse their doorway metadata. Rooms are selected and spawned separately after the waterfall chunks are placed. SampleScene contains an explicitly generated preview using the actual stage config.

Each `SubroomChunkBinding` owns its explicit fixed `Rooms`/`Doorways`, `Main World Pause Group`, and serialized generated-room links. On activation it resolves the scene's `SubroomController`, registers its fixed and generated rooms, and binds main-world endpoints. Deactivation unregisters without rerolling or destroying room state. Stage replacement/clear destroys the owning chunks and generated rooms. The controller has no scene-wide subroom list.

## Doorway references

For a random-room entrance, enable `Is Random Entrance`, choose `Side`, and assign its `Room Spawn Anchor` and `Main Return Anchor`. Left/Right means the doorway's side of the main waterfall. Put Room Spawn Anchor outside the corridor on that side and Main Return Anchor inside the doorway's BoxCollider2D. Leave destination/arrival links empty: generation fills them on the spawned instance. Add the entrance to its binding's explicit Doorways array. Return doors in room prefabs must not be random entrances.

Fixed room pairs remain supported: assign the local destination/paired return door and arrival anchors explicitly. Empty source/destination means the main world after binding. Keep both doors' legacy Controller fields empty in prefabs; the binding supplies the scene service.

## Room catalog and placeholders

`Assets/Data/Subrooms/SubroomCatalog_Default.asset` maps StyleChange, Shop, and Gambling to six `Subroom_<Kind>_<Side>.prefab` assets. Generation chooses a type with equal probability, then uses that side's explicit prefab. Every requesting doorway receives one independently selected room; revisiting keeps the same instance. Left rooms have their return door at the right-facing edge, and Right rooms the opposite.

Each prefab's `SubroomPrefabDefinition` identifies its Kind/Side, room, return doorway, and alignment anchor. Generation translates its alignment anchor onto Room Spawn Anchor, then pairs both ends with that specific chunk doorway. Each placeholder includes a floor, boundaries, a camera center, and a world-space type label. Future style/shop/gambling components belong under the content root; generation does not implement their gameplay or UI.

## Content and pausing

Keep the binding, room metadata, pause groups, doors, and anchors outside the room's `Visual Root`. Place the room's graphics and colliders inside that root. The controller hides dormant room content while retaining the metadata and doorway registry.

Assign only the current chunk's main-world enemy behaviours, bodies, and shader participants to its `Main World Pause Group`. Assign subroom participants to that room's own pause group. Exclude player, camera, HUD, controller, binding and doorways. Each participant should belong to one pause group. The scene main-world group continues to own shared objects such as the waterfall shader.

Entering any main-world doorway freezes all registered chunk main-world groups plus the scene group. Subrooms run after leaving their arrival doorway; the main world remains frozen throughout the visit. Combo landing resets remain suppressed in all subrooms and doorways. Player landing, stamina, Dart and Leap continue normally.

Each room uses its own explicit `Camera Center` for camera lock and horizontal player bounds. Returning restores the main-world camera and bounds, places the player in the originating doorway, and resumes the main world only after they leave it.

Removing or disabling a room during its entry fade cancels travel. Removing an occupied room returns the player to the saved main-world arrival position and releases camera, input, combo protection, and world pause. Unavailable destinations are excluded from interaction. Catalog validation rejects random return doors and disabled room/return-door components or colliders.

## Generation

`StageConfig_Stage1.subroomCatalog` references the default catalog. Its middle pool includes Left `ChunkData_Mid_Subroom` and Right `ChunkData_Mid_Subroom_Right`, each with weight 7.5 (combined previous subroom weight 15), middle-slot eligibility, and no consecutive repeats of the same data asset. A doorway-bearing chunk or particular room type is not guaranteed each stage. All six slots of `RunConfig_Default` currently share this stage config.

Both the editor Generate Stage button and runtime TryGenerateStage prepare inactive chunks, select rooms using a separate deterministic random stream, validate/link everything, then commit the stage. Missing catalogs or malformed prefab/entrance references preserve the previous stage and return an error. Stages with no requesting doorways do not require a catalog.

Activation only registers existing links; it never creates rooms. For manually placed random entrances, run explicit generation before play/interaction rather than expecting OnEnable to populate them. Editor-generated links are serialized, so entering Play does not duplicate them. The run controller may explicitly replace the editor preview when starting a new run, as before.

Keep physical room layouts apart: two instances are offset by their chunk positions, and additional rooms inside a chunk need distinct authored offsets. Content and state are preserved across visits; visits do not instantiate a fresh room or reset health, points, or combo.

## Verification

`SubroomCatalogChecks.Run()` verifies controlled choices and malformed catalogs. `SubroomGenerationChecks.RunLinks()`, `Run()`, and `RunAssets()` cover serialized instance links, both generation paths, deterministic choices, rollback, all six assets, and actual configuration. In Play, `SubroomPrefabChecks.Run()` retains fixed-pair regressions, and `RunAssetTransfers()` now explicitly populates the saved chunk prefab before exercising full fades and physics. `SubroomGeneratedTravelChecks` exercises all six generated variants and lifecycle behavior.
