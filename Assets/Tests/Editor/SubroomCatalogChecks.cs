using System;
using System.Reflection;
using UnityEngine;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomCatalogChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public static void Expect(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        public static void Set(object target, string field, object value) => target.GetType().GetField(field, Fields).SetValue(target, value);
        private sealed class Choice : System.Random
        {
            private readonly int choice;
            public int Bound;
            public Choice(int value) { choice = value; }
            public override int Next(int maxValue) { Bound = maxValue; return choice; }
        }

        public static string Run()
        {
            var assembly = typeof(SubroomRoom).Assembly;
            var catalogType = assembly.GetType("KoiGame.Subrooms.SubroomCatalogSO");
            var definitionType = assembly.GetType("KoiGame.Subrooms.SubroomPrefabDefinition");
            Expect(catalogType != null && definitionType != null, "side-specific subroom catalog contracts missing");
            var kindType = assembly.GetType("KoiGame.Subrooms.SubroomKind");
            var sideType = assembly.GetType("KoiGame.Subrooms.SubroomSide");
            var pairType = catalogType.GetNestedType("RoomPair");
            var root = new GameObject("__CatalogChecks");
            root.SetActive(false);
            var catalog = ScriptableObject.CreateInstance(catalogType);
            try
            {
                var pairs = Array.CreateInstance(pairType, 3);
                var definitions = new Component[3, 2];
                for (int kind = 0; kind < 3; kind++)
                {
                    var pair = Activator.CreateInstance(pairType);
                    Set(pair, "kind", Enum.ToObject(kindType, kind));
                    for (int side = 0; side < 2; side++)
                    {
                        var go = new GameObject("Room_" + kind + "_" + side);
                        go.transform.SetParent(root.transform, false);
                        var definition = go.AddComponent(definitionType);
                        var room = go.AddComponent<SubroomRoom>();
                        var pause = go.AddComponent<SubroomWorldPauseGroup>();
                        var content = new GameObject("Content"); content.transform.SetParent(go.transform, false);
                        var center = new GameObject("Center").transform; center.SetParent(go.transform, false);
                        var exitGo = new GameObject("ReturnDoor", typeof(BoxCollider2D), typeof(SubroomTrigger));
                        exitGo.transform.SetParent(go.transform, false);
                        var exit = exitGo.GetComponent<SubroomTrigger>();
                        Set(exit, "sourceRoom", room);
                        Set(room, "visualRoot", content); Set(room, "pauseGroup", pause);
                        Set(room, "cameraCenter", center); Set(room, "arrivalAnchor", exitGo.transform);
                        Set(definition, "kind", Enum.ToObject(kindType, kind));
                        Set(definition, "side", Enum.ToObject(sideType, side));
                        Set(definition, "room", room); Set(definition, "returnDoorway", exit);
                        Set(definition, "alignmentAnchor", go.transform);
                        definitions[kind, side] = definition;
                        Set(pair, side == 0 ? "left" : "right", definition);
                    }
                    pairs.SetValue(pair, kind);
                }
                Set(catalog, "entries", pairs);
                var validate = catalogType.GetMethod("Validate");
                Expect((bool)validate.Invoke(catalog, new object[] { null }), "valid six-room catalog rejected");
                for (int kind = 0; kind < 3; kind++)
                    for (int side = 0; side < 2; side++)
                    {
                        var random = new Choice(kind);
                        object[] args = { Enum.ToObject(sideType, side), random, null, null };
                        Expect((bool)catalogType.GetMethod("TrySelect").Invoke(catalog, args), "selection failed");
                        Expect(random.Bound == 3 && ReferenceEquals(args[2], definitions[kind, side]), "selection is not uniform across the three types and matching side");
                    }
                var second = pairs.GetValue(1);
                Set(second, "kind", Enum.ToObject(kindType, 0));
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "duplicate type accepted");
                Set(second, "kind", Enum.ToObject(kindType, 1));
                Set(second, "right", null);
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "missing side accepted");
                Set(second, "right", definitions[1, 1]);
                Set(definitions[0, 0], "side", Enum.ToObject(sideType, 1));
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "wrong-side metadata accepted");
                Set(definitions[0, 0], "side", Enum.ToObject(sideType, 0));
                var returnDoor = definitions[0, 0].GetComponent<SubroomPrefabDefinition>().ReturnDoorway;
                Set(returnDoor, "isRandomEntrance", true);
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "random return doorway accepted");
                Set(returnDoor, "isRandomEntrance", false);
                returnDoor.enabled = false;
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "disabled return doorway accepted");
                returnDoor.enabled = true;
                returnDoor.GetComponent<BoxCollider2D>().enabled = false;
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "disabled return collider accepted");
                returnDoor.GetComponent<BoxCollider2D>().enabled = true;
                returnDoor.gameObject.SetActive(false);
                Expect(!(bool)validate.Invoke(catalog, new object[] { null }), "inactive return doorway accepted");
                returnDoor.gameObject.SetActive(true);
                Set(definitions[0, 0].GetComponent<SubroomRoom>(), "cameraCenter", null);
                object[] broken = { null };
                Expect(!(bool)validate.Invoke(catalog, broken) && broken[0].ToString().Contains("camera"), "missing camera contract not identified");
                return "SubroomCatalogChecks: passed (six deterministic choices, duplicates, missing side, wrong metadata, broken camera)";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }
    }
}
