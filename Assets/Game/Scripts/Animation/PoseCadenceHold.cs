using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Cadence
{
    /// <summary>
    /// The one project-wide rate of character poses. Accepted 14 November 2026
    /// (docs/game-design/character-animation-cadence.md): every character animation shows 8 poses per second and
    /// holds each pose between them. The game loop, the camera, input and physics keep their own rate.
    /// </summary>
    public static class CharacterPoseCadence
    {
        public const int Fps = 8;
    }

    /// <summary>
    /// Shows a character's pose at <see cref="CharacterPoseCadence.Fps"/> whatever builds that pose: clips,
    /// UHPA, the procedural rig or a plain Animator. It runs after every other layer has written the pose of this
    /// frame. On a pose tick it remembers that pose; between ticks it puts the remembered pose on the bones for
    /// rendering only. After rendering the fresh pose goes back, so the systems that read the bones next frame
    /// (foot planting, the head camera, additive layers) see an unbroken pose and never the held one.
    ///
    /// Only bone local rotations and positions are held. The character root moves at the game rate, so the body
    /// travels smoothly while its pose steps. Bones driven by physics (a non-kinematic Rigidbody, the ragdoll) are
    /// left alone.
    /// </summary>
    [DefaultExecutionOrder(31000), DisallowMultipleComponent]
    public sealed class PoseCadenceHold : MonoBehaviour
    {
        [Tooltip("Bones to hold. Empty: every bone of every skinned mesh under this object.")]
        [SerializeField] private Transform[] bones = new Transform[0];

        private static readonly List<PoseCadenceHold> Shown = new List<PoseCadenceHold>();
        private static bool hooked;

        private readonly PoseClock clock = new PoseClock(CharacterPoseCadence.Fps);
        private Transform[] held;
        private Rigidbody[] bodies;
        private PlayerRagdoll ragdoll;
        private Vector3[] heldPosition, freshPosition;
        private Quaternion[] heldRotation, freshRotation;
        private bool primed, showing;

        /// <summary>True on frames where the visible pose is a held one, not the fresh one.</summary>
        public bool Showing => showing;
        public int BoneCount => held?.Length ?? 0;

        private void OnEnable()
        {
            ragdoll = GetComponentInParent<PlayerRagdoll>();
            Collect();
            primed = false;
            Hook();
        }

        private void OnDisable()
        {
            Restore();
        }

        /// <summary>Re-reads the bone list, for example after a wardrobe swapped a skinned mesh.</summary>
        public void Collect()
        {
            Restore();
            var set = new List<Transform>();
            var seen = new HashSet<Transform>();
            void Add(Transform t)
            {
                if (t != null && t != transform && seen.Add(t)) set.Add(t);
            }
            if (bones != null && bones.Length > 0)
                foreach (var b in bones) Add(b);
            else
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    foreach (var b in smr.bones) Add(b);
            held = set.ToArray();
            int n = held.Length;
            bodies = new Rigidbody[n];
            for (int i = 0; i < n; i++) bodies[i] = held[i].GetComponent<Rigidbody>();
            heldPosition = new Vector3[n];
            freshPosition = new Vector3[n];
            heldRotation = new Quaternion[n];
            freshRotation = new Quaternion[n];
            primed = false;
        }

        private void LateUpdate()
        {
            if (held == null) return;
            Restore();
            // Player ragdoll drives a separate physics skeleton, so the visible bones have no Rigidbody to detect.
            if (ragdoll && ragdoll.FallActive && !ragdoll.Rising)
            {
                primed = false;
                return;
            }
            bool tick = clock.Tick(Time.time) || !primed;
            for (int i = 0; i < held.Length; i++)
            {
                var b = held[i];
                if (b == null) continue;
                b.GetLocalPositionAndRotation(out freshPosition[i], out freshRotation[i]);
                if (tick || PhysicsDriven(i))
                {
                    heldPosition[i] = freshPosition[i];
                    heldRotation[i] = freshRotation[i];
                }
            }
            primed = true;
            if (tick) return;
            for (int i = 0; i < held.Length; i++)
                if (held[i] != null && !PhysicsDriven(i))
                    held[i].SetLocalPositionAndRotation(heldPosition[i], heldRotation[i]);
            showing = true;
            Shown.Add(this);
        }

        private bool PhysicsDriven(int i)
        {
            var body = bodies[i];
            return body != null && !body.isKinematic;
        }

        /// <summary>Puts the fresh pose of this frame back on the bones. Safe to call more than once.</summary>
        public void Restore()
        {
            if (!showing) return;
            showing = false;
            for (int i = 0; i < held.Length; i++)
                if (held[i] != null && !PhysicsDriven(i))
                    held[i].SetLocalPositionAndRotation(freshPosition[i], freshRotation[i]);
        }

        private static void Hook()
        {
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.endContextRendering += (_, _) => RestoreAll();
        }

        /// <summary>
        /// Restores every held pose. Called after rendering, and again at the start of the next frame for frames
        /// that render nothing (batch mode, a minimised window).
        /// </summary>
        public static void RestoreAll()
        {
            for (int i = 0; i < Shown.Count; i++)
                if (Shown[i] != null) Shown[i].Restore();
            Shown.Clear();
        }
    }
}
