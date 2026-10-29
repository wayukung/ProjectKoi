using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using KoiGame.Camera;
using KoiGame.Core;
using KoiGame.Player;
using KoiGame.Predators;

namespace KoiGame.Tests
{
    /// <summary>Checks automatic shake against real player actions and enemy contact outcomes.</summary>
    public static class CameraShakeChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 Origin = new Vector3(3000f, 3000f, 0f);
        private static readonly List<GameObject> owned = new List<GameObject>();

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static KoiMovement Player(out KoiCameraShake shake)
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Player/KoiPlayer.prefab"), Origin, Quaternion.identity);
            owned.Add(go);
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            var p = go.GetComponent<KoiMovement>();
            var camera = new GameObject("CameraShakeCheck"); owned.Add(camera);
            camera.SetActive(false);
            shake = camera.AddComponent<KoiCameraShake>();
            typeof(KoiCameraShake).GetField("playerMovement", Private).SetValue(shake, p);
            typeof(KoiCameraShake).GetField("playerHealth", Private).SetValue(shake, p.GetComponent<KoiHealth>());
            camera.SetActive(true);
            return p;
        }

        private static EnemyBase Target(string path, Vector3 offset)
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), Origin + offset, Quaternion.identity);
            owned.Add(go);
            Physics2D.SyncTransforms();
            return go.GetComponent<EnemyBase>();
        }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            int passed = 0, failed = 0;
            var report = new StringBuilder();
            void Check(string name, Action test)
            {
                try { test(); passed++; report.AppendLine("PASS " + name); }
                catch (Exception e) { failed++; report.AppendLine("FAIL " + name + ": " + e.GetBaseException().Message); }
                finally
                {
                    for (int i = owned.Count - 1; i >= 0; i--)
                        if (owned[i] != null) UnityEngine.Object.DestroyImmediate(owned[i]);
                    owned.Clear();
                    Physics2D.SyncTransforms();
                }
            }

            foreach (string action in new[] { "ExecuteDart", "ExecuteLeap" })
            {
                string method = action;
                Check(method + " without a hit adds no shake", () =>
                {
                    var p = Player(out var shake);
                    typeof(KoiMovement).GetMethod(method, Private).Invoke(p, null);
                    Expect(shake.Trauma == 0f, "empty action added shake");
                });
            }
            Check("Bounce without damaging a target adds no shake", () =>
            {
                var p = Player(out var shake); p.Bounce(8.5f);
                Expect(shake.Trauma == 0f, "bounce added shake");
            });
            foreach (string path in new[] { "Assets/Prefabs/Enemies/DartPatrolEnemy.prefab", "Assets/Prefabs/Enemies/StompPatrolEnemy.prefab", "Assets/Prefabs/Destructibles/DestructibleObject.prefab" })
            {
                string prefab = path;
                foreach (bool dart in new[] { false, true })
                {
                    bool byDart = dart;
                    if (byDart && prefab.Contains("StompPatrol")) continue;
                    if (!byDart && prefab.Contains("DartPatrol")) continue;
                    Check(prefab + (byDart ? " Dart" : " stomp") + " kill shakes once", () =>
                    {
                        var p = Player(out var shake);
                        var target = Target(prefab, Vector3.down * 0.5f);
                        if (byDart) typeof(KoiMovement).GetField("isDarting", Private).SetValue(p, true);
                        target.TryResolvePlayerContact(p);
                        Expect(target.IsDeadForMovementCheck, "target did not die");
                        float trauma = shake.Trauma;
                        Expect(trauma > 0f, "successful kill added no shake");
                        target.TryResolvePlayerContact(p); target.OnStomped(p); target.TakeDamage(1);
                        Expect(shake.Trauma == trauma, "duplicate callbacks added shake");
                    });
                }
            }
            Check("Harmless contact and Leap passage add no shake", () =>
            {
                var p = Player(out var shake);
                Target("Assets/Prefabs/Destructibles/DestructibleObject.prefab", Vector3.zero).TryResolvePlayerContact(p);
                typeof(KoiMovement).GetField("isLeaping", Private).SetValue(p, true);
                Target("Assets/Prefabs/Enemies/StompPatrolEnemy.prefab", Vector3.down * 0.5f).TryResolvePlayerContact(p);
                Expect(shake.Trauma == 0f, "contact or safe passage added shake");
            });
            Check("Actual damage shakes, invincibility rejection adds nothing", () =>
            {
                var p = Player(out var shake);
                var health = p.GetComponent<KoiHealth>();
                var hit = new DamageInfo(1, Vector2.up);
                Expect(health.TakeDamage(hit) && shake.Trauma > 0f, "damage added no shake");
                float trauma = shake.Trauma;
                Expect(!health.TakeDamage(hit) && shake.Trauma == trauma, "rejected damage added shake");
            });
            Check("Disable unsubscribes and reenable subscribes once", () =>
            {
                var p = Player(out var shake);
                Target("Assets/Prefabs/Enemies/StompPatrolEnemy.prefab", Vector3.down * 0.5f).TryResolvePlayerContact(p);
                float singleHitTrauma = shake.Trauma;
                Expect(singleHitTrauma > 0f, "initial hit missed");
                typeof(KoiMovement).GetField("velocity", Private).SetValue(p, Vector2.zero);
                shake.enabled = false;
                Target("Assets/Prefabs/Enemies/StompPatrolEnemy.prefab", Vector3.down * 0.5f).TryResolvePlayerContact(p);
                Expect(shake.Trauma == 0f, "disabled camera received hit");
                typeof(KoiMovement).GetField("velocity", Private).SetValue(p, Vector2.zero);
                shake.enabled = true;
                Target("Assets/Prefabs/Enemies/StompPatrolEnemy.prefab", Vector3.down * 0.5f).TryResolvePlayerContact(p);
                Expect(shake.Trauma > 0f, "reenabled camera missed hit");
                Expect(Mathf.Abs(shake.Trauma - singleHitTrauma) < 0.0001f, "hit subscribed more than once");
            });
            return report + "CameraShakeChecks: " + passed + " passed, " + failed + " failed";
        }
    }
}
