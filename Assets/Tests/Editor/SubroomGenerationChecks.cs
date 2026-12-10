using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using KoiGame.Subrooms;
using KoiGame.Waterfall;

namespace KoiGame.Tests
{
    public static class SubroomGenerationChecks
    {
        public static string RunAssets()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SubroomCatalogSO>("Assets/Data/Subrooms/SubroomCatalog_Default.asset");
            SubroomCatalogChecks.Expect(catalog != null, "six placeholder room assets/catalog missing");
            SubroomCatalogChecks.Expect(catalog.Validate(out string error), error);
            for (int kind = 0; kind < 3; kind++)
                for (int side = 0; side < 2; side++)
                {
                    string path = "Assets/Prefabs/Subrooms/Subroom_" + (SubroomKind)kind + "_" + (SubroomSide)side + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    SubroomCatalogChecks.Expect(prefab != null, path + " missing");
                    var definition = prefab.GetComponent<SubroomPrefabDefinition>();
                    SubroomCatalogChecks.Expect(definition.Validate(out error) && definition.Kind == (SubroomKind)kind && definition.Side == (SubroomSide)side, error ?? "asset identity mismatch");
                    float exitX = definition.ReturnDoorway.transform.localPosition.x;
                    SubroomCatalogChecks.Expect(side == 0 ? exitX > 0f : exitX < 0f, "return doorway is on the wrong room edge");
                    SubroomCatalogChecks.Expect(definition.Room.VisualRoot.GetComponentsInChildren<Collider2D>(true).Length >= 4, "placeholder floor/boundaries missing");
                    SubroomCatalogChecks.Expect(definition.Room.VisualRoot.GetComponentInChildren<TextMesh>(true) != null, "placeholder room label missing");
                }
            var config = AssetDatabase.LoadAssetAtPath<StageConfigSO>("Assets/Data/Waterfall/StageConfig_Stage1.asset");
            SubroomCatalogChecks.Expect(config.subroomCatalog == catalog, "actual stage config has no catalog");
            var sides = new bool[2];
            foreach (var data in config.middleChunkPool)
                foreach (var binding in data.prefab.GetComponentsInChildren<SubroomChunkBinding>(true))
                    foreach (var door in binding.Doorways)
                        if (door.IsRandomEntrance)
                        {
                            sides[(int)door.Side] = true;
                            SubroomCatalogChecks.Expect(door.RoomSpawnAnchor != null && (door.Side == SubroomSide.Left ? door.RoomSpawnAnchor.localPosition.x < 0f : door.RoomSpawnAnchor.localPosition.x > 0f), "spawn anchor has wrong side");
                        }
            SubroomCatalogChecks.Expect(sides[0] && sides[1], "actual generation pool is missing Left or Right entrances");
            return "SubroomGenerationChecks assets: passed (six room contracts, physical side/exit layout, floors/boundaries/labels, configured catalog and both entrance pools)";
        }

