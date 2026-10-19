using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomGenerationChecks
    {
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
        internal static SubroomPrefabDefinition Room(Transform parent, SubroomKind kind, SubroomSide side)
        {
            var root = new GameObject(kind + "_" + side);
            root.transform.SetParent(parent, false);
            var room = root.AddComponent<SubroomRoom>();
            var pause = root.AddComponent<SubroomWorldPauseGroup>();
            var content = new GameObject("Content"); content.transform.SetParent(root.transform, false);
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
