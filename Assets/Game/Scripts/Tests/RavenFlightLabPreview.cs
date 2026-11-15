using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    /// <summary>Isolated art laboratory. Event triggers and gameplay routing remain external.</summary>
    public sealed class RavenFlightLabPreview : MonoBehaviour
    {
        public const int PoseFps = 8;
        public enum FlightPhase { Perched, Takeoff, Flying, Landing, Resting }
        public struct FlightSample
        {
            public Vector3 position;
            public Quaternion rotation;
            public FlightPhase phase;
            public float clipTime;
            public int leg;
        }

        [Header("Visual")]
        [SerializeField] private Animation modelAnimation;
        [SerializeField] private AnimationClip perchClip;
        [SerializeField] private AnimationClip takeoffClip;
        [SerializeField] private AnimationClip flightClip;
        [SerializeField] private AnimationClip landingClip;
        [Header("Laboratory anchors")]
        [SerializeField] private Transform perchA;
        [SerializeField] private Transform perchB;
        [Header("Timing")]
        [SerializeField, Min(.125f)] private float initialPerch = 1.5f;
        [SerializeField, Min(.125f)] private float takeoffDuration = .75f;
        [SerializeField, Min(.125f)] private float flightDuration = 3.75f;
        [SerializeField, Min(.125f)] private float landingDuration = 1f;
        [SerializeField, Min(1f)] private float restingDuration = 3f;
        [SerializeField, Min(.2f)] private float arcHeight = 1.35f;
        [Header("Laboratory controls")]
        [SerializeField] private bool showControls = true;
        private float elapsed;
        private bool paused;
        private AnimationState state;
        private AnimationClip activeClip;
        private float lastPoseTime = float.NaN;
        public float Elapsed => elapsed;
        public FlightPhase Phase { get; private set; }
        public int Leg { get; private set; }
        public float LastPoseTime => lastPoseTime;
        public float LegDuration => initialPerch + takeoffDuration + flightDuration + landingDuration + restingDuration;

        public static float QuantizedPoseTime(float time, float clipLength, bool loop)
        {
            float sample = Mathf.Floor(Mathf.Max(0f, time) * PoseFps + .00001f) / PoseFps;
            return loop ? Mathf.Repeat(sample, Mathf.Max(.125f, clipLength)) : Mathf.Min(sample, clipLength);
        }

        public static FlightSample Evaluate(float time, Vector3 a, Vector3 b, float perch, float takeoff, float flight, float landing, float rest, float height)
        {
            perch = Mathf.Max(.125f, perch); takeoff = Mathf.Max(.125f, takeoff);
            flight = Mathf.Max(.125f, flight); landing = Mathf.Max(.125f, landing); rest = Mathf.Max(1f, rest);
            float duration = perch + takeoff + flight + landing + rest;
            int leg = Mathf.FloorToInt(Mathf.Max(0f, time) / duration);
            float local = Mathf.Max(0f, time) - leg * duration;
            Vector3 from = leg % 2 == 0 ? a : b, to = leg % 2 == 0 ? b : a;
            Vector3 heading = to - from; heading.y = 0;
            Quaternion rotation = heading.sqrMagnitude > .0001f ? Quaternion.LookRotation(heading) : Quaternion.identity;
            var sample = new FlightSample { position = from, rotation = rotation, leg = leg, phase = FlightPhase.Perched, clipTime = local };
            if (local < perch) return sample;
            float airborne = local - perch, travel = takeoff + flight + landing;
            if (airborne >= travel)
            {
                float resting = airborne - travel;
                sample.position = to; sample.phase = FlightPhase.Resting; sample.clipTime = resting;
                float turn = Mathf.SmoothStep(0, 1, Mathf.Clamp01((resting - rest + 1f)));
                sample.rotation = Quaternion.Slerp(rotation, rotation * Quaternion.Euler(0, 180, 0), turn);
                return sample;
            }
            float u = Mathf.Clamp01(airborne / travel);
            float lift = Mathf.Sin(u * Mathf.PI);
            // Zero vertical velocity at either branch avoids snapping into or out of a landing.
            sample.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, u)) + Vector3.up * (lift * lift * Mathf.Max(0, height));
            if (airborne < takeoff) { sample.phase = FlightPhase.Takeoff; sample.clipTime = airborne; }
            else if (airborne < takeoff + flight) { sample.phase = FlightPhase.Flying; sample.clipTime = airborne - takeoff; }
            else { sample.phase = FlightPhase.Landing; sample.clipTime = airborne - takeoff - flight; }
            return sample;
        }

        private bool Ready()
        {
            return modelAnimation && perchClip && takeoffClip && flightClip && landingClip && perchA && perchB;
        }

        private void OnEnable()
        {
            elapsed = 0f; paused = false; state = null; activeClip = null; lastPoseTime = float.NaN;
            if (!Ready()) { Debug.LogError("Raven flight laboratory requires four clips, its animation and two perch anchors.", this); enabled = false; return; }
            modelAnimation.playAutomatically = false;
            modelAnimation.Stop();
            foreach (var clip in new[] { perchClip, takeoffClip, flightClip, landingClip }) modelAnimation.AddClip(clip, clip.name);
            ApplyTime(0f);
        }

        private void Update()
        {
            var keyboard = Application.isFocused ? Keyboard.current : null;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame) paused = !paused;
                if (keyboard.rKey.wasPressedThisFrame) elapsed = 0f;
            }
            if (!paused) elapsed += Time.deltaTime;
            ApplyTime(elapsed);
        }

        public void ApplyTime(float time)
        {
            if (!Ready()) return;
            elapsed = Mathf.Max(0, time);
            var sample = Evaluate(elapsed, perchA.position, perchB.position, initialPerch, takeoffDuration, flightDuration, landingDuration, restingDuration, arcHeight);
            transform.SetPositionAndRotation(sample.position, sample.rotation);
            Phase = sample.phase; Leg = sample.leg;
            AnimationClip clip = sample.phase == FlightPhase.Takeoff ? takeoffClip : sample.phase == FlightPhase.Flying ? flightClip : sample.phase == FlightPhase.Landing ? landingClip : perchClip;
            bool loop = clip == perchClip || clip == flightClip;
            if (!Application.isPlaying)
            {
                lastPoseTime = QuantizedPoseTime(sample.clipTime, clip.length, loop);
                clip.SampleAnimation(modelAnimation.gameObject, lastPoseTime);
                activeClip = clip;
                return;
            }
            if (activeClip != clip || state == null)
            {
                modelAnimation.Stop(); modelAnimation.AddClip(clip, clip.name); modelAnimation.Play(clip.name);
                state = modelAnimation[clip.name]; state.speed = 0f; state.wrapMode = WrapMode.ClampForever;
                activeClip = clip; lastPoseTime = float.NaN;
            }
            float poseTime = QuantizedPoseTime(sample.clipTime, clip.length, loop);
            if (poseTime == lastPoseTime) return;
            lastPoseTime = poseTime;
            state.enabled = true; state.weight = 1f; state.time = poseTime;
            // Holding only the sampled pose leaves route timing, camera and the game clock independent.
            modelAnimation.Sample();
        }

        private void OnDisable()
        {
            if (modelAnimation) modelAnimation.Stop();
            state = null; activeClip = null; lastPoseTime = float.NaN;
        }

        private void OnGUI()
        {
            if (!showControls) return;
            GUILayout.BeginArea(new Rect(14, 12, 400, 80), GUI.skin.box);
            GUILayout.Label("ВОРОН · ПЕРЕЛЁТ МЕЖДУ ДЕРЕВЬЯМИ");
            GUILayout.Label("Пробел — пауза · R — сначала");
            if (GUILayout.Button(paused ? "Продолжить" : "Пауза")) paused = !paused;
            GUILayout.EndArea();
        }
    }
}