        public static string Run()
        {
            SubroomCatalogChecks.Expect(typeof(SubroomRoom).Assembly.GetType("KoiGame.Subrooms.SubroomGenerationPass") != null,
                "transactional random-room generation pass missing");
            var fixtures = new GameObject("__GenerationFixtures"); fixtures.SetActive(false);
            var generated = new GameObject("__GenerationResult"); generated.transform.position = new Vector3(1000f, 0f);
            var generator = generated.AddComponent<WaterfallGenerator>(); generator.GenerateOnStart = false;
            SubroomCatalogChecks.Set(generator, "autoPositionPlayerAtStart", false);
            var config = ScriptableObject.CreateInstance<StageConfigSO>();
            var catalog = SubroomTestFactory.Catalog(fixtures.transform);
            var start = ScriptableObject.CreateInstance<ChunkDataSO>();
            var middle = ScriptableObject.CreateInstance<ChunkDataSO>();
            var end = ScriptableObject.CreateInstance<ChunkDataSO>();
            var randomState = UnityEngine.Random.state;
            var scenePlayer = UnityEngine.Object.FindAnyObjectByType<KoiGame.Player.KoiMovement>();
            var originalPlayerPosition = scenePlayer != null ? scenePlayer.transform.position : Vector3.zero;
            try
            {
                start.prefab = SubroomTestFactory.Chunk(fixtures.transform, "Start", false);
                middle.prefab = SubroomTestFactory.Chunk(fixtures.transform, "Middle", true);
                end.prefab = SubroomTestFactory.Chunk(fixtures.transform, "End", false);
                config.totalChunks = 4; config.subroomCatalog = catalog;
                config.startChunkPool.Add(start); config.middleChunkPool.Add(middle); config.endChunkPool.Add(end);
                UnityEngine.Random.InitState(123);
                string before = JsonUtility.ToJson(UnityEngine.Random.state);
                SubroomCatalogChecks.Expect(generator.TryGenerateStage(config, out string error, false), error);
                SubroomCatalogChecks.Expect(before == JsonUtility.ToJson(UnityEngine.Random.state), "generation consumed caller random state");
                string first = Signature(generator, true);
                UnityEngine.Random.InitState(123);
                SubroomCatalogChecks.Expect(generator.TryGenerateStage(config, out error, false), error);
                SubroomCatalogChecks.Expect(Signature(generator, true) == first, "same seed did not reproduce rooms and chunk ordering");
                var old = generator.ActiveChunks[0];
                config.subroomCatalog = null;
                SubroomCatalogChecks.Expect(!generator.TryGenerateStage(config, out error, false) && generator.ActiveChunks[0] == old && old.gameObject.activeSelf,
                    "missing catalog replaced the old stage");
                config.subroomCatalog = catalog;
                var templateDoors = middle.prefab.GetComponentsInChildren<SubroomTrigger>(true);
                var secondDoor = templateDoors[1];
                var anchor = secondDoor.MainReturnAnchor;
                SubroomCatalogChecks.Set(secondDoor, "mainReturnAnchor", null);
                SubroomCatalogChecks.Expect(!generator.TryGenerateStage(config, out error, false) && generator.ActiveChunks[0] == old,
                    "broken second entrance did not roll back the whole stage");
                SubroomCatalogChecks.Set(secondDoor, "mainReturnAnchor", anchor);
                SubroomCatalogChecks.Set(generator, "stageConfig", config);
                SubroomCatalogChecks.Set(generator, "useRandomSeed", false);
                SubroomCatalogChecks.Set(generator, "customSeed", 123);
                generator.GenerateStage();
                SubroomCatalogChecks.Expect(Signature(generator, true) == first, "GenerateStage did not use the room generation pass");
                string layout = Signature(generator, false);
                foreach (var door in templateDoors) SubroomCatalogChecks.Set(door, "isRandomEntrance", false);
                config.subroomCatalog = null;
                UnityEngine.Random.InitState(123);
                SubroomCatalogChecks.Expect(generator.TryGenerateStage(config, out error, false), error);
                SubroomCatalogChecks.Expect(Signature(generator, false) == layout, "room selection changed the waterfall chunk layout");
                generator.ClearStage();
                SubroomCatalogChecks.Expect(generator.ActiveChunks.Count == 0, "clear left active chunks");
                SubroomCatalogChecks.Expect(scenePlayer == null || scenePlayer.transform.position == originalPlayerPosition,
                    "isolated generator fixture moved the scene player");
                return "SubroomGenerationChecks: passed (stable selection/order, both generation APIs, RNG isolation, missing catalog/broken second entrance rollback, clear)";
            }
            finally
            {
                UnityEngine.Random.state = randomState;
                UnityEngine.Object.DestroyImmediate(generated); UnityEngine.Object.DestroyImmediate(fixtures);
                UnityEngine.Object.DestroyImmediate(config); UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(start); UnityEngine.Object.DestroyImmediate(middle); UnityEngine.Object.DestroyImmediate(end);
            }
        }

