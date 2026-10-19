using System;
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
            player.Teleport(Vector2.zero);
            Physics2D.SyncTransforms();
            controller.SendMessage("Update");
            Expect(controller.IsDecisionActive && controller.SelectedTrigger != null, "doorway overlap did not enter decision state");
            player.Teleport(new Vector2(5f, 0f));
            Physics2D.SyncTransforms();
            controller.SendMessage("Update");
            Expect(!controller.IsDecisionActive && controller.SelectedTrigger == null, "leaving doorway did not release decision state");
            return "SubroomControllerChecks: passed";
        }
    }
}
