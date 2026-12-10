using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using KoiGame.Player;
using KoiGame.Subrooms;
using KoiGame.Waterfall;

namespace KoiGame.Tests
{
    public static class SubroomGeneratedTravelChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        public static string LastResult { get; private set; } = "not run";
        private static void Expect(bool value, string error) => SubroomCatalogChecks.Expect(value, error);
        private static void Tick(SubroomController controller)
        { Physics2D.SyncTransforms(); typeof(SubroomController).GetMethod("Update", Private).Invoke(controller, null); }
        private static IEnumerator Transfer(SubroomController controller, SubroomTrigger door)
            => (IEnumerator)typeof(SubroomController).GetMethod("Transfer", Private).Invoke(controller, new object[] { door });

        public static IEnumerator Run()
        {
            LastResult = "running";
            var stack = new Stack<IEnumerator>(); stack.Push(Cases());
            while (stack.Count > 0)
            {
                object current = null;
                bool moved = false;
                Exception error = null;
                try { moved = stack.Peek().MoveNext(); if (moved) current = stack.Peek().Current; }
                catch (Exception exception) { error = exception.GetBaseException(); }
                if (error != null)
                {
                    LastResult = "FAIL: " + error.Message;
                    while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose();
                    yield break;
                }
                if (!moved) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        private static IEnumerator Cases()
        {
            Expect(Application.isPlaying, "run generated travel checks in Play mode");
            var controller = UnityEngine.Object.FindAnyObjectByType<SubroomController>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoiMovement>();
            var stamina = player.GetComponent<KoiStamina>();
            var combo = player.GetComponent<KoiComboCounter>();
            var main = controller.ActiveRoom;
            Expect(main.name == "MainSubroomRoom", "start in the main world");
            var originalPosition = player.transform.position;
            var config = AssetDatabase.LoadAssetAtPath<StageConfigSO>("Assets/Data/Waterfall/StageConfig_Stage1.asset");
            var chunks = new List<GameObject>();
            try
            {
                for (int kind = 0; kind < 3; kind++)
                    for (int side = 0; side < 2; side++)
                    {
                        LastResult = "running " + (SubroomKind)kind + "/" + (SubroomSide)side;
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(side == 0 ? "Assets/Prefabs/Waterfall/Chunk_Subroom_Demo.prefab" : "Assets/Prefabs/Waterfall/Chunk_Subroom_Right.prefab");
                        var chunk = UnityEngine.Object.Instantiate(asset, new Vector3(0f, 180f + (kind * 2 + side) * 15f, 0f), Quaternion.identity);
                        chunks.Add(chunk); chunk.SetActive(false);
                        int seed = 0; while (new System.Random(seed).Next(3) != kind) seed++;
                        Expect(SubroomGenerationPass.TryPopulate(new[] { chunk.GetComponent<LevelChunk>() }, config.subroomCatalog, seed, out string error), error);
                        var binding = chunk.GetComponentInChildren<SubroomChunkBinding>(true);
                        var link = binding.GeneratedLinks[0]; var room = link.Instance.Room; var entry = link.Entrance;
                        Expect(link.Instance.Kind == (SubroomKind)kind && link.Instance.Side == (SubroomSide)side, "wrong kind/side generated");
                        var originalInstance = link.Instance;
                        chunk.SetActive(true);
                        player.Teleport(entry.MainReturnAnchor.position); Tick(controller);
                        Expect(controller.IsDecisionActive && main.PauseGroup.IsPaused, "entrance did not freeze main world");
                        player.NotifyAttackHit(); int count = combo.Count;
                        yield return Transfer(controller, entry);
                        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                        Expect(controller.ActiveRoom == room && Mathf.Abs(player.transform.position.x - room.ArrivalAnchor.position.x) < 0.15f, "player did not stay in generated room after physics");
                        Expect(Vector2.Distance(UnityEngine.Camera.main.transform.position, room.CameraCenter.position) < 0.01f, "wrong room camera center");
                        Expect(main.PauseGroup.IsPaused && combo.Count == count, "room entry released world freeze or reset combo");
                        player.Teleport(room.CameraCenter.position + Vector3.down);
                        Tick(controller);
                        Expect(!controller.IsDecisionActive && !room.PauseGroup.IsPaused, "leaving room doorway did not resume room participants");
                        stamina.RefillInstantly();
                        typeof(KoiMovement).GetMethod("ExecuteDart", Private).Invoke(player, null);
                        Expect(stamina.CurrentCharges == stamina.MaxCharges - 1, "Dart did not spend stamina in generated room");
                        player.Teleport(room.CameraCenter.position + Vector3.down);
                        typeof(KoiMovement).GetMethod("ExecuteLeap", Private).Invoke(player, null);
                        Expect(stamina.CurrentCharges == stamina.MaxCharges - 2, "Leap did not spend stamina in generated room");
                        player.Teleport(room.CameraCenter.position + Vector3.down);
                        yield return new WaitForFixedUpdate();
                        yield return new WaitForFixedUpdate();
                        for (int frame = 0; frame < 100 && !player.IsGrounded; frame++) yield return new WaitForFixedUpdate();
                        yield return null;
                        Expect(player.IsGrounded && stamina.CurrentCharges == stamina.MaxCharges,
                            "landing inside placeholder did not refill stamina: grounded=" + player.IsGrounded + " charges=" + stamina.CurrentCharges + " position=" + player.transform.position);
                        Expect(combo.Count == count, "landing inside generated room reset combo");
                        Expect(main.PauseGroup.IsPaused, "main world resumed during visit");
                        player.Teleport(room.ArrivalAnchor.position); Tick(controller);
                        yield return Transfer(controller, link.Instance.ReturnDoorway);
                        Expect(controller.ActiveRoom == main && controller.IsDecisionActive && entry.ContainsPlayer(player), "return missed originating frozen doorway");
                        Expect(combo.Count == count && main.PauseGroup.IsPaused, "return reset combo or resumed main world early");
                        player.Teleport(entry.MainReturnAnchor.position); Tick(controller);
                        yield return Transfer(controller, entry);
                        Expect(binding.GeneratedLinks.Count == 1 && link.Instance == originalInstance, "revisit rerolled or duplicated room");
                        player.Teleport(room.ArrivalAnchor.position); Tick(controller);
                        yield return Transfer(controller, link.Instance.ReturnDoorway);
                        player.Teleport(entry.MainReturnAnchor.position + Vector3.up * 6f); Tick(controller);
                        Expect(!controller.IsDecisionActive && !main.PauseGroup.IsPaused, "leaving main doorway did not release freeze");
                        chunk.SetActive(false); chunk.SetActive(true);
                        Expect(binding.GeneratedLinks.Count == 1 && link.Instance == originalInstance, "reactivation duplicated room");
                        if (kind == 2 && side == 1)
                        {
                            player.Teleport(entry.MainReturnAnchor.position); Tick(controller);
                            var pending = controller.StartCoroutine(Transfer(controller, entry));
                            SubroomCatalogChecks.Set(controller, "transitionRoutine", pending);
                            yield return null;
                            chunk.SetActive(false);
                            yield return new WaitForSecondsRealtime(0.7f);
                            Expect(!controller.IsTransitionRunning && controller.ActiveRoom == main && Mathf.Abs(player.transform.position.x) < 10f,
                                "removed chunk's transfer still teleported later");
                            Expect(!main.PauseGroup.IsPaused && UnityEngine.Object.FindAnyObjectByType<KoiGame.UI.StageTransitionView>().Alpha == 0f,
                                "removed chunk left freeze or black overlay");
                        }
                    }
                for (int removal = 0; removal < 4; removal++)
                {
                    LastResult = "running room removal " + removal;
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Waterfall/Chunk_Subroom_Demo.prefab");
                    var chunk = UnityEngine.Object.Instantiate(asset, new Vector3(0f, 300f + removal * 15f), Quaternion.identity);
                    chunks.Add(chunk); chunk.SetActive(false);
                    Expect(SubroomGenerationPass.TryPopulate(new[] { chunk.GetComponent<LevelChunk>() }, config.subroomCatalog, 2, out string error), error);
                    var link = chunk.GetComponentInChildren<SubroomChunkBinding>(true).GeneratedLinks[0];
                    var room = link.Instance.Room; var entry = link.Entrance;
                    chunk.SetActive(true); player.Teleport(entry.MainReturnAnchor.position); Tick(controller);
                    if (removal >= 2)
                    {
                        yield return Transfer(controller, entry);
                        player.Teleport(room.CameraCenter.position + Vector3.down); Tick(controller);
                    }
                    else
                    {
                        var pending = controller.StartCoroutine(Transfer(controller, entry));
                        SubroomCatalogChecks.Set(controller, "transitionRoutine", pending);
                        yield return null;
                    }
                    if (removal % 2 == 0) room.gameObject.SetActive(false);
                    else UnityEngine.Object.Destroy(room.gameObject);
                    yield return new WaitForSecondsRealtime(0.7f); Tick(controller);
                    Expect(!controller.IsTransitionRunning && controller.ActiveRoom == main && Mathf.Abs(player.transform.position.x) < 10f,
                        "room-only removal failed to cancel/recover: " + removal);
                    Expect(!main.PauseGroup.IsPaused && UnityEngine.Object.FindAnyObjectByType<KoiGame.UI.StageTransitionView>().Alpha == 0f,
                        "room-only removal left freeze/overlay: " + removal);
                    Expect(!controller.IsDecisionActive, "unavailable room still offered for entry");
                    var camera = UnityEngine.Object.FindAnyObjectByType<KoiGame.Camera.KoiCameraController>();
                    Expect(!(bool)typeof(KoiGame.Camera.KoiCameraController).GetField("positionLocked", Private).GetValue(camera) &&
                           !player.IsTransitionSuspended && !(bool)typeof(SubroomController).GetField("comboProtected", Private).GetValue(controller),
                        "room-only removal left camera, player, or combo protection locked: " + removal);
                    chunk.SetActive(false);
                }
                LastResult = "PASS: 6/6 generated kind/side round trips; physics/camera, stamina actions/landing, combo, freeze, revisit/reactivation; chunk and room disable/destruction fade/visit recovery";
            }
            finally
            {
                foreach (var chunk in chunks) if (chunk != null) { chunk.SetActive(false); UnityEngine.Object.Destroy(chunk); }
                player.Teleport(originalPosition);
            }
        }
    }
}
