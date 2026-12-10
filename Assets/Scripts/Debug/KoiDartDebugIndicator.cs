using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Debugging
{
    /// <summary>
    /// Small test-scene HUD for verifying the exact Dart state during play tests.
    /// Attach this only to the player in a test scene.
    /// </summary>
    public sealed class KoiDartDebugIndicator : MonoBehaviour
    {
        [SerializeField] private Vector2 screenOffset = new Vector2(20f, 20f);

        private KoiMovement movement;
        private KoiStamina stamina;
        private GUIStyle labelStyle;

        private void Awake()
        {
            movement = GetComponent<KoiMovement>();
            stamina = GetComponent<KoiStamina>();
        }

        private void OnGUI()
        {
            if (movement == null) return;

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft,
                    normal = { textColor = Color.white }
                };
            }

            bool darting = movement.IsDarting;
            string state = darting ? "DARTING" : "NOT DARTING";
            string staminaText = stamina != null
                ? $"\nStamina: {stamina.CurrentCharges}/{stamina.MaxCharges}"
                : string.Empty;
            var aim = movement.GetComponent<KoiAim2D>();
            string text = $"Dart: {state} | Leap: {movement.IsLeaping}\n" +
                $"Aim: {(aim != null ? aim.AimAngle : 90f):0}° | Launch: {Mathf.Atan2(movement.ActionDirection.y, movement.ActionDirection.x) * Mathf.Rad2Deg:0}°\n" +
                $"Velocity: {movement.Velocity.x:0.00}, {movement.Velocity.y:0.00} | Walk: {movement.CanWalk}{staminaText}";

            Rect background = new Rect(screenOffset.x - 6f, screenOffset.y - 4f, 450f, 104f);
            Color previousColor = GUI.color;
            GUI.color = darting ? new Color(0.1f, 0.75f, 0.2f, 0.85f) : new Color(0.1f, 0.1f, 0.1f, 0.75f);
            GUI.Box(background, GUIContent.none);
            GUI.color = previousColor;
            GUI.Label(new Rect(screenOffset.x, screenOffset.y, 440f, 100f), text, labelStyle);
        }
    }
}
