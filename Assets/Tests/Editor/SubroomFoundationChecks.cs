using System;
using System.Reflection;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Camera;

namespace KoiGame.Tests
{
    public static class SubroomFoundationChecks
    {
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
