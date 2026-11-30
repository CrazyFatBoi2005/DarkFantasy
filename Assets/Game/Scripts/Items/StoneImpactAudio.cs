using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>World-space contact sound emitted by the physical stone, independent of damage.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource), typeof(Rigidbody), typeof(HeldItem))]
    public sealed class StoneImpactAudio : MonoBehaviour
    {
        [SerializeField, Min(.01f)] private float minimumImpactSpeed = .55f;
        [SerializeField, Min(.01f)] private float fullVolumeSpeed = 10f;
        [SerializeField, Range(0f, 1f)] private float maximumVolume = .65f;
        [SerializeField, Min(.01f)] private float contactCooldown = .075f;
        private static AudioClip sharedClack;
        private static bool generatedClack;
        private Rigidbody body;
        private Vector3 incomingVelocity;
        private HeldItem item;
        private AudioSource source;
        private float nextContactAt = float.NegativeInfinity;
        public static event System.Action<StoneImpactAudio, float> WorldImpact;
        public float LastImpactSpeed { get; private set; }
        public int PlayedImpactCount { get; private set; }

        public void ConfigureSource()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2.5f;
            source.maxDistance = 24f;
            source.clip = GetClack();
            source.dopplerLevel = .2f;
            source.ignoreListenerVolume = false;
            source.ignoreListenerPause = false;
            DarkFantasy.Audio.GameAudioSettings.RouteSfx(source);
        }

        private void OnEnable()
        {
            ConfigureSource();
            item = GetComponent<HeldItem>();
            body = GetComponent<Rigidbody>();
            incomingVelocity = body != null ? body.linearVelocity : Vector3.zero;
            item.PickedUp += ResetContact;
            item.Launched += OnLaunch;
            nextContactAt = float.NegativeInfinity;
        }

        private void OnDisable()
        {
            if (item != null) { item.PickedUp -= ResetContact; item.Launched -= OnLaunch; }
            ResetContact();
        }

        private void OnLaunch(ThrowLaunch launch, Transform owner)
        {
            ResetContact();
            incomingVelocity = launch.Velocity;
        }

        private void FixedUpdate()
        {
            if (body != null && !body.isKinematic) incomingVelocity = body.linearVelocity;
        }

        private void ResetContact()
        {
            if (source != null) source.Stop();
            nextContactAt = float.NegativeInfinity;
            LastImpactSpeed = 0f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            float strongest = 0f;
            Vector3 relative = collision.relativeVelocity;
            Vector3 cachedRelative = incomingVelocity - (collision.rigidbody != null
                ? collision.rigidbody.linearVelocity : Vector3.zero);
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 normal = collision.GetContact(i).normal;
                strongest = Mathf.Max(strongest, Mathf.Max(NormalImpactSpeed(relative, normal),
                    NormalImpactSpeed(cachedRelative, normal)));
            }
            // A head collider can be disabled by knockdown earlier in this same callback batch.
            if (collision.contactCount == 0) strongest = Mathf.Max(relative.magnitude, cachedRelative.magnitude);
            PlayImpact(strongest, Time.time);
        }

        public static float NormalImpactSpeed(Vector3 relativeVelocity, Vector3 normal)
        {
            if (normal.sqrMagnitude < .000001f) return 0f;
            float speed = Mathf.Abs(Vector3.Dot(relativeVelocity, normal.normalized));
            return float.IsNaN(speed) || float.IsInfinity(speed) ? 0f : speed;
        }

        /// <summary>Collision seam: qualification and playback are the same for drops and throws.</summary>
        public bool PlayImpact(float normalSpeed, float gameplayTime)
        {
            if (!isActiveAndEnabled || item == null || item.IsHeld || source == null
                || float.IsNaN(normalSpeed) || float.IsInfinity(normalSpeed)
                || normalSpeed < minimumImpactSpeed || gameplayTime < nextContactAt) return false;
            float intensity = Mathf.Clamp01((normalSpeed - minimumImpactSpeed)
                / Mathf.Max(.01f, fullVolumeSpeed - minimumImpactSpeed));
            source.pitch = Mathf.Lerp(.90f, 1.08f, intensity);
            source.PlayOneShot(GetClack(), maximumVolume * Mathf.Lerp(.12f, 1f, Mathf.Sqrt(intensity)));
            nextContactAt = gameplayTime + contactCooldown;
            LastImpactSpeed = normalSpeed;
            PlayedImpactCount++;
            WorldImpact?.Invoke(this, intensity);
            return true;
        }

        private static AudioClip GetClack()
        {
            if (sharedClack != null) return sharedClack;
            sharedClack = Resources.Load<AudioClip>("Audio/StoneImpact");
            if (sharedClack != null) { generatedClack = false; return sharedClack; }
            generatedClack = true;
            const int rate = 24000;
            var samples = new float[rate * 14 / 100];
            uint seed = 724319u;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777215f) * 2f - 1f;
                float attack = Mathf.Min(1f, t / .0006f);
                float dry = noise * Mathf.Exp(-t * 125f);
                float ring = Mathf.Sin(2f * Mathf.PI * 1780f * t) * Mathf.Exp(-t * 58f)
                    + .45f * Mathf.Sin(2f * Mathf.PI * 3140f * t) * Mathf.Exp(-t * 85f);
                float low = Mathf.Sin(2f * Mathf.PI * 310f * t) * Mathf.Exp(-t * 75f);
                samples[i] = attack * (.47f * dry + .24f * ring + .13f * low)
                    * Mathf.Clamp01((.14f - t) / .008f);
            }
            sharedClack = AudioClip.Create("Stone contact clack", samples.Length, 1, rate, false);
            sharedClack.hideFlags = HideFlags.DontSave;
            sharedClack.SetData(samples, 0);
            return sharedClack;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedClip()
        {
            if (generatedClack && sharedClack != null) DestroyImmediate(sharedClack);
            sharedClack = null;
            generatedClack = false;
            WorldImpact = null;
        }
    }
}
