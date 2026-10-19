using System;
using System.Reflection;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomControllerChecks
    {
        private static void Expect(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            var controller = UnityEngine.Object.FindAnyObjectByType<SubroomController>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoiMovement>();
            Expect(controller != null && player != null, "subroom runtime references missing");
            Expect(controller.ActiveRoom != null && controller.ActiveRoom.PauseGroup != null, "main room pause group missing");
            var door = SubroomSceneChecks.FindMainDoor(controller);
            var oldDoor = door.transform.position;
            var oldPlayer = player.transform.position;
            try
            {
                door.transform.position = player.transform.position;
                player.Teleport(door.transform.position);
                Physics2D.SyncTransforms();
                typeof(SubroomController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
                Expect(controller.IsDecisionActive && controller.SelectedTrigger != null, "doorway overlap did not enter decision state");
                player.Teleport((Vector2)door.transform.position + Vector2.right * 5f);
                Physics2D.SyncTransforms();
                typeof(SubroomController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
                Expect(!controller.IsDecisionActive && controller.SelectedTrigger == null, "leaving doorway did not release decision state");
                return "SubroomControllerChecks: passed";
            }
            finally { door.transform.position = oldDoor; player.Teleport(oldPlayer); }
        }
    }
}
