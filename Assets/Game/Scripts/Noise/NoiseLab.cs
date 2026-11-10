using System;
using System.Collections;
using UnityEngine;

namespace DarkFantasy.Noise
{
    [RequireComponent(typeof(NoiseChannel))]
    public sealed class NoiseLab : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] bool synthetic = true;
        [SerializeField, Range(0, 1)] float syntheticLevel;
        [SerializeField] string device = "";
        [SerializeField] float floor = .005f;
        [SerializeField] float ceiling = .15f;
        [SerializeField, Min(1)] float calibrationSeconds = 3;
        [Header("Gate — playtest hypotheses")]
        [SerializeField, Range(.01f, 1)] float threshold = .6f;
        [SerializeField, Range(0, .5f)] float hysteresis = .1f;
        [SerializeField, Min(.001f)] float smoothing = .08f;
        [SerializeField, Min(0)] float duration = .25f;
        public event Action<NoiseEvent> NoiseRaised;
        public float Level => gate.Level;
        public bool IsCalibrating => calibrating;
        public float Floor => floor;
        public int EventCount => events;
        readonly NoiseGate gate = new NoiseGate();
        readonly NoiseCalibration calibration = new NoiseCalibration();
        float[] samples;
        const int WindowFrames = 320;
        AudioClip clip;
        string activeDevice;
        string status = "Synthetic input";
        int events, readPosition;
        float lastProgress, calibrationElapsed;
        bool calibrating, requesting;
        Coroutine permission;

        public void SetSynthetic(float value)
        {
            if (!synthetic || clip != null || requesting) StopCapture();
            synthetic = true;
            syntheticLevel = Mathf.Clamp01(value);
            status = "Synthetic input";
        }

        public void StopCapture()
        {
            if (permission != null) StopCoroutine(permission);
            permission = null; requesting = false;
            if (clip != null) { Microphone.End(activeDevice); Destroy(clip); }
            clip = null;
            calibrating = false;
            gate.Reset();
            readPosition = 0;
        }

        public void StartCapture()
        {
            StopCapture(); synthetic = false;
            permission = StartCoroutine(RequestAndStart());
        }

        IEnumerator RequestAndStart()
        {
            requesting = true;
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
                yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            requesting = false;
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            { status = "Permission denied — synthetic input is available"; yield break; }
            if (Microphone.devices.Length == 0) { status = "No microphone — synthetic input is available"; yield break; }
            activeDevice = string.IsNullOrEmpty(device) ? Microphone.devices[0] : device;
            if (Array.IndexOf(Microphone.devices, activeDevice) < 0) { status = "Selected device disconnected"; yield break; }
            if (Microphone.IsRecording(activeDevice)) { status = "Device already captured by another Unity component"; yield break; }
            try
            {
                clip = Microphone.Start(activeDevice, true, 2, 16000);
                if (clip != null) samples = new float[WindowFrames * clip.channels];
                lastProgress = Time.unscaledTime;
                status = clip == null ? "Capture failed" : "Starting microphone";
            }
            catch (Exception e) { status = e.Message; StopCapture(); }
        }

        public void BeginCalibration()
        {
            if (!synthetic && clip == null) { status = "Start microphone before calibration"; return; }
            calibration.Clear(); calibrationElapsed = 0; calibrating = true; gate.Reset();
            status = "Calibration: remain quiet";
        }

        void OnDisable() => StopCapture();
        void Update()
        {
            if (synthetic) { ProcessRms(syntheticLevel, Time.unscaledDeltaTime); return; }
            if (clip == null) return;
            if (Array.IndexOf(Microphone.devices, activeDevice) < 0 || !Microphone.IsRecording(activeDevice))
            { StopCapture(); status = "Microphone disconnected — choose device and restart"; return; }
            int position = Microphone.GetPosition(activeDevice);
            // Drop stale data after a long frame; never interpret overwritten samples as current noise.
            if (Time.unscaledTime - lastProgress >= (float)clip.samples / clip.frequency)
            { readPosition = position; lastProgress = Time.unscaledTime; gate.Reset(); calibrating = false; status = "Capture stalled; calibration cancelled"; return; }
            int available = (position - readPosition + clip.samples) % clip.samples;
            while (available >= WindowFrames)
            {
                if (!clip.GetData(samples, readPosition)) { StopCapture(); status = "Microphone read failed"; return; }
                double sum = 0;
                foreach (float sample in samples) sum += sample * sample;
                ProcessRms((float)Math.Sqrt(sum / samples.Length), (float)WindowFrames / clip.frequency);
                readPosition = (readPosition + WindowFrames) % clip.samples;
                available -= WindowFrames;
                lastProgress = Time.unscaledTime;
            }
        }

        public void ProcessRms(float rms, float dt)
        {
            if (dt <= 0 || float.IsNaN(rms) || float.IsInfinity(rms)) return;
            if (calibrating)
            {
                calibration.Add(rms); calibrationElapsed += dt;
                if (calibrationElapsed >= calibrationSeconds)
                {
                    calibrating = false;
                    if (calibration.TryFinish(out var measured))
                    { floor = measured; ceiling = Mathf.Max(ceiling, floor + .05f); status = $"Calibrated floor {floor:F4}"; }
                    else status = "Insufficient calibration samples; retry";
                    gate.Reset();
                }
                return;
            }
            if (gate.Step(NoiseGate.Normalize(rms, floor, ceiling), dt, smoothing, threshold, hysteresis, duration))
            {
                events++;
                var noise = new NoiseEvent(name, transform.position, Time.unscaledTimeAsDouble, Level, NoiseKind.Microphone);
                GetComponent<NoiseChannel>().Submit(noise);
                NoiseRaised?.Invoke(noise);
            }
        }

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(20, 30, 400, 400), GUI.skin.box);
            GUILayout.Label("Noise laboratory — " + status);
            GUILayout.Label($"Level {Level:F2} / limit {threshold:F2} | events {events}");
            var bar = GUILayoutUtility.GetRect(360, 20);
            GUI.Box(bar, "");
            GUI.Box(new Rect(bar.x, bar.y, bar.width * Level, bar.height), "");
            GUI.DrawTexture(new Rect(bar.x + bar.width * threshold, bar.y, 2, bar.height), Texture2D.whiteTexture);
            GUILayout.Label($"Synthetic RMS {syntheticLevel:F3}; floor {floor:F3}, ceiling {ceiling:F3}");
            syntheticLevel = GUILayout.HorizontalSlider(syntheticLevel, 0, 1);
            if (GUILayout.Button("Synthetic input")) SetSynthetic(syntheticLevel);
            GUI.enabled = !requesting;
            if (GUILayout.Button("Start microphone / request permission")) StartCapture();
            GUI.enabled = true;
            foreach (var candidate in Microphone.devices)
                if (GUILayout.Button((device == candidate ? "✓ " : "") + candidate)) { StopCapture(); device = candidate; status = "Device selected; press Start"; }
            if (GUILayout.Button("Calibrate background (3 seconds quiet)")) BeginCalibration();
            if (GUILayout.Button("Stop microphone")) { StopCapture(); status = "Stopped"; }
            GUILayout.EndArea();
        }
    }
}
