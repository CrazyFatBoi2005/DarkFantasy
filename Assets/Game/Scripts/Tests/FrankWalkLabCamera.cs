using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    public sealed class FrankWalkLabCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(1f)] private float distance = 9f;
        [SerializeField] private float yaw = 32f;
        [SerializeField, Range(-15f, 75f)] private float pitch = 18f;
        [SerializeField, Min(.01f)] private float mouseSensitivity = .15f;
        [SerializeField, Min(.01f)] private float zoomSensitivity = .002f;
        [SerializeField] private bool overview = true;
        private float relativeYaw;
        private void LateUpdate()
        {
            if (!target) return;
            var keyboard = Application.isFocused ? Keyboard.current : null;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) SetView(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SetView(1);
                if (keyboard.digit3Key.wasPressedThisFrame) SetView(2);
                if (keyboard.digit4Key.wasPressedThisFrame) SetView(3);
            }
            var mouse = Application.isFocused ? Mouse.current : null;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                    if (overview) yaw += delta.x; else relativeYaw += delta.x;
                    pitch = Mathf.Clamp(pitch - delta.y, -10f, 70f);
                }
                distance = Mathf.Clamp(distance * Mathf.Exp(-mouse.scroll.ReadValue().y * zoomSensitivity), 1.2f, 15f);
            }
            float angle = overview ? yaw : target.eulerAngles.y + relativeYaw;
            Vector3 focus = (overview ? Vector3.zero : target.position) + Vector3.up * 1.12f;
            transform.position = focus + Quaternion.Euler(-pitch, angle, 0f) * (Vector3.forward * distance);
            transform.LookAt(focus);
        }
        public void SetView(int view)
        {
            overview = view == 2;
            relativeYaw = view == 1 ? 90f : view == 3 ? 180f : 0f;
            distance = overview ? 9f : 3.3f;
            pitch = overview ? 18f : 3f;
        }
    }
}
