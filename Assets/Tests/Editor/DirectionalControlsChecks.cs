using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using KoiGame.Player;
using KoiGame.Predators;

namespace KoiGame.Tests
{
    /// <summary>Play-mode integration checks callable through Unity MCP. No scene is saved.</summary>
    public static class DirectionalControlsChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<GameObject> owned = new List<GameObject>();
        private static readonly Vector3 Origin = new Vector3(1000f, 1000f, 0f);

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, Private);
            if (field == null) throw new Exception("Missing test field: " + name);
            field.SetValue(target, value);
        }

        private static void Tick(KoiMovement player)
        {
            Physics2D.SyncTransforms();
            typeof(KoiMovement).GetMethod("FixedUpdate", Private).Invoke(player, null);
        }

        private static void Expect(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        private static KoiMovement Player(Vector2 direction)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Player/KoiPlayer.prefab");
            var go = UnityEngine.Object.Instantiate(prefab, Origin, Quaternion.identity);
            owned.Add(go);
            foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            var player = go.GetComponent<KoiMovement>();
            Set(player, "clampHorizontalPosition", false);
            Set(player.GetComponent<KoiAim2D>(), "direction", direction);
            return player;
        }

        private static void Launch(KoiMovement player, bool leap = false)
        {
            Set(player, leap ? "leapBufferCounter" : "dartBufferCounter", 1f);
            Set(player, "dartHeld", true);
            Tick(player);
        }

        private static GameObject Wall(Vector3 offset, string layer)
        {
            var go = new GameObject("ControlCheckWall");
            owned.Add(go);
            go.layer = LayerMask.NameToLayer(layer);
            go.transform.position = Origin + offset;
            go.AddComponent<BoxCollider2D>().size = new Vector2(0.1f, 2f);
            Physics2D.SyncTransforms();
            return go;
        }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            var report = new StringBuilder();
            int passed = 0, failed = 0;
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

            Check("Aim clamps, normalizes, and retains valid fallback", () =>
            {
                Expect(KoiAim2D.ClampDirection(new Vector2(1f, -5f), Vector2.up) == Vector2.right, "down-right clamp");
                Expect(KoiAim2D.ClampDirection(new Vector2(-1f, -5f), Vector2.up) == Vector2.left, "down-left clamp");
                Expect(KoiAim2D.ClampDirection(Vector2.down, Vector2.up) == Vector2.up, "directly-down fallback");
                Expect((KoiAim2D.ClampDirection(new Vector2(1f, 1f), Vector2.up) - KoiAim2D.ClampDirection(new Vector2(100f, 100f), Vector2.up)).sqrMagnitude < 0.00001f, "magnitude affected aim");
            });
            foreach (float angle in new[] { 0f, 45f, 90f, 135f, 180f })
            {
                float a = angle;
                Check("Locked Dart, no gravity or A/D at " + a, () =>
                {
                    Vector2 direction = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    var p = Player(direction);
                    Set(p, "inputX", -1f);
                    Set(p, "baseGravity", 1000f);
                    Launch(p);
                    Expect(p.IsDarting, "Dart did not start");
                    Expect((p.Velocity - direction * 11.08f).magnitude < 0.001f, "launch vector/gravity mismatch: " + p.Velocity);
                    Set(p.GetComponent<KoiAim2D>(), "direction", Vector2.down);
                    Tick(p);
                    Expect(p.IsDarting, "horizontal Dart ended");
                    Expect((p.Velocity - direction * 10.86f).magnitude < 0.001f, "aim/steering/gravity changed active vector");
                });
            }
            Check("Airborne A/D does not accelerate", () =>
            {
                var p = Player(Vector2.up); Set(p, "inputX", 1f); Tick(p);
                Expect(Mathf.Abs(p.Velocity.x) < 0.001f, "air steering still active");
            });
            Check("A/D walks only on ground and cannot override launch", () =>
            {
                var p = Player(Vector2.right);
                var floor = Wall(new Vector3(0f, -0.35f, 0f), "Ground");
                floor.GetComponent<BoxCollider2D>().size = new Vector2(4f, 0.1f);
                Set(p, "inputX", -1f); Tick(p);
                Expect(p.CanWalk && p.Velocity.x < 0f, "ground walk missing");
                Launch(p);
                Expect(!p.CanWalk && p.Velocity.x > 10f, "ground input overwrote launch");
            });
            Check("Leap keeps its vector and resumes gravity on exit", () =>
            {
                var p = Player(Vector2.right); Set(p, "inputX", -1f); Launch(p, true);
                Expect(p.IsLeaping && (p.Velocity - Vector2.right * 3f).magnitude < 0.001f, "Leap launch");
                for (int i = 0; i < 20; i++) Tick(p);
                Expect(p.IsLeaping && p.Velocity == Vector2.right * 3f, "Leap direction or gravity changed");
                for (int i = 0; i < 40 && p.IsLeaping; i++) Tick(p);
                Expect(!p.IsLeaping && p.Velocity.y < 0f && p.Velocity.x > 0f, "no gravity/momentum on exit");
            });
            Check("Dart tap/hold trajectories preserve measured baseline", () =>
            {
                int[] holds = { 0, 3, 8 };
                float[] activeDistances = { 0.22160f, 0.65160f, 1.64960f };
                float[] apexHeights = { 3.03480f, 1.19720f, 2.19520f };
                for (int n = 0; n < holds.Length; n++)
                {
                    var p = Player(Vector2.up); Set(p, "dartBufferCounter", 1f);
                    float active = 0f, apex = 0f;
                    for (int i = 0; i < 150; i++)
                    {
                        Set(p, "dartHeld", i < holds[n]); Set(p, "dartReleased", i == holds[n]); Tick(p);
                        // Compare the legacy propulsion interval separately from
                        // the final contact-protected release step.
                        bool finalContactStep = (bool)typeof(KoiMovement).GetField("dartEndsNextStep", Private).GetValue(p);
                        if (p.IsDarting && !finalContactStep) active += p.Velocity.y * Time.fixedDeltaTime;
                        if (p.Velocity.y <= 0f) break;
                        apex += p.Velocity.y * Time.fixedDeltaTime;
                    }
                    Expect(Mathf.Abs(active - activeDistances[n]) < 0.001f && Mathf.Abs(apex - apexHeights[n]) < 0.001f,
                        "hold " + holds[n] + ": active=" + active + ",apex=" + apex);
                    UnityEngine.Object.DestroyImmediate(p.gameObject);
                }
            });
            foreach (string variant in new[] { "DartPatrolEnemy", "DartChasingEnemy" })
            {
                string name = variant;
                Check(name + " swept kill preserves health, velocity and stamina", () =>
                {
                    var p = Player(Vector2.right);
                    var enemy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/" + name + ".prefab"), Origin + Vector3.right * 0.5f, Quaternion.identity);
                    owned.Add(enemy);
                    var hp = p.GetComponent<KoiHealth>(); int before = hp.CurrentHealth;
                    Launch(p);
                    Expect(!enemy.GetComponent<Collider2D>().enabled, "Dart sweep missed");
                    Expect(hp.CurrentHealth == before, "damage before kill");
                    Expect(p.IsDarting && p.Velocity.x > 10f && Mathf.Abs(p.Velocity.y) < 0.001f, "kill changed momentum/state");
                    Expect(p.GetComponent<KoiStamina>().CurrentCharges == 2, "Dart kill refilled stamina");
                });
            }
            Check("Solid blocks Dart and protects enemy behind wall", () =>
            {
                var p = Player(Vector2.right);
                Wall(Vector3.right * 0.22f, "SolidObstacle");
                var e = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/DartPatrolEnemy.prefab"), Origin + Vector3.right * 0.9f, Quaternion.identity);
                owned.Add(e);
                int bumps = 0;
                p.OnCeilingBumped += () => bumps++;
                Launch(p); Tick(p);
                Expect(!p.IsBumping && p.IsDarting, "solid cancelled the burst");
                Expect(p.Velocity.x > 10f && Mathf.Abs(p.Velocity.y) < 0.001f, "impact erased burst momentum");
                Expect(bumps == 0, "disabled bump emitted feedback");
                Expect(e.GetComponent<Collider2D>().enabled, "killed through solid");
            });
            foreach (bool leap in new[] { false, true })
            {
                bool isLeap = leap;
                Check((isLeap ? "Leap" : "Dart") + " slides along solid without losing burst momentum", () =>
                {
                    var p = Player(new Vector2(1f, 1f).normalized);
                    var wall = Wall(Vector3.right * 0.25f, "SolidObstacle");
                    wall.GetComponent<BoxCollider2D>().size = new Vector2(0.1f, 6f);
                    var previous = Physics2D.simulationMode;
                    try
                    {
                        Physics2D.simulationMode = SimulationMode2D.Script;
                        Launch(p, isLeap);
                        Physics2D.Simulate(Time.fixedDeltaTime);
                        for (int i = 0; i < 4; i++) { Tick(p); Physics2D.Simulate(Time.fixedDeltaTime); }
                        Expect(isLeap ? p.IsLeaping : p.IsDarting, "wall ended action");
                        Expect(!p.IsBumping && p.Velocity.x > 0f && p.Velocity.y > 0f, "wall erased momentum");
                        var body = p.GetComponent<Rigidbody2D>();
                        Expect(body.position.y > Origin.y + 0.1f, "did not slide along wall");
                        Expect(body.position.x < Origin.x + 0.2f, "crossed solid wall");
                        float x = body.position.x;
                        wall.GetComponent<Collider2D>().enabled = false;
                        Tick(p); Physics2D.Simulate(Time.fixedDeltaTime);
                        Expect(body.position.x > x + 0.01f, "burst did not continue after wall cleared");
                    }
                    finally { Physics2D.simulationMode = previous; }
                });
            }
            Check("Dart release step still resolves enemy contact", () =>
            {
                var p = Player(Vector2.right); Launch(p);
                var e = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/DartPatrolEnemy.prefab"), Origin + Vector3.right * 0.4f, Quaternion.identity);
                owned.Add(e);
                Set(p, "dartHeld", false); Set(p, "dartReleased", true); Tick(p);
                Expect(!e.GetComponent<Collider2D>().enabled, "release step lost Dart contact");
            });
            Check("Real physics release contact kills once without damage", () =>
            {
                var p = Player(Vector2.right);
                var e = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/DartPatrolEnemy.prefab"), Origin + Vector3.right * 5f, Quaternion.identity);
                owned.Add(e);
                foreach (var b in e.GetComponents<MonoBehaviour>()) b.enabled = false;
                Physics2D.SyncTransforms();
                float gap = p.GetComponent<Collider2D>().bounds.extents.x + e.GetComponent<Collider2D>().bounds.extents.x + 11.08f * Time.fixedDeltaTime + 4.58f * Time.fixedDeltaTime * 0.5f;
                e.transform.position = Origin + Vector3.right * gap;
                int health = p.GetComponent<KoiHealth>().CurrentHealth;
                var previous = Physics2D.simulationMode;
                try
                {
                    Physics2D.simulationMode = SimulationMode2D.Script;
                    Launch(p); Expect(e.GetComponent<Collider2D>().enabled, "enemy contacted before release step");
                    Physics2D.Simulate(Time.fixedDeltaTime);
                    Set(p, "dartHeld", false); Set(p, "dartReleased", true); Tick(p);
                    Physics2D.Simulate(Time.fixedDeltaTime);
                    Expect(!e.GetComponent<Collider2D>().enabled, "release contact failed in physics");
                    Expect(p.GetComponent<KoiHealth>().CurrentHealth == health && !p.IsHurt, "callback damaged Dart player");
                }
                finally { Physics2D.simulationMode = previous; }
            });
            Check("Non-Dart contact damages and Leap contact stays safe", () =>
            {
                var p = Player(Vector2.up); p.enabled = true;
                var e = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/DartPatrolEnemy.prefab"), Origin, Quaternion.identity);
                owned.Add(e);
                int before = p.GetComponent<KoiHealth>().CurrentHealth;
                e.GetComponent<EnemyBase>().TryResolvePlayerContact(p, p.GetComponent<Collider2D>());
                Expect(p.IsHurt && p.GetComponent<KoiHealth>().CurrentHealth < before, "non-Dart contact harmless");
                var safe = Player(Vector2.right); Launch(safe, true);
                int safeHealth = safe.GetComponent<KoiHealth>().CurrentHealth;
                e.GetComponent<EnemyBase>().TryResolvePlayerContact(safe, safe.GetComponent<Collider2D>());
                Expect(safe.GetComponent<KoiHealth>().CurrentHealth == safeHealth && e.GetComponent<Collider2D>().enabled, "Leap damaged player or killed enemy");
            });
            Check("Stomp resolves when Leap ends in the same contact frame", () =>
            {
                var p = Player(Vector2.up);
                var e = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/StompChasingEnemy.prefab"), Origin + Vector3.down * 1f, Quaternion.identity);
                owned.Add(e);
                var enemy = e.GetComponent<EnemyBase>();
                Set(p, "isLeaping", true);
                Set(p, "velocity", Vector2.zero);
                enemy.TryResolvePlayerContact(p, p.GetComponent<Collider2D>());
                Set(p, "isLeaping", false);
                enemy.TryResolvePlayerContact(p, p.GetComponent<Collider2D>());
                Expect(!e.GetComponent<Collider2D>().enabled, "same-frame Leap exit skipped stomp resolution");
                Expect(p.Velocity.y > 0f, "stomp did not bounce player");
            });
            Check("Phase exit checks lower capsule penetration", () =>
            {
                var p = Player(Vector2.right); Launch(p, true);
                Bounds bounds = p.GetComponent<Collider2D>().bounds;
                var terrain = Wall(new Vector3(0f, bounds.min.y - Origin.y + 0.03f, 0f), "Ground");
                terrain.GetComponent<BoxCollider2D>().size = new Vector2(0.05f, 0.05f);
                Set(p, "leapTimer", 0f); Tick(p);
                Expect(p.IsPhasing, "restored collisions inside lower capsule");
            });
            Check("Hurt interrupts queued obstacle bump", () =>
            {
                var p = Player(Vector2.right); Launch(p);
                Set(p, "pendingActionImpact", true); Set(p, "pendingImpactNormal", Vector2.left);
                p.enabled = true; // Reconnect the health event subscription.
                p.GetComponent<KoiHealth>().TakeDamage(new KoiGame.Core.DamageInfo(1, Vector2.left, 12f, p.transform.position, null));
                Tick(p);
                Expect(p.IsHurt && !p.IsBumping && p.Velocity.y > 0f, "queued bump overwrote hurt recoil");
            });
            Check("Phase recovery is bounded and retains immunity", () =>
            {
                var p = Player(Vector2.right); Launch(p, true);
                var terrain = Wall(Vector3.zero, "Ground"); terrain.GetComponent<BoxCollider2D>().size = new Vector2(4f, 4f);
                Set(p, "leapTimer", 0f); Set(p, "lastSafePosition", (Vector2)Origin + Vector2.up * 5f); Tick(p);
                Expect(!p.IsLeaping && p.IsPhasing && p.GetComponent<KoiHealth>().IsInvincible, "phase recovery state");
                for (int i = 0; i < 30; i++) Tick(p);
                Expect(!p.IsPhasing && p.GetComponent<Collider2D>().excludeLayers.value == 0, "phase recovery never ends");
            });
            Check("Spawn inside terrain recovers locally without origin teleport", () =>
            {
                var terrain = Wall(Vector3.zero, "Ground"); terrain.GetComponent<BoxCollider2D>().size = new Vector2(4f, 4f);
                var p = Player(Vector2.right); Launch(p, true);
                // A grounded spawn retains the existing landing Leap cooldown.
                for (int i = 0; i < 10 && !p.IsLeaping; i++) Tick(p);
                Expect(p.IsLeaping, "buffered Leap did not execute after landing cooldown");
                Set(p, "leapTimer", 0f); Tick(p);
                for (int i = 0; i < 30; i++) Tick(p);
                Expect(!p.IsPhasing, "did not find clear fallback");
                Expect(Vector2.Distance(p.transform.position, Origin) < 20f, "teleported to origin");
                Expect(!p.GetComponent<Collider2D>().Distance(terrain.GetComponent<Collider2D>()).isOverlapped, "fallback still inside terrain");
            });
            Check("Supplied arrow follows aim independently of body spin", () =>
            {
                var p = Player(Vector2.up);
                var indicator = p.GetComponent<KoiAimIndicator>();
                typeof(KoiAimIndicator).GetMethod("LateUpdate", Private).Invoke(indicator, null);
                var arrow = p.transform.Find("AimArrow");
                Expect(arrow != null && arrow.GetComponent<SpriteRenderer>().sprite != null, "supplied sprite not wired");
                Expect(Vector3.Distance(arrow.position, Origin + Vector3.up * 0.6f) < 0.001f, "arrow offset");
                p.transform.Find("KoiBody").rotation = Quaternion.Euler(0f, 0f, 53f);
                Set(p.GetComponent<KoiAim2D>(), "direction", Vector2.left);
                typeof(KoiAimIndicator).GetMethod("LateUpdate", Private).Invoke(indicator, null);
                Expect(Mathf.Abs(Mathf.DeltaAngle(arrow.eulerAngles.z, 270f)) < 0.01f, "body spin changed arrow");
            });
            Check("Live mouse/controller selection and neutral stick retain aim", () =>
            {
                var p = Player(Vector2.up);
                var aim = p.GetComponent<KoiAim2D>();
                var cameraObject = new GameObject("AimCheckCamera"); owned.Add(cameraObject);
                cameraObject.transform.position = Origin + Vector3.back * 10f;
                var camera = cameraObject.AddComponent<UnityEngine.Camera>(); camera.orthographic = true; camera.orthographicSize = 5f;
                Set(aim, "aimCamera", camera);
                var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
                var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
                void UpdateAim() { UnityEngine.InputSystem.InputSystem.Update(); typeof(KoiAim2D).GetMethod("Update", Private).Invoke(aim, null); }
                try
                {
                    Vector2 pointer = camera.WorldToScreenPoint(Origin + Vector3.up * 2f);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = pointer }); UpdateAim();
                    Expect((aim.AimDirection - Vector2.up).magnitude < 0.001f, "mouse conversion");
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new Vector2(0.5f, 0.5f) }); UpdateAim();
                    Vector2 weak = aim.AimDirection;
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = Vector2.one }); UpdateAim();
                    Expect((aim.AimDirection - weak).magnitude < 0.001f, "stick magnitude changed direction");
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = Vector2.zero }); UpdateAim();
                    Expect((aim.AimDirection - weak).magnitude < 0.001f, "neutral stick reset aim");
                    pointer = camera.WorldToScreenPoint(Origin + Vector3.left * 2f + Vector3.down);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = pointer }); UpdateAim();
                    Expect((aim.AimDirection - Vector2.left).magnitude < 0.001f, "mouse switch or lower clamp");
                }
                finally { UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse); UnityEngine.InputSystem.InputSystem.RemoveDevice(pad); }
            });
            report.AppendLine("RESULT " + passed + " passed, " + failed + " failed");
            return report.ToString();
        }
    }
}
