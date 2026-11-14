using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Per-frame recorder for the bench. Attached at runtime by the editor's self-verification
    /// pass; samples the skeleton every frame so instants between editor round-trips are not
    /// lost. Static storage on purpose — the editor reads it back after leaving play mode is not
    /// possible, so it reads during play; fast play mode does not reset statics, and Begin()
    /// clears them explicitly for the same reason.
    /// </summary>
    public class BenchProbe : MonoBehaviour
    {
        public struct Sample
        {
            public float Time;
            public string Phase;
            public Vector3 Body;      // capsule ground point frame: transform.position
            public Vector3 Hips;
            public Vector3 LeftFoot;
            public Vector3 RightFoot;
            public Vector3 Facing;
            public bool Grounded;
            public float VerticalSpeed;
        }

        public static readonly List<Sample> Samples = new List<Sample>(4096);
        public static string Phase = "idle";

        private Animator animator;
        private CharacterController controller;
        private DebugMover mover;
        private Transform hips, leftFoot, rightFoot;

        public static void Begin()
        {
            Samples.Clear();
            Phase = "idle";
        }

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            controller = GetComponent<CharacterController>();
            mover = GetComponent<DebugMover>();
            if (animator != null)
            {
                hips = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Hips);
                leftFoot = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot);
                rightFoot = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot);
            }
        }

        private void LateUpdate()
        {
            if (hips == null || Samples.Count >= 4000)
            {
                return;
            }

            Samples.Add(new Sample
            {
                Time = Time.time,
                Phase = Phase,
                Body = transform.position,
                Hips = hips.position,
                LeftFoot = leftFoot.position,
                RightFoot = rightFoot.position,
                Facing = transform.forward,
                Grounded = controller != null && controller.isGrounded,
                VerticalSpeed = mover != null ? mover.VerticalSpeed : 0f,
            });
        }
    }
}