        private static string Signature(WaterfallGenerator generator, bool rooms)
        {
            string result = "";
            foreach (var chunk in generator.ActiveChunks)
            {
                result += chunk.Data.prefab.name + ";";
                foreach (var binding in chunk.GetComponentsInChildren<SubroomChunkBinding>(true))
                {
                    var links = (IEnumerable)typeof(SubroomChunkBinding).GetProperty("GeneratedLinks").GetValue(binding);
                    int count = 0;
                    foreach (var raw in links)
                    {
                        count++;
                        var definition = (SubroomPrefabDefinition)raw.GetType().GetProperty("Instance").GetValue(raw);
                        var entrance = (SubroomTrigger)raw.GetType().GetProperty("Entrance").GetValue(raw);
                        SubroomCatalogChecks.Expect(definition.Side == entrance.Side && definition.transform.IsChildOf(binding.transform), "wrong side or owner");
                        SubroomCatalogChecks.Expect(Vector3.Distance(definition.AlignmentAnchor.position, entrance.RoomSpawnAnchor.position) < 0.001f, "alignment failed");
                        if (!Application.isPlaying)
                            SubroomCatalogChecks.Expect(definition.Room.VisualRoot.GetComponentInChildren<Collider2D>(true).enabled,
                                "editor generation serialized a paused participant as permanently disabled");
                        if (rooms) result += definition.Kind + "/" + definition.Side + ";";
                    }
                    if (rooms) SubroomCatalogChecks.Expect(count == 2, "two doorway requests did not produce two rooms");
                }
            }
            return result;
        }
        public static string RunLinks()
        {
            var add = typeof(SubroomChunkBinding).GetMethod("TryAddGeneratedRoom");
            SubroomCatalogChecks.Expect(add != null, "persistent generated-room registration missing");
            var root = new GameObject("__GeneratedLinks"); root.SetActive(false);
            GameObject clone = null;
            const string path = "Assets/Tests/Editor/__GeneratedLinkCheck.prefab";
            try
            {
                var binding = root.AddComponent<SubroomChunkBinding>();
                var entryGo = new GameObject("Entry", typeof(BoxCollider2D), typeof(SubroomTrigger));
                entryGo.transform.SetParent(root.transform, false);
                var entry = entryGo.GetComponent<SubroomTrigger>();
                SubroomCatalogChecks.Set(binding, "doorways", new[] { entry });
                SubroomCatalogChecks.Set(entry, "isRandomEntrance", true);
                SubroomCatalogChecks.Set(entry, "mainReturnAnchor", entry.transform);
                var room = SubroomTestFactory.Room(root.transform, SubroomKind.Shop, SubroomSide.Left);
                object[] args = { entry, room, null };
                SubroomCatalogChecks.Expect((bool)add.Invoke(binding, args), "generated room rejected: " + args[2]);
                SubroomCatalogChecks.Expect(entry.DestinationRoom == room.Room && entry.ArrivalTrigger == room.ReturnDoorway,
                    "entrance not paired to its generated room");
                SubroomCatalogChecks.Expect(room.ReturnDoorway.ArrivalTrigger == entry && room.ReturnDoorway.ArrivalAnchor == entry.transform,
                    "return not paired to originating anchor");
                SubroomCatalogChecks.Expect(!(bool)add.Invoke(binding, new object[] { entry, room, null }), "duplicate entrance record accepted");
                clone = UnityEngine.Object.Instantiate(root, new Vector3(0f, 30f, 0f), Quaternion.identity);
                CheckClone(clone, root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                var loaded = PrefabUtility.LoadPrefabContents(path);
                try { CheckClone(loaded, root); }
                finally { PrefabUtility.UnloadPrefabContents(loaded); }
                return "SubroomGenerationChecks links: passed (paired instances, duplicate rejection, cloned and saved/restored links)";
            }
            finally
            {
                if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static void CheckClone(GameObject clone, GameObject original)
        {
            var binding = clone.GetComponent<SubroomChunkBinding>();
            var links = (ICollection)typeof(SubroomChunkBinding).GetProperty("GeneratedLinks").GetValue(binding);
            SubroomCatalogChecks.Expect(links.Count == 1, "generated record did not survive serialization");
            var entry = clone.transform.Find("Entry").GetComponent<SubroomTrigger>();
            var room = clone.GetComponentInChildren<SubroomPrefabDefinition>(true);
            SubroomCatalogChecks.Expect(entry.DestinationRoom == room.Room && room.ReturnDoorway.ArrivalTrigger == entry,
                "generated pairs were not remapped to local instances");
            SubroomCatalogChecks.Expect(!entry.ArrivalTrigger.transform.IsChildOf(original.transform), "clone retained original prefab links");
        }
    }

    internal static class SubroomTestFactory
    {
        internal static SubroomCatalogSO Catalog(Transform parent)
        {
            var catalog = ScriptableObject.CreateInstance<SubroomCatalogSO>();
            var pairs = new SubroomCatalogSO.RoomPair[3];
            for (int kind = 0; kind < 3; kind++) pairs[kind] = new SubroomCatalogSO.RoomPair
            { kind = (SubroomKind)kind, left = Room(parent, (SubroomKind)kind, SubroomSide.Left), right = Room(parent, (SubroomKind)kind, SubroomSide.Right) };
            SubroomCatalogChecks.Set(catalog, "entries", pairs);
            return catalog;
        }

        internal static GameObject Chunk(Transform parent, string name, bool doors)
        {
            var root = new GameObject(name, typeof(LevelChunk)); root.transform.SetParent(parent, false);
            if (!doors) return root;
            var binding = root.AddComponent<SubroomChunkBinding>();
            var array = new SubroomTrigger[2];
            for (int side = 0; side < 2; side++)
            {
                var go = new GameObject("Entrance" + side, typeof(BoxCollider2D), typeof(SubroomTrigger));
                go.transform.SetParent(root.transform, false); go.transform.localPosition = new Vector3(side == 0 ? -2.4f : 2.4f, 3f);
                var entry = go.GetComponent<SubroomTrigger>(); array[side] = entry;
                var spawn = new GameObject("RoomSpawn" + side).transform; spawn.SetParent(root.transform, false);
                spawn.localPosition = new Vector3(side == 0 ? -18f : 18f, 3f);
                SubroomCatalogChecks.Set(entry, "isRandomEntrance", true); SubroomCatalogChecks.Set(entry, "side", (SubroomSide)side);
                SubroomCatalogChecks.Set(entry, "roomSpawnAnchor", spawn); SubroomCatalogChecks.Set(entry, "mainReturnAnchor", entry.transform);
            }
            SubroomCatalogChecks.Set(binding, "doorways", array);
            return root;
        }
        internal static SubroomPrefabDefinition Room(Transform parent, SubroomKind kind, SubroomSide side)
        {
            var root = new GameObject(kind + "_" + side);
            root.transform.SetParent(parent, false);
            var room = root.AddComponent<SubroomRoom>();
            var pause = root.AddComponent<SubroomWorldPauseGroup>();
            var content = new GameObject("Content"); content.transform.SetParent(root.transform, false);
            var participant = new GameObject("PauseParticipant", typeof(BoxCollider2D)); participant.transform.SetParent(content.transform, false);
            SubroomCatalogChecks.Set(pause, "behaviours", new Behaviour[] { participant.GetComponent<BoxCollider2D>() });
            var center = new GameObject("Center").transform; center.SetParent(root.transform, false);
            var exitGo = new GameObject("ReturnDoor", typeof(BoxCollider2D), typeof(SubroomTrigger));
            exitGo.transform.SetParent(root.transform, false);
            var exit = exitGo.GetComponent<SubroomTrigger>();
            SubroomCatalogChecks.Set(exit, "sourceRoom", room);
            SubroomCatalogChecks.Set(room, "visualRoot", content);
            SubroomCatalogChecks.Set(room, "pauseGroup", pause);
            SubroomCatalogChecks.Set(room, "cameraCenter", center);
            SubroomCatalogChecks.Set(room, "arrivalAnchor", exit.transform);
            var definition = root.AddComponent<SubroomPrefabDefinition>();
            SubroomCatalogChecks.Set(definition, "kind", kind);
            SubroomCatalogChecks.Set(definition, "side", side);
            SubroomCatalogChecks.Set(definition, "room", room);
            SubroomCatalogChecks.Set(definition, "returnDoorway", exit);
            SubroomCatalogChecks.Set(definition, "alignmentAnchor", root.transform);
            return definition;
        }
    }
}
