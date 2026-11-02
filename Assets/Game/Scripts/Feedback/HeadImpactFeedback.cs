using AsciiRenderer;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Feedback
{
    /// <summary>Local sensory feedback from an accepted head knockdown, never a damage authority.</summary>
    [DisallowMultipleComponent]
    public sealed class HeadImpactFeedback : MonoBehaviour
    {
        [Min(.1f)] [SerializeField] private float visualSeconds = 2.1f;
        [Min(.1f)] [SerializeField] private float ringingSeconds = 2.6f;
        [Range(0f, .2f)] [SerializeField] private float ringingVolume = .075f;
        private Camera view;
        private NetPlayer net;
        private AsciiRuntimeController ascii;
        private AudioSource ringing;
        private AudioClip ringingClip;
        private float startedAt = -100f;
        private bool active;
        private bool pausedAudio;
        public float VisualIntensity { get; private set; }
        public bool IsPlaying => active;

        public static bool IsLocalView(GameObject player, out Camera camera)
        {
            camera = null;
            if (player == null || !player.activeInHierarchy) return false;
            NetPlayer ownership = player.GetComponent<NetPlayer>();
            if (ownership != null && ownership.IsSpawned && !ownership.IsOwner) return false;
            // Allocate only on accepted impact, never during an effect frame or rendering.
            foreach (Camera candidate in player.GetComponentsInChildren<Camera>(true))
            {
                if (!candidate.isActiveAndEnabled || candidate.targetTexture != null
                    || candidate.cameraType != CameraType.Game) continue;
                camera = candidate;
                return true;
            }
            return false;
        }

        public static bool PlayForLocalPlayer(GameObject player)
        {
            if (!IsLocalView(player, out Camera camera)) return false;
            var effect = player.GetComponent<HeadImpactFeedback>();
            if (effect == null) effect = player.AddComponent<HeadImpactFeedback>();
            effect.Begin(camera);
            return true;
        }

        public static float Envelope(float elapsed, float duration)
        {
            if (elapsed < 0f || duration <= 0f || elapsed >= duration) return 0f;
            float remaining = 1f - elapsed / duration;
            return remaining * remaining;
        }

        private void Begin(Camera camera)
        {
            if (!enabled) enabled = true;
            if (view != null && view != camera && ascii != null) ascii.ClearHeadImpact(view);
            view = camera;
            net = GetComponent<NetPlayer>();
            if (ascii == null) ascii = FindFirstObjectByType<AsciiRuntimeController>();
            startedAt = Time.time;
            active = true;
            pausedAudio = false;
            VisualIntensity = 1f;
            if (ascii != null) ascii.SetHeadImpact(view, 1f, 0f);
            EnsureRinging();
            ringing.Stop();
            ringing.volume = ringingVolume;
            ringing.Play();
        }

        private void EnsureRinging()
        {
            if (ringing != null) return;
            // One quiet mono clip per local receiver. A short fade-in avoids a click; the
            // source envelope controls the decay and still obeys AudioListener mute/pause.
            const int sampleRate = 22050;
            float[] samples = new float[sampleRate];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float gate = Mathf.Min(1f, t / .015f, (1f - t) / .015f);
                samples[i] = gate * (.55f * Mathf.Sin(2f * Mathf.PI * 2900f * t)
                    + .20f * Mathf.Sin(2f * Mathf.PI * 3470f * t));
            }
            ringingClip = AudioClip.Create("Head impact ringing", samples.Length, 1, sampleRate, false);
            ringingClip.hideFlags = HideFlags.DontSave;
            ringingClip.SetData(samples, 0);
            ringing = gameObject.AddComponent<AudioSource>();
            ringing.playOnAwake = false;
            ringing.loop = true;
            ringing.spatialBlend = 0f;
            ringing.priority = 96;
            ringing.clip = ringingClip;
            ringing.ignoreListenerPause = false;
            ringing.ignoreListenerVolume = false;
        }

        private void Update()
        {
            if (!active) return;
            if (view == null || !view.isActiveAndEnabled
                || (net != null && net.IsSpawned && !net.IsOwner))
            {
                Clear();
                return;
            }
            float elapsed = Time.time - startedAt;
            VisualIntensity = Envelope(elapsed, visualSeconds);
            if (ascii != null) ascii.SetHeadImpact(view, VisualIntensity, elapsed);
            if (ringing != null)
            {
                ringing.volume = ringingVolume * Envelope(elapsed, ringingSeconds);
                bool pause = Time.timeScale <= 0f;
                if (pause && !pausedAudio) ringing.Pause();
                else if (!pause && pausedAudio) ringing.UnPause();
                pausedAudio = pause;
            }
            if (elapsed >= Mathf.Max(visualSeconds, ringingSeconds)) Clear();
        }

        private void Clear()
        {
            active = false;
            VisualIntensity = 0f;
            pausedAudio = false;
            if (ascii != null && view != null) ascii.ClearHeadImpact(view);
            if (ringing != null) { ringing.Stop(); ringing.volume = 0f; }
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            Clear();
            if (ringing != null)
            {
                if (Application.isPlaying) Destroy(ringing); else DestroyImmediate(ringing);
            }
            if (ringingClip != null)
            {
                if (Application.isPlaying) Destroy(ringingClip); else DestroyImmediate(ringingClip);
            }
        }
    }
}
