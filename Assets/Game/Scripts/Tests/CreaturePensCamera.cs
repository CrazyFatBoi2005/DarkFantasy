using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    [RequireComponent(typeof(Camera))]
    public sealed class CreaturePensCamera : MonoBehaviour
    {
        private enum Mode { Overview, Walk, Fly }

        private Camera view;
        private Vector3 overviewPosition;
        private Quaternion overviewRotation;
        private Mode mode;
        private float yaw, pitch;
        private bool mouseCaptured;

        public bool IsOverview => mode == Mode.Overview;

        private void Awake()
        {
            view = GetComponent<Camera>();
            overviewPosition = transform.position;
            overviewRotation = transform.rotation;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;
            if (keyboard.oKey.wasPressedThisFrame) SetMode(Mode.Overview);
            if (keyboard.gKey.wasPressedThisFrame) SetMode(Mode.Walk);
            if (keyboard.fKey.wasPressedThisFrame) SetMode(Mode.Fly);
            if (keyboard.escapeKey.wasPressedThisFrame || !Application.isFocused) CaptureMouse(false);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (!PressWorldButton(mouse.position.ReadValue()) && !IsOverview) CaptureMouse(true);
            }
            if (IsOverview) return;
            if (mouseCaptured)
            {
                var delta = mouse.delta.ReadValue() * .12f;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            }

            var heading = Quaternion.Euler(0, yaw, 0);
            var direction = (mode == Mode.Fly ? transform.forward : heading * Vector3.forward) *
                ((keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            direction += (heading * Vector3.right) * ((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0));
            if (mode == Mode.Fly)
                direction += Vector3.up * ((keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0));
            float speed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? 8 : 3.5f;
            transform.position += Vector3.ClampMagnitude(direction, 1) * (speed * Time.unscaledDeltaTime);
        }

        private void SetMode(Mode next)
        {
            if (mode == next) return;
            if (next == Mode.Overview)
                transform.SetPositionAndRotation(overviewPosition, overviewRotation);
            else if (mode == Mode.Overview)
            {
                transform.SetPositionAndRotation(new Vector3(0, next == Mode.Walk ? 1.65f : 6, -9),
                    Quaternion.Euler(next == Mode.Walk ? 0 : 22, 0, 0));
                yaw = 0;
                pitch = next == Mode.Walk ? 0 : 22;
            }
            else if (next == Mode.Walk)
                transform.position = new Vector3(transform.position.x, 1.65f, transform.position.z);
            mode = next;
            view.orthographic = IsOverview;
            CaptureMouse(!IsOverview);
        }

        private bool PressWorldButton(Vector2 pointer)
        {
            Vector2 uv = new Vector2(.5f, .5f);
            if (!mouseCaptured)
            {
                var rect = new Rect(0, 0, Screen.width, Screen.height);
                if (TryGetComponent<ReadablePixelCanvas>(out var pixels) && pixels.TryGetDisplayRect(out var display))
                    rect = display;
                if (!rect.Contains(pointer)) return false;
                uv = Rect.PointToNormalized(rect, pointer);
            }
            if (!Physics.Raycast(view.ViewportPointToRay(uv), out var hit, view.farClipPlane)) return false;
            var panel = hit.collider.GetComponentInParent<CreaturePenControls>();
            return panel && panel.Press(hit.collider);
        }

        private void CaptureMouse(bool capture)
        {
            if (mouseCaptured == capture) return;
            mouseCaptured = capture;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12, 12, Mathf.Min(Screen.width - 24, 650), 26),
                IsOverview ? "O: Overview    G: Walk    F: Fly    Click a pen button" :
                "WASD: Move    Mouse: Look    Click: Use    Esc: Free cursor    Q/E: Down/Up    O: Overview");
            if (mouseCaptured) GUI.Label(new Rect(Screen.width * .5f - 4, Screen.height * .5f - 10, 16, 20), "+");
        }

        private void OnDisable() => CaptureMouse(false);
    }
}
