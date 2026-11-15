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
        private bool looking;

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
            bool look = !IsOverview && Application.isFocused && mouse.rightButton.isPressed && !keyboard.escapeKey.wasPressedThisFrame;
            if (look != looking)
            {
                looking = look;
                Cursor.lockState = look ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !look;
            }
            if (IsOverview) return;
            if (looking)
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
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12, 12, Mathf.Min(Screen.width - 24, 580), 26),
                IsOverview ? "O: Overview    G: Walk    F: Fly" :
                "WASD: Move    RMB: Look    Shift: Fast    Q/E: Down/Up (Fly)    O: Overview");
        }

        private void OnDisable()
        {
            if (!looking) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            looking = false;
        }
    }
}
