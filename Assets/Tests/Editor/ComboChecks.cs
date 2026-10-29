using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using KoiGame.Core;
using KoiGame.Player;
using KoiGame.Predators;

namespace KoiGame.Tests
{
    /// <summary>Play-mode combo checks using real kill resolution, ground detection and HUD assets.</summary>
    public static class ComboChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 Origin = new Vector3(4000f, 4000f, 0f);
        private static readonly List<GameObject> owned = new List<GameObject>();

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static KoiMovement Player(out MonoBehaviour combo)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Player/KoiPlayer.prefab");
            var go = UnityEngine.Object.Instantiate(prefab, Origin, Quaternion.identity);
            owned.Add(go);
            combo = go.GetComponent("KoiComboCounter") as MonoBehaviour;
            Expect(combo != null, "KoiComboCounter missing from player prefab");
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>())
                if (behaviour != combo) behaviour.enabled = false;
            var p = go.GetComponent<KoiMovement>();
            typeof(KoiMovement).GetField("clampHorizontalPosition", Private).SetValue(p, false);
            return p;
        }

        private static int Count(MonoBehaviour combo) => (int)combo.GetType().GetProperty("Count").GetValue(combo);
        private static void Reset(MonoBehaviour combo) => combo.GetType().GetMethod("ResetCombo").Invoke(combo, null);

        private static EnemyBase Kill(KoiMovement p, string prefab, bool dart)
        {
            typeof(KoiMovement).GetField("velocity", Private).SetValue(p, Vector2.zero);
            typeof(KoiMovement).GetField("isDarting", Private).SetValue(p, dart);
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), Origin + Vector3.down * 0.5f, Quaternion.identity);
            owned.Add(go);
            Physics2D.SyncTransforms();
            var target = go.GetComponent<EnemyBase>();
            Expect(target.TryResolvePlayerContact(p) && target.IsDeadForMovementCheck, "target was not killed");
            return target;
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

            Check("All enemy variants and both destructible attacks add one each", () =>
            {
                var p = Player(out var combo);
                Expect(Count(combo) == 0, "new combo is not zero");
                int expected = 0;
                foreach (string name in new[] { "StompPatrolEnemy", "StompChasingEnemy", "DartPatrolEnemy", "DartChasingEnemy" })
                {
                    var target = Kill(p, "Assets/Prefabs/Enemies/" + name + ".prefab", name.StartsWith("Dart"));
                    target.TryResolvePlayerContact(p); target.TakeDamage(1);
                    Expect(Count(combo) == ++expected, "kill counted incorrectly: " + name);
                }
                foreach (bool dart in new[] { false, true })
                {
                    Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", dart);
                    Expect(Count(combo) == ++expected, "destruction counted incorrectly");
                }
            });
            Check("Empty Dart, Leap and bounce do not increment", () =>
            {
                var p = Player(out var combo);
                typeof(KoiMovement).GetMethod("ExecuteDart", Private).Invoke(p, null);
                typeof(KoiMovement).GetMethod("ExecuteLeap", Private).Invoke(p, null);
                p.Bounce(8.5f);
                Expect(Count(combo) == 0, "empty action counted");
            });
            Check("Taking damage preserves the combo", () =>
            {
                var p = Player(out var combo);
                Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", true);
                Expect(p.GetComponent<KoiHealth>().TakeDamage(new DamageInfo(1, Vector2.up)), "damage rejected");
                Expect(Count(combo) == 1, "damage reset the combo");
            });
            foreach (string layer in new[] { "Ground", "SolidObstacle" })
            {
                string groundLayer = layer;
                Check(groundLayer + " landing resets once, next kill starts at one", () =>
                {
                    var p = Player(out var combo);
                    Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", false);
                    typeof(KoiMovement).GetField("velocity", Private).SetValue(p, Vector2.zero);
                    var floor = new GameObject("ComboCheckFloor"); owned.Add(floor);
                    floor.layer = LayerMask.NameToLayer(groundLayer);
                    floor.transform.position = Origin + Vector3.down * 0.35f;
                    floor.AddComponent<BoxCollider2D>().size = new Vector2(4f, 0.1f);
                    Physics2D.SyncTransforms();
                    typeof(KoiMovement).GetMethod("FixedUpdate", Private).Invoke(p, null);
                    Expect(p.IsGrounded && Count(combo) == 0, "landing did not reset combo");
                    Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", false);
                    Expect(Count(combo) == 1, "next combo did not start at one");
                });
            }
            Check("ResetCombo clears only combo state", () =>
            {
                var p = Player(out var combo);
                Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", true);
                var stamina = p.GetComponent<KoiStamina>(); stamina.TryConsumeDart();
                int charges = stamina.CurrentCharges, health = p.GetComponent<KoiHealth>().CurrentHealth;
                Vector2 velocity = p.Velocity;
                Reset(combo); Reset(combo);
                Expect(Count(combo) == 0, "explicit reset failed");
                Expect(stamina.CurrentCharges == charges && p.GetComponent<KoiHealth>().CurrentHealth == health && p.Velocity == velocity, "reset changed player state");
            });
            Check("Counter reenable does not duplicate kill subscriptions", () =>
            {
                var p = Player(out var combo);
                combo.enabled = false; combo.enabled = true; combo.enabled = false; combo.enabled = true;
                Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", true);
                Expect(Count(combo) == 1, "subscription duplicated");
            });
            Check("HUD displays zero, increments, resets, and refreshes after reenable", () =>
            {
                var p = Player(out var combo);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/ComboHUD.prefab");
                Expect(prefab != null, "ComboHUD prefab missing");
                var go = UnityEngine.Object.Instantiate(prefab); owned.Add(go);
                go.SetActive(false);
                var hud = go.GetComponent("ComboHUD") as MonoBehaviour;
                Expect(hud != null, "ComboHUD component missing");
                hud.GetType().GetField("comboCounter", Private).SetValue(hud, combo);
                go.SetActive(true);
                var text = go.GetComponentInChildren<Text>();
                Expect(text.text == "COMBO 0", "initial HUD text");
                Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", true);
                Expect(text.text == "COMBO 1", "HUD missed count change");
                Reset(combo);
                Expect(text.text == "COMBO 0", "HUD missed reset");
                go.SetActive(false);
                Kill(p, "Assets/Prefabs/Destructibles/DestructibleObject.prefab", true);
                go.SetActive(true);
                Expect(text.text == "COMBO 1", "HUD missed state on reenable");
            });
            return report + "ComboChecks: " + passed + " passed, " + failed + " failed";
        }
    }
}
