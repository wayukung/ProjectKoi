using System;
using System.Reflection;
using UnityEngine;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomWorldPauseChecks
    {
        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            var root = new GameObject("PauseRoot");
            var group = root.AddComponent<SubroomWorldPauseGroup>();
            var child = new GameObject("Participant");
            child.transform.SetParent(root.transform);
            var body = child.AddComponent<Rigidbody2D>();
            var collider = child.AddComponent<BoxCollider2D>();
            collider.enabled = true;
            typeof(SubroomWorldPauseGroup).GetField("behaviours", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(group, new Behaviour[] { collider });
            typeof(SubroomWorldPauseGroup).GetField("bodies", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(group, new Rigidbody2D[] { body });
            group.SetPaused(true);
            Expect(group.IsPaused && !collider.enabled && !body.simulated, "pause did not stop participants");
            group.SetPaused(false);
            Expect(collider.enabled && body.simulated, "resume did not restore participants");
            collider.enabled = false;
            body.simulated = false;
            group.SetPaused(true);
            group.SetPaused(false);
            Expect(!collider.enabled && !body.simulated, "resume changed prior disabled state");
            UnityEngine.Object.DestroyImmediate(root);
            return "SubroomWorldPauseChecks: passed";
        }
    }
}
