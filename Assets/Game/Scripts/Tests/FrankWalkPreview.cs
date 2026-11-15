using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    /// <summary>Isolated model-deformation test, without antagonist AI or gameplay rules.</summary>
    public sealed class FrankWalkPreview : MonoBehaviour
    {
        public const int AnimationPoseFps = 8;
        [Header("Model")]
        [SerializeField] private Animation modelAnimation;
        [SerializeField] private AnimationClip walkingClip;
        [Header("Preview route")]
        [SerializeField, Min(.5f)] private float routeRadius = 3.2f;
        [SerializeField, Min(.01f)] private float walkingSpeed = .9f;
        [Tooltip("Half speed slows the model and its route together.")]
        [SerializeField, Range(.1f, 2f)] private float playbackRate = 1f;
        [Header("Controls")]
        [SerializeField] private bool showControls = true;
        private bool paused;
        private float elapsed;
        private AnimationState state;
        private float lastPoseTime = float.NaN;
        public float Elapsed => elapsed;
        public float DistanceTravelled => elapsed * walkingSpeed;
        public bool IsPaused => paused;
        public float PlaybackRate => playbackRate;

        public static float AnimationSampleTime(float time, float clipLength)
        {
            return Mathf.Repeat(Mathf.Floor(Mathf.Max(0f, time) * AnimationPoseFps) / AnimationPoseFps, Mathf.Max(.001f, clipLength));
        }

        public static Vector3 RoutePosition(float time, float radius, float speed)
        {
            radius = Mathf.Max(.5f, radius);
            float angle = time * Mathf.Max(0f, speed) / radius;
            return new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
        }
        public static Quaternion RouteRotation(float time, float radius, float speed)
        {
            float angle = time * Mathf.Max(0f, speed) / Mathf.Max(.5f, radius);
            return Quaternion.LookRotation(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)));
        }
        private void OnEnable()
        {
            elapsed = 0f;
            paused = false;
            lastPoseTime = float.NaN;
            if (!modelAnimation || !walkingClip)
            {
                Debug.LogError("Frank walk preview needs its model animation and walking clip.", this);
                enabled = false;
                return;
            }
            modelAnimation.playAutomatically = false;
            modelAnimation.Stop();
            modelAnimation.AddClip(walkingClip, walkingClip.name);
            modelAnimation.Play(walkingClip.name);
            state = modelAnimation[walkingClip.name];
            state.speed = 0f;
            state.wrapMode = WrapMode.Loop;
            SamplePose();
        }
        private void Update()
        {
            var keyboard = Application.isFocused ? Keyboard.current : null;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame) paused = !paused;
                if (keyboard.tKey.wasPressedThisFrame) ToggleSpeed();
            }
            if (!paused) elapsed += Time.deltaTime * playbackRate;
            transform.SetPositionAndRotation(RoutePosition(elapsed, routeRadius, walkingSpeed), RouteRotation(elapsed, routeRadius, walkingSpeed));
        }
        private void LateUpdate() { SamplePose(); }
        private void SamplePose()
        {
            if (state == null) return;
            float sampleTime = AnimationSampleTime(elapsed, walkingClip.length);
            if (sampleTime == lastPoseTime) return;
            lastPoseTime = sampleTime;
            state.enabled = true;
            state.weight = 1f;
            // Only the character pose is held at 8 Hz; route, input and camera remain continuous.
            state.time = sampleTime;
            modelAnimation.Sample();
        }
        private void OnDisable()
        {
            if (modelAnimation) modelAnimation.Stop();
            state = null;
        }
        private void ToggleSpeed() { playbackRate = playbackRate < .75f ? 1f : .5f; }
        private void OnGUI()
        {
            if (!showControls) return;
            GUILayout.BeginArea(new Rect(14, 12, 490, 145), GUI.skin.box);
            GUILayout.Label("ФРЭНК · ПРОВЕРКА ХОДЬБЫ");
            GUILayout.Label("1 — спереди   2 — сбоку   3 — площадка   4 — сзади");
            GUILayout.Label("ПКМ — вращать камеру · колесо — приблизить");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "Продолжить [Пробел]" : "Пауза [Пробел]", GUILayout.Width(180))) paused = !paused;
            if (GUILayout.Button(playbackRate < .75f ? "Скорость ×0.5 [T]" : "Скорость ×1 [T]", GUILayout.Width(170))) ToggleSpeed();
            GUILayout.EndHorizontal();
            GUILayout.Label("Анимация — 8 fps · тестовая походка");
            GUILayout.EndArea();
        }
    }
}
