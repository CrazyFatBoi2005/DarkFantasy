using UnityEngine;
using UnityEngine.InputSystem;

namespace UHPA.Playground.Showcase
{
    [RequireComponent(typeof(Camera))]
    public sealed class GaitShowcaseCamera : MonoBehaviour
    {
        private const string Help = "1–9 станции · − залезание (10) · = прыжки (11) · V перелёт (12) · [ ] листать станции · 0 обзор · F следить · ПКМ+WASD камера · колесо зум · T замедление ×4 · P пауза · R заново";
        [SerializeField] private GaitShowcaseDirector director;
        [SerializeField, Tooltip("Camera travel speed in metres per second.")] private float flySpeed = 6;
        [SerializeField, Tooltip("Degrees per mouse pixel, independent of frame duration.")] private float mouseSensitivity = .15f;
        [SerializeField, Tooltip("Exponential camera response in inverse seconds.")] private float response = 7;
        [SerializeField, Tooltip("Follow distance in metres, scaled up for large bodies.")] private float followDistance = 2.5f;
        private int station = -1, followed = -1;
        private bool travelling, paused, slow, ownsTime;
        private float originalTimeScale;
        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private string caption = "Обзор · все станции";
        private GUIStyle labelStyle;
        private readonly GUIContent helpContent = new GUIContent(Help);
        private readonly GUIContent captionContent = new GUIContent("Обзор · все станции");

        public void Configure(GaitShowcaseDirector source)
        {
            director = source;
            Overview(true);
        }

        private void OnEnable()
        {
            originalTimeScale = Time.timeScale;
            ownsTime = true;
            paused = slow = false;
        }

        private void Start()
        {
            if (director != null) Overview(true);
        }

        private void OnDisable()
        {
            if (ownsTime) Time.timeScale = originalTimeScale;
            ownsTime = false;
        }

        private void Update()
        {
            if (director == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit0Key.wasPressedThisFrame) Overview(false);
                if (keyboard.digit1Key.wasPressedThisFrame) SelectStation(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectStation(1);
                if (keyboard.digit3Key.wasPressedThisFrame) SelectStation(2);
                if (keyboard.digit4Key.wasPressedThisFrame) SelectStation(3);
                if (keyboard.digit5Key.wasPressedThisFrame) SelectStation(4);
                if (keyboard.digit6Key.wasPressedThisFrame) SelectStation(5);
                if (keyboard.digit7Key.wasPressedThisFrame) SelectStation(6);
                if (keyboard.digit8Key.wasPressedThisFrame) SelectStation(7);
                if (keyboard.digit9Key.wasPressedThisFrame) SelectStation(8);
                // Stations 10 (terrain: mantle) and 11 (jumps) have no digit key: minus and equals.
                if (keyboard.minusKey.wasPressedThisFrame && FindBody(9, 0) != null) SelectStation(9);
                if (keyboard.equalsKey.wasPressedThisFrame && FindBody(10, 0) != null) SelectStation(10);
                if (keyboard.vKey.wasPressedThisFrame && FindBody(11, 0) != null) SelectStation(11);
                // [ and ] step through every station, whatever their number.
                if (keyboard.leftBracketKey.wasPressedThisFrame) StepStation(-1);
                if (keyboard.rightBracketKey.wasPressedThisFrame) StepStation(1);
                if (keyboard.fKey.wasPressedThisFrame) CycleFollow();
                if (keyboard.tKey.wasPressedThisFrame) { slow = !slow; ApplyTime(); }
                if (keyboard.pKey.wasPressedThisFrame) { paused = !paused; ApplyTime(); }
                if (keyboard.rKey.wasPressedThisFrame) director.RestartLoops();
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                ExitFollow();
                travelling = false;
                var delta = mouse.delta.ReadValue() * mouseSensitivity;
                var angles = transform.eulerAngles;
                float pitch = angles.x > 180 ? angles.x - 360 : angles.x;
                transform.rotation = Quaternion.Euler(Mathf.Clamp(pitch - delta.y, -89, 89), angles.y + delta.x, 0);
                if (keyboard != null)
                {
                    float x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
                    float y = (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0);
                    float z = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
                    float speed = flySpeed * ((keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed) ? 3 : 1);
                    transform.position += (transform.rotation * Vector3.ClampMagnitude(new Vector3(x, y, z), 1)) * (speed * Time.unscaledDeltaTime);
                }
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f)
            {
                ExitFollow();
                travelling = false;
                transform.position += transform.forward * (scroll * .01f);
            }
        }

