using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Castle
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CarpetDustSurface : MonoBehaviour
    {
        [Header("Surface")]
        [SerializeField, Tooltip("Single bounded, world-space emitter reused for all visible walkers.")] private ParticleSystem dust;
        [SerializeField, Min(.1f)] private float stepDistance = .7f;
        [SerializeField, Min(1f)] private float visibleDistance = 24f;
        [SerializeField, Range(1, 12)] private int walkParticles = 3;
        [SerializeField, Range(1, 16)] private int runParticles = 6;
        private BoxCollider surface;
        private PlayerBodyMover[] walkers = System.Array.Empty<PlayerBodyMover>();
        private readonly Dictionary<PlayerBodyMover, Track> tracks = new();
        private readonly List<PlayerBodyMover> stale = new();
        private float nextScan;
        private struct Track { public Vector3 position; public float distance; }
        public bool IsConfigured => dust && surface;
        public int TrackedWalkers => walkers.Length;
        public int EmissionBursts { get; private set; }

        private void Awake()
        {
            surface = GetComponent<BoxCollider>();
            if (dust) { var main=dust.main;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate; }
        }
        public void Configure(ParticleSystem emitter) => dust = emitter;
        public static bool CanEmit(bool grounded, float speed, float distance, float stride) =>
            grounded && speed > .15f && stride > 0 && distance >= stride;

        private void LateUpdate()
        {
            if (!dust || !surface) return;
            if (Time.unscaledTime >= nextScan)
            {
                walkers = FindObjectsByType<PlayerBodyMover>(FindObjectsSortMode.None);
                nextScan = Time.unscaledTime + 1f;
                stale.Clear();
                foreach (var pair in tracks) if (!pair.Key || !pair.Key.gameObject.activeInHierarchy) stale.Add(pair.Key);
                foreach (var key in stale) tracks.Remove(key);
            }
            var eye = Camera.main;
            foreach (var walker in walkers)
            {
                if (!walker || !walker.gameObject.activeInHierarchy) continue;
                ILocomotionSource movement = walker.isActiveAndEnabled ? walker : walker.GetComponent<DarkFantasy.Net.RemoteLocomotionSource>();
                if (movement == null) continue;
                var id = walker;
                Vector3 point = movement.GroundPoint;
                Vector3 local = transform.InverseTransformPoint(point) - surface.center;
                Vector3 size = surface.size * .5f;
                bool inside = Mathf.Abs(local.x) < size.x && Mathf.Abs(local.z) < size.z && Mathf.Abs(local.y)*Mathf.Abs(transform.lossyScale.y) < .2f;
                if (!tracks.TryGetValue(id, out var track)) { tracks[id] = new Track { position = point }; continue; }
                float travelled = Vector3.ProjectOnPlane(point - track.position, Vector3.up).magnitude;
                track.position = point;
                if (!inside || !movement.IsGrounded || travelled > 2f) { track.distance = 0; tracks[id] = track; continue; }
                track.distance += travelled;
                float speed = Vector3.ProjectOnPlane(movement.WorldVelocity, Vector3.up).magnitude;
                if (CanEmit(true, speed, track.distance, stepDistance))
                {
                    track.distance %= stepDistance;
                    if (!eye || (eye.transform.position - point).sqrMagnitude <= visibleDistance * visibleDistance)
                    {
                        var emit = new ParticleSystem.EmitParams { position = point + Vector3.up * .04f, velocity = new Vector3(Random.Range(-.1f,.1f),.15f,Random.Range(-.1f,.1f)) };
                        if (!dust.isPlaying) dust.Play(false);
                        dust.Emit(emit, speed > 3.5f ? runParticles : walkParticles);
                        EmissionBursts++;
                    }
                }
                tracks[id] = track;
            }
        }
    }
}
