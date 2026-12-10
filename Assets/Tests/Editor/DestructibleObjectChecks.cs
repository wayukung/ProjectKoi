using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Points;
using KoiGame.Predators;

namespace KoiGame.Tests
{
    /// <summary>Play-mode integration checks, callable through MCP without saving a scene.</summary>
    public static class DestructibleObjectChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 Origin = new Vector3(2000f, 2000f, 0f);
        private static readonly List<GameObject> owned = new List<GameObject>();

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, Private).SetValue(target, value);
        }

        private static KoiMovement Player()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Player/KoiPlayer.prefab");
            var go = UnityEngine.Object.Instantiate(prefab, Origin, Quaternion.identity);
            owned.Add(go);
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            var player = go.GetComponent<KoiMovement>();
            Set(player, "clampHorizontalPosition", false);
            Set(go.GetComponent<KoiAim2D>(), "direction", Vector2.right);
            return player;
        }

        private static EnemyBase Target(Vector3 offset)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Destructibles/DestructibleObject.prefab");
            Expect(prefab != null, "DestructibleObject prefab is missing");
            var go = UnityEngine.Object.Instantiate(prefab, Origin + offset, Quaternion.identity);
            owned.Add(go);
            Physics2D.SyncTransforms();
            return go.GetComponent<EnemyBase>();
        }

        private static void Launch(KoiMovement player)
        {
            Set(player, "dartBufferCounter", 1f);
            Set(player, "dartHeld", true);
            Physics2D.SyncTransforms();
            typeof(KoiMovement).GetMethod("FixedUpdate", Private).Invoke(player, null);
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
                    foreach (var go in owned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
                    owned.Clear();
                    Physics2D.SyncTransforms();
                }
            }

            Check("Ordinary contact leaves player and object unchanged", () =>
            {
                var p = Player(); var target = Target(Vector3.zero);
                var stamina = p.GetComponent<KoiStamina>(); stamina.TryConsumeDart();
                int health = p.GetComponent<KoiHealth>().CurrentHealth;
                Vector2 velocity = p.Velocity;
                target.TryResolvePlayerContact(p);
                target.ApplyDamageToPlayer(p);
                Expect(p.GetComponent<KoiHealth>().CurrentHealth == health && !p.IsHurt, "contact hurt player");
                Expect(p.Velocity == velocity && stamina.CurrentCharges == 2, "contact changed motion or stamina");
                Expect(!target.IsDeadForMovementCheck, "ordinary contact broke object");
                Expect(target.GetComponent<Collider2D>().isTrigger, "object blocks player movement");
            });
            Check("Stomp bounces, refills stamina and emits death once after disabling colliders", () =>
            {
                var p = Player(); var target = Target(Vector3.down * 0.5f);
                var stamina = p.GetComponent<KoiStamina>(); stamina.TryConsumeDart(); stamina.TryConsumeDart();
                int deaths = 0;
                target.Killed += enemy =>
                {
                    deaths++;
                    Expect(!enemy.GetComponent<Collider2D>().enabled, "death published before collider disabled");
                };
                Expect(target.TryResolvePlayerContact(p), "valid stomp not resolved");
                target.TryResolvePlayerContact(p); target.OnStomped(p); target.TakeDamage(1);
                Expect(target.IsDeadForMovementCheck && deaths == 1, "death missing or duplicated");
                Expect(p.Velocity.y > 0f && stamina.CurrentCharges == 3, "stomp bounce/refill missing");
            });
            Check("Swept Dart breaks object without bouncing or refilling", () =>
            {
                var p = Player(); var target = Target(Vector3.right * 0.5f);
                int deaths = 0; target.Killed += enemy => deaths++;
                Launch(p);
                Expect(target.IsDeadForMovementCheck && deaths == 1, "Dart sweep missed object");
                Expect(p.IsDarting && p.Velocity.x > 10f && Mathf.Abs(p.Velocity.y) < 0.001f, "Dart kill changed motion");
                Expect(p.GetComponent<KoiStamina>().CurrentCharges == 2, "Dart kill refilled stamina");
                Expect(!p.IsHurt, "Dart contact hurt player");
            });
            Check("Dart can break after ordinary contact in the same frame", () =>
            {
                var p = Player(); var target = Target(Vector3.zero);
                target.TryResolvePlayerContact(p);
                Set(p, "isDarting", true);
                Expect(target.TryResolvePlayerContact(p) && target.IsDeadForMovementCheck, "earlier contact suppressed Dart");
            });
            Check("Leap and phase recovery pass through without breaking", () =>
            {
                foreach (string state in new[] { "isLeaping", "isPhaseRecovery" })
                {
                    var p = Player(); var target = Target(Vector3.down * 0.5f);
                    Set(p, state, true);
                    target.TryResolvePlayerContact(p);
                    Expect(!target.IsDeadForMovementCheck && !p.IsHurt, state + " broke object or hurt player");
                    Set(p, state, false);
                }
            });
            foreach (bool dart in new[] { false, true })
            {
                bool byDart = dart;
                Check((byDart ? "Dart" : "Stomp") + " drops one collectible point orb", () =>
                {
                    var p = Player(); var target = Target(Vector3.down * 0.5f);
                    var systemObject = new GameObject("DestructibleCheckPointSystem"); owned.Add(systemObject);
                    var system = systemObject.AddComponent<PointSystem>();
                    Set(system, "orbPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/PointOrb.prefab").GetComponent<PointOrb>());
                    Set(target.GetComponent<EnemyPointDrop>(), "pointSystem", system);
                    Set(target.GetComponent<EnemyPointDrop>(), "pointValue", 4);
                    var before = new HashSet<PointOrb>(UnityEngine.Object.FindObjectsByType<PointOrb>(FindObjectsSortMode.None));
                    if (byDart) Set(p, "isDarting", true);
                    target.TryResolvePlayerContact(p); target.TryResolvePlayerContact(p); target.TakeDamage(1);
                    int spawned = 0;
                    foreach (var orb in UnityEngine.Object.FindObjectsByType<PointOrb>(FindObjectsSortMode.None))
                    {
                        if (before.Contains(orb)) continue;
                        owned.Add(orb.gameObject); spawned++;
                        Expect(orb.PointValue == 4, "drop value not preserved");
                    }
                    Expect(spawned == 1, "expected exactly one orb, got " + spawned);
                });
            }
            return report + "DestructibleObjectChecks: " + passed + " passed, " + failed + " failed";
        }
    }
}
