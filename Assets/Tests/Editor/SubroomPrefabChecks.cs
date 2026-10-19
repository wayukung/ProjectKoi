using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomPrefabChecks
    {
        public static string AssetTransferResult { get; private set; } = "not run";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Expect(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Tick(SubroomController controller) => typeof(SubroomController).GetMethod("Update", Private).Invoke(controller, null);

        public static string Run()
        {
            Expect(Application.isPlaying, "Run prefab checks in Play mode.");
            var bindingType = typeof(SubroomController).Assembly.GetType("KoiGame.Subrooms.SubroomChunkBinding");
            Expect(bindingType != null, "chunk prefab binding component missing");
            var controller = UnityEngine.Object.FindAnyObjectByType<SubroomController>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoiMovement>();
            Expect(controller != null && player != null, "scene runtime references missing");
            Expect(controller.ActiveRoom.name == "MainSubroomRoom", "start checks in the main world");
            var start = player.transform.position;
            var viewField = typeof(SubroomController).GetField("transitionView", Private);
            var view = viewField.GetValue(controller);
            viewField.SetValue(controller, null);
            GameObject first = null, second = null;
            try
            {
                first = new GameObject("PrefabChunkA");
                first.SetActive(false);
                var binding = first.AddComponent(bindingType);
                var mainPause = first.AddComponent<SubroomWorldPauseGroup>();
                var bodyObject = new GameObject("MainWorldBody", typeof(Rigidbody2D));
                bodyObject.transform.SetParent(first.transform, false);
                var body = bodyObject.GetComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                Set(mainPause, "bodies", new[] { body });
                var roomGo = new GameObject("LocalSubroom", typeof(SubroomRoom), typeof(SubroomWorldPauseGroup));
                roomGo.transform.SetParent(first.transform, false);
                roomGo.transform.localPosition = new Vector3(18f, 4f, 0f);
                var room = roomGo.GetComponent<SubroomRoom>();
                var content = new GameObject("RoomContent");
                content.transform.SetParent(roomGo.transform, false);
                Set(room, "visualRoot", content);
                Set(room, "pauseGroup", roomGo.GetComponent<SubroomWorldPauseGroup>());
                Set(room, "cameraCenter", roomGo.transform);
                Set(room, "arrivalAnchor", roomGo.transform);
                var entry = MakeDoor(first.transform, "EntryDoor", new Vector3(0f, 4f, 0f));
                var exit = MakeDoor(first.transform, "ExitDoor", roomGo.transform.localPosition);
                Set(entry, "destinationRoom", room);
                Set(entry, "arrivalTrigger", exit);
                Set(entry, "arrivalAnchor", exit.transform);
                Set(exit, "sourceRoom", room);
                Set(exit, "arrivalTrigger", entry);
                Set(exit, "arrivalAnchor", entry.transform);
                Set(binding, "rooms", new[] { room });
                Set(binding, "doorways", new[] { entry, exit });
                Set(binding, "mainWorldPauseGroup", mainPause);
                second = UnityEngine.Object.Instantiate(first, new Vector3(0f, 30f, 0f), Quaternion.identity);
                first.SetActive(true);
                second.SetActive(true);

                foreach (var chunk in new[] { first, second })
                {
                    var doors = chunk.GetComponentsInChildren<SubroomTrigger>(true);
                    var entrance = Array.Find(doors, x => x.name == "EntryDoor");
                    var localRoom = chunk.GetComponentInChildren<SubroomRoom>(true);
                    Expect(entrance.DestinationRoom == localRoom, "cloned doorway points into another chunk");
                    Expect(entrance.SourceRoom == controller.ActiveRoom, "main-world endpoint was not bound");
                    Expect(!localRoom.VisualRoot.activeSelf, "unvisited subroom content should start hidden");
                    player.Teleport(entrance.transform.position);
                    Physics2D.SyncTransforms();
                    Tick(controller);
                    Expect(controller.IsDecisionActive, "chunk doorway did not enter decision state");
                    Expect(!first.GetComponentInChildren<Rigidbody2D>().simulated && !second.GetComponentInChildren<Rigidbody2D>().simulated,
                        "doorway did not freeze main-world participants across both chunks");
                    Travel(controller, entrance);
                    Expect(controller.ActiveRoom == localRoom, "wrong subroom selected");
                    Expect(Vector2.Distance(player.transform.position, entrance.ArrivalAnchor.position) < 0.01f, "subroom arrival position incorrect");
                    Expect(Vector2.Distance(UnityEngine.Camera.main.transform.position, localRoom.CameraCenter.position) < 0.01f, "camera used another room center");
                    Expect(controller.IsDecisionActive && localRoom.PauseGroup.IsPaused, "arrival should retain doorway decision freeze");
                    var combo = player.GetComponent<KoiComboCounter>();
                    player.NotifyAttackHit();
                    int count = combo.Count;
                    typeof(KoiComboCounter).GetMethod("HandleLanded", Private).Invoke(combo, null);
                    Expect(combo.Count == count, "subroom landing reset combo");
                    Travel(controller, entrance.ArrivalTrigger);
                    Expect(Vector2.Distance(player.transform.position, entrance.transform.position) < 0.01f, "return used a different chunk's doorway");
                    Expect(controller.IsDecisionActive && !body.simulated, "return should keep main world frozen");
                    player.Teleport((Vector2)entrance.transform.position + Vector2.up * 6f);
                    Physics2D.SyncTransforms();
                    Tick(controller);
                    Expect(!controller.IsDecisionActive && body.simulated, "leaving doorway did not resume main world");
                }
                first.SetActive(false);
                second.SetActive(false);
                player.Teleport(new Vector2(0f, 4f));
                Physics2D.SyncTransforms();
                Tick(controller);
                Expect(!controller.IsDecisionActive, "disabled chunk left a registered doorway");
                first.SetActive(true);
                var removalDoor = first.GetComponentInChildren<SubroomTrigger>();
                player.Teleport(removalDoor.transform.position);
                Physics2D.SyncTransforms();
                Tick(controller);
                Travel(controller, removalDoor);
                first.SetActive(false);
                Expect(controller.ActiveRoom.name == "MainSubroomRoom" && !controller.IsDecisionActive,
                    "removing an occupied chunk did not restore the main world");
                first.SetActive(true);
                player.Teleport(removalDoor.transform.position);
                Physics2D.SyncTransforms();
                Tick(controller);
                viewField.SetValue(controller, view);
                var fadeView = (KoiGame.UI.StageTransitionView)view;
                var fade = fadeView.FadeTo(1f, 0f);
                fade.MoveNext();
                Set(controller, "transitionRunning", true);
                first.SetActive(false);
                Expect(!controller.IsTransitionRunning && fadeView.Alpha == 0f,
                    "removing a chunk during transfer left the fade overlay black");
                return "SubroomPrefabChecks: passed (two chunk instances, independent returns, camera, combo, global freeze, unregister)";
            }
            finally
            {
                if (first != null) UnityEngine.Object.DestroyImmediate(first);
                if (second != null) UnityEngine.Object.DestroyImmediate(second);
                viewField.SetValue(controller, view);
                player.Teleport(start);
            }
        }

        private static SubroomTrigger MakeDoor(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name, typeof(BoxCollider2D), typeof(SubroomTrigger));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.GetComponent<BoxCollider2D>().size = new Vector2(2f, 3f);
            return go.GetComponent<SubroomTrigger>();
        }

        private static void Travel(SubroomController controller, SubroomTrigger door)
        {
            var routine = (IEnumerator)typeof(SubroomController).GetMethod("Transfer", Private).Invoke(controller, new object[] { door });
            while (routine.MoveNext()) { }
        }

        public static IEnumerator RunAssetTransfers()
        {
            AssetTransferResult = "running (failure details appear in Unity console)";
            var controller = UnityEngine.Object.FindAnyObjectByType<SubroomController>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoiMovement>();
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Waterfall/Chunk_Subroom_Demo.prefab");
            Expect(asset != null, "reusable chunk prefab missing");
            var originalPosition = player.transform.position;
            GameObject first = null, second = null;
            try
            {
                first = UnityEngine.Object.Instantiate(asset, new Vector3(0f, 60f, 0f), Quaternion.identity);
                first.SetActive(false);
                second = UnityEngine.Object.Instantiate(asset, new Vector3(0f, 90f, 0f), Quaternion.identity);
                second.SetActive(false);
                var config = UnityEditor.AssetDatabase.LoadAssetAtPath<KoiGame.Waterfall.StageConfigSO>("Assets/Data/Waterfall/StageConfig_Stage1.asset");
                Expect(SubroomGenerationPass.TryPopulate(new[] { first.GetComponent<KoiGame.Waterfall.LevelChunk>(), second.GetComponent<KoiGame.Waterfall.LevelChunk>() }, config.subroomCatalog, 12, out string generationError), generationError);
                first.SetActive(true);
                second.SetActive(true);
                foreach (var chunk in new[] { first, second })
                {
                    var doors = chunk.GetComponentsInChildren<SubroomTrigger>(true);
                    var entry = Array.Find(doors, x => x.name == "MainDoorway");
                    var room = chunk.GetComponentInChildren<SubroomRoom>(true);
                    Expect(entry.DestinationRoom == room && entry.ArrivalTrigger.transform.IsChildOf(chunk.transform), "saved prefab links crossed instances");
                    player.Teleport(entry.transform.position);
                    Physics2D.SyncTransforms();
                    Tick(controller);
                    Expect(controller.SelectedTrigger == entry, "saved chunk doorway not registered");
                    yield return (IEnumerator)typeof(SubroomController).GetMethod("Transfer", Private).Invoke(controller, new object[] { entry });
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();
                    Expect(controller.ActiveRoom == room, "saved chunk entered the wrong room");
                    Expect(Mathf.Abs(player.transform.position.x - entry.ArrivalAnchor.position.x) < 0.15f, "physics clamped teleported player back to main world");
                    Expect(Vector2.Distance(UnityEngine.Camera.main.transform.position, room.CameraCenter.position) < 0.01f, "camera drifted after physics updates");
                    player.Teleport(entry.ArrivalAnchor.position);
                    Physics2D.SyncTransforms();
                    Tick(controller);
                    yield return (IEnumerator)typeof(SubroomController).GetMethod("Transfer", Private).Invoke(controller, new object[] { entry.ArrivalTrigger });
                    Expect(controller.IsDecisionActive && entry.ContainsPlayer(player), "return anchor missed the originating frozen doorway");
                    player.Teleport((Vector2)entry.transform.position + Vector2.up * 6f);
                    Physics2D.SyncTransforms();
                    Tick(controller);
                    Expect(!controller.IsDecisionActive, "main doorway did not release after return");
                }
                // Remove the selected chunk while a real transfer is fading.
                // Waiting past the fade duration detects a coroutine that was
                // visually cleared but would still teleport afterward.
                var cancelDoor = Array.Find(first.GetComponentsInChildren<SubroomTrigger>(true), x => x.name == "MainDoorway");
                player.Teleport(cancelDoor.transform.position);
                Physics2D.SyncTransforms();
                Tick(controller);
                var pending = (IEnumerator)typeof(SubroomController).GetMethod("Transfer", Private).Invoke(controller, new object[] { cancelDoor });
                var coroutine = controller.StartCoroutine(pending);
                Set(controller, "transitionRoutine", coroutine);
                yield return null;
                first.SetActive(false);
                Expect(!controller.IsTransitionRunning, "chunk removal did not cancel the running transfer");
                yield return new WaitForSecondsRealtime(0.7f);
                Expect(controller.ActiveRoom.name == "MainSubroomRoom" && Mathf.Abs(player.transform.position.x) < 10f,
                    "cancelled fade still teleported after chunk removal");
                Expect(UnityEngine.Object.FindAnyObjectByType<KoiGame.UI.StageTransitionView>().Alpha == 0f,
                    "cancelled fade did not clear the overlay");
                AssetTransferResult = "passed: two saved chunk instances, full fades, physics, independent cameras/returns, and removal during a running transfer";
            }
            finally
            {
                if (first != null) UnityEngine.Object.Destroy(first);
                if (second != null) UnityEngine.Object.Destroy(second);
                player.Teleport(originalPosition);
            }
        }
    }
}