        private void LateUpdate()
        {
            if (director == null) return;
            if (followed >= 0)
            {
                var body = FindBody(station, followed);
                if (body != null)
                {
                    var focus = body.transform.position + Vector3.up * body.BodyHeight * .55f;
                    float distance = Mathf.Max(followDistance, body.BodyHeight * 1.25f);
                    targetPosition = focus + new Vector3(-.65f, .35f, -.8f).normalized * distance;
                    targetRotation = Quaternion.LookRotation(focus - targetPosition, Vector3.up);
                    travelling = true;
                }
            }
            if (!travelling) return;
            float blend = 1 - Mathf.Exp(-response * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPosition, blend), Quaternion.Slerp(transform.rotation, targetRotation, blend));
        }

        private void ExitFollow()
        {
            if (followed < 0) return;
            followed = -1;
            var body = FindBody(station, 1) ?? FindBody(station, 0);
            if (body != null) SetCaption((station + 1) + " · " + body.StationTitle);
        }

        private void ApplyTime() => Time.timeScale = paused ? 0 : slow ? .25f : 1;

        private GaitShowcaseLoop FindBody(int stationIndex, int bodyIndex)
        {
            var bodies = director.Bodies;
            if (bodies == null) return null;
            for (int i = 0; i < bodies.Length; i++)
                if (bodies[i] != null && bodies[i].StationIndex == stationIndex && bodies[i].BodyIndex == bodyIndex) return bodies[i];
            return null;
        }

        private void SelectStation(int index)
        {
            station = index;
            followed = -1;
            var body = FindBody(index, 1) ?? FindBody(index, 0);
            if (body == null) return;
            var focus = body.StationCenter + Vector3.up * body.BodyHeight * .6f;
            float extent = Mathf.Max(body.BodyHeight * 2, body.StationExtent);
            targetPosition = focus + new Vector3(-.65f, .5f, -.8f) * extent;
            targetRotation = Quaternion.LookRotation(focus - targetPosition, Vector3.up);
            travelling = true;
            SetCaption((index + 1) + " · " + body.StationTitle);
        }

        private void StepStation(int delta)
        {
            int count = 0;
            while (FindBody(count, 0) != null) count++;
            if (count == 0) return;
            int next = station < 0 ? (delta > 0 ? 0 : count - 1) : ((station + delta) % count + count) % count;
            SelectStation(next);
        }

        private void CycleFollow()
        {
            if (station < 0) SelectStation(0);
            int count = 0;
            while (FindBody(station, count) != null) count++;
            followed = (followed + 1) % Mathf.Max(1, count);
            var body = FindBody(station, followed);
            if (body != null) SetCaption((station + 1) + " · " + body.StationTitle + " / " + body.BodyName);
        }

        private void Overview(bool immediate)
        {
            station = followed = -1;
            if (director == null) return;
            var focus = director.OverviewCenter;
            float spacing = Mathf.Max(8, director.StationSpacing);
            targetPosition = focus + new Vector3(-1.5f, 3.3f, -3.3f) * spacing;
            targetRotation = Quaternion.LookRotation(focus - targetPosition, Vector3.up);
            travelling = true;
            SetCaption("Обзор · все станции");
            if (immediate) transform.SetPositionAndRotation(targetPosition, targetRotation);
        }

        private void SetCaption(string value)
        {
            caption = value;
            captionContent.text = caption;
        }

        private void OnGUI()
        {
            if (labelStyle == null) labelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 16, wordWrap = false };
            GUI.Label(new Rect(12, 12, Mathf.Min(700, Screen.width - 24), 32), captionContent, labelStyle);
            GUI.Label(new Rect(12, Screen.height - 42, Screen.width - 24, 30), helpContent, labelStyle);
        }
    }
}
