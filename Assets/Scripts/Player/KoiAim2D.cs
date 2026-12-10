using UnityEngine;
using UnityEngine.InputSystem;

namespace KoiGame.Player
{
    /// <summary>Direction input only. Does not write player velocity.</summary>
    public sealed class KoiAim2D : MonoBehaviour
    {
        [SerializeField] private UnityEngine.Camera aimCamera;
        [SerializeField, Range(0.05f, 0.9f)] private float stickDeadzone = 0.2f;
        private Vector2 direction = Vector2.up;
        private Vector2 previousMouse;
        private Vector2 previousStick;
        private bool mouseInitialized;
        private bool useController;

        public Vector2 AimDirection => direction;
        public float AimAngle => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        public static Vector2 ClampDirection(Vector2 raw, Vector2 fallback)
        {
            raw.y = Mathf.Max(0f, raw.y);
            return raw.sqrMagnitude > 0.000001f ? raw.normalized : fallback;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var gamepad = Gamepad.current;
            Vector2 stick = gamepad != null ? gamepad.leftStick.ReadValue() : Vector2.zero;
            Vector2 pointer = mouse != null ? mouse.position.ReadValue() : previousMouse;
            bool mouseMoved = mouse != null && (!mouseInitialized || (pointer - previousMouse).sqrMagnitude > 0.25f);
            bool stickMoved = stick.magnitude >= stickDeadzone &&
                ((stick - previousStick).sqrMagnitude > 0.0001f || previousStick.magnitude < stickDeadzone);

            if (mouseMoved) useController = false;
            if (stickMoved) useController = true;
            if (useController)
            {
                if (stick.magnitude >= stickDeadzone) direction = ClampDirection(stick, direction);
            }
            else if (mouse != null)
            {
                if (aimCamera == null) aimCamera = UnityEngine.Camera.main;
                if (aimCamera != null)
                {
                    Ray ray = aimCamera.ScreenPointToRay(pointer);
                    Plane playerPlane = new Plane(Vector3.forward, transform.position);
                    if (playerPlane.Raycast(ray, out float distance))
                        direction = ClampDirection((Vector2)(ray.GetPoint(distance) - transform.position), direction);
                }
            }
            previousMouse = pointer;
            previousStick = stick;
            mouseInitialized = mouse != null;
        }
    }
}
