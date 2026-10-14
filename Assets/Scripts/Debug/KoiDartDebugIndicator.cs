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
            string text = $"Dart: {state}\nVelocity Y: {movement.Velocity.y:0.00}{staminaText}";

            Rect background = new Rect(screenOffset.x - 6f, screenOffset.y - 4f, 280f, 78f);
            Color previousColor = GUI.color;
            GUI.color = darting ? new Color(0.1f, 0.75f, 0.2f, 0.85f) : new Color(0.1f, 0.1f, 0.1f, 0.75f);
            GUI.Box(background, GUIContent.none);
            GUI.color = previousColor;
            GUI.Label(new Rect(screenOffset.x, screenOffset.y, 270f, 70f), text, labelStyle);
        }
    }
}
