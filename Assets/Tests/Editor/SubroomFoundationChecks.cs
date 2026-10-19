using System;
using System.Reflection;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Camera;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomFoundationChecks
    {
        public static string RunControllerLifetime()
        {
            Expect(Application.isPlaying, "Run lifetime checks in Play mode.");
            var controllerGo = new GameObject("__ControllerLifetime");
            var roomGo = new GameObject("__SurvivingRoom");
            var room = roomGo.AddComponent<SubroomRoom>();
            var door = roomGo.AddComponent<BoxCollider2D>();
            var trigger = roomGo.AddComponent<SubroomTrigger>();
            trigger.ConfigurePair(room, null, null, null);
            var callbacks = typeof(SubroomRoom).GetField("BecameUnavailable", BindingFlags.Instance | BindingFlags.NonPublic);
            Action<SubroomRoom> ReadCallbacks() => (Action<SubroomRoom>)callbacks.GetValue(room);
            SubroomController MakeController()
            {
                var controller = controllerGo.AddComponent<SubroomController>();
                // Isolate teardown from the live scene services resolved by Awake.
                foreach (var field in new[] { "player", "health", "comboCounter", "cameraController", "cameraShake", "transitionView", "stageController" })
                    SubroomCatalogChecks.Set(controller, field, null);
                controller.RegisterTrigger(trigger);
                return controller;
            }
            try
            {
                var controller = MakeController();
                var queuedCallback = ReadCallbacks();
                Expect(queuedCallback != null, "room lifecycle callback was not registered");
                UnityEngine.Object.DestroyImmediate(controller);
                // A publisher may already have captured its invocation list before teardown.
                queuedCallback(room);
                Expect(ReadCallbacks() == null, "destroyed controller remained subscribed to a surviving room");
                controller = MakeController();
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    controller.enabled = false;
                    Expect(ReadCallbacks() == null, "disabled controller remained subscribed");
                    roomGo.SetActive(false); roomGo.SetActive(true);
                    controller.enabled = true;
                    Expect(ReadCallbacks()?.GetInvocationList().Length == 1, "controller re-enable lost or duplicated the subscription");
                }
                UnityEngine.Object.DestroyImmediate(controllerGo);
                Expect(ReadCallbacks() == null, "destroyed controller object remained subscribed");
                roomGo.SetActive(false);
                return "SubroomController lifetime: passed (destroy component/object before room, queued callback, three disable/re-enable cycles)";
            }
            finally
            {
                // Detach even on RED so fixture cleanup does not log a second copy of the expected exception.
                var remaining = ReadCallbacks();
                if (remaining != null) room.BecameUnavailable -= remaining;
                if (controllerGo != null) UnityEngine.Object.DestroyImmediate(controllerGo);
                UnityEngine.Object.DestroyImmediate(roomGo);
            }
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            var player = new GameObject("SubroomFoundationPlayer");
            var combo = player.AddComponent<KoiComboCounter>();
            combo.SetLandingResetSuppressed(true);
            var reset = typeof(KoiComboCounter).GetMethod("HandleLanded", BindingFlags.Instance | BindingFlags.NonPublic);
            reset.Invoke(combo, null);
            Expect(combo.Count == 0, "suppressed landing should keep count");
            combo.SetLandingResetSuppressed(false);
            var cameraGo = new GameObject("SubroomFoundationCamera");
            var camera = cameraGo.AddComponent<KoiCameraController>();
            camera.LockPositionAt(new Vector3(7f, 9f, -10f));
            camera.SendMessage("LateUpdate");
            Expect(Vector3.Distance(camera.transform.position, new Vector3(7f, 9f, 0f)) < 0.001f, "camera did not lock explicit position while preserving depth");
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(cameraGo);
            return "SubroomFoundationChecks: passed";
        }
    }
}
