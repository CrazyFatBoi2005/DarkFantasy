using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Per-frame recorder for the first-person eye, the camera-side sibling of
    /// <see cref="BenchProbe"/>: attached at runtime by the editor's self-verification pass,
    /// static storage for the same fast-play-mode reasons, <see cref="Begin"/> clears it.
    ///
    /// Runs at execution order 200 — after <see cref="ZombieHeadCamera"/> (100) has placed the
    /// eye, so a sample is what the player actually saw that frame, not the pre-camera state.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CameraProbe : MonoBehaviour
    {
        public struct Sample
        {
            public float Time;
            public Vector3 Eye;
            public Quaternion EyeRotation;
            public Vector3 Body;
            public float BodyYaw;
        }

        public static readonly List<Sample> Samples = new List<Sample>(4096);

        private Transform body;

        public static void Begin()
        {
            Samples.Clear();
        }

        private void Awake()
        {
            var mover = GetComponentInParent<PlayerZombieMover>();
            body = mover != null ? mover.transform : transform.root;
        }

        private void LateUpdate()
        {
            if (Samples.Count >= 4000)
            {
                return;
            }

            Samples.Add(new Sample
            {
                Time = Time.time,
                Eye = transform.position,
                EyeRotation = transform.rotation,
                Body = body.position,
                BodyYaw = body.eulerAngles.y,
            });
        }
    }
}
