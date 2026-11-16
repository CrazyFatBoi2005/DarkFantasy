using System;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The motion-capture clips of the Watcher and what was measured from them. The editor builder
    /// (Dark Fantasy → Watcher → Build Clip Animation) writes this asset together with the Animator Controller, so the
    /// numbers here always describe the clips the controller plays. Nothing in it is typed by hand.
    /// </summary>
    public sealed class WatcherMotionSet : ScriptableObject
    {
        [Serializable]
        public struct MovingClip
        {
            [Tooltip("Slot name from the builder's list, for example WalkForward.")]
            public string Slot;
            public AnimationClip Clip;
            [Tooltip("Ground velocity the clip was recorded at, on this body, in metres per second: x to the right, y forward.")]
            public Vector2 Velocity;
            [Tooltip("Length of one loop in seconds.")]
            public float Length;
            [Tooltip("Point of the loop (0..1) at which the left foot lands. The blend tree starts every loop there.")]
            public float CycleOffset;
            [Tooltip("Mean turn of the chest away from straight ahead in this clip, in degrees, positive to the right.")]
            public float ChestYaw;
        }

        [Tooltip("Animator Controller generated from these clips.")]
        /// <summary>A clip that plays once: a turn in place, a jump, a landing. The fall loop is stored here too.</summary>
        [Serializable]
        public struct ActionClip
        {
            [Tooltip("Slot name from the builder's list, for example JumpStanding.")]
            public string Slot;
            public AnimationClip Clip;
            [Tooltip("Length in seconds.")]
            public float Length;
            [Tooltip("Point of the clip (0..1) at which the feet leave the ground.")]
            public float Takeoff;
            [Tooltip("Point of the clip (0..1) at which the feet are back on the ground.")]
            public float Landing;
            [Tooltip("Rise of the body that the clip has of its own over the clip (0..1), in metres. The clip skeleton is lowered by this much, because the CharacterController already carries the body.")]
            public AnimationCurve Lift;
            [Tooltip("Share of the turn that is done at each point of the clip (0..1). Only turn clips.")]
            public AnimationCurve TurnProgress;
            [Tooltip("Total turn of the clip in degrees, positive to the right. Only turn clips.")]
            public float TurnDegrees;
            /// <summary>Ground speed in metres per second of a clip that ends in a run (a landing into a run); zero for clips in place.</summary>
            public float Speed;
        }

        public RuntimeAnimatorController Controller;
        [Tooltip("Humanoid Avatar of the Watcher model.")]
        public Avatar Avatar;
        [Tooltip("Standing clip. Empty when no idle clip is in the project yet.")]
        public AnimationClip Idle;
        [Tooltip("True when the idle clip is a stand-in borrowed from another character.")]
        public bool IdleIsPlaceholder;
        [Tooltip("Looping movement clips of the blend tree.")]
        /// <summary>Loop length in seconds of the stand inside the movement blend, where it is the sample at zero speed. Zero: the blend has no stand.</summary>
        public float StandLength;
        public MovingClip[] Moving = Array.Empty<MovingClip>();
        [Tooltip("Clips that play once, and the fall loop.")]
        public ActionClip[] Actions = Array.Empty<ActionClip>();
        [Tooltip("Slots of the builder's list that have no clip yet.")]
        public string[] MissingSlots = Array.Empty<string>();

        public bool TryFindAction(string slot, out ActionClip found)
        {
            for (int i = 0; i < Actions.Length; i++)
            {
                if (Actions[i].Slot != slot || Actions[i].Clip == null) continue;
                found = Actions[i];
                return true;
            }
            found = default;
            return false;
        }

        public bool TryFind(AnimationClip clip, out MovingClip found)
        {
            for (int i = 0; i < Moving.Length; i++)
            {
                if (Moving[i].Clip != clip) continue;
                found = Moving[i];
                return true;
            }
            found = default;
            return false;
        }

        /// <summary>
        /// Smallest angle in degrees between a movement direction (body frame: x right, y forward) and the direction
        /// of any movement clip. A large angle means no clip was recorded for that direction.
        /// </summary>
        public float AngleToNearestClip(Vector2 localDirection)
        {
            float best = 180f;
            if (localDirection.sqrMagnitude < 1e-8f) return 0f;
            for (int i = 0; i < Moving.Length; i++)
            {
                if (Moving[i].Velocity.sqrMagnitude < 1e-4f) continue;
                float angle = Vector2.Angle(localDirection, Moving[i].Velocity);
                if (angle < best) best = angle;
            }
            return best;
        }

        /// <summary>
        /// True when clips exist on both sides of a movement direction, each within <paramref name="maximumSide"/>
        /// degrees. The blend tree can then mix them into that direction, for example forward and sideways into a
        /// diagonal.
        /// </summary>
        public bool Brackets(Vector2 localDirection, float maximumSide = 95f)
        {
            if (localDirection.sqrMagnitude < 1e-8f) return false;
            bool left = false, right = false;
            for (int i = 0; i < Moving.Length; i++)
            {
                if (Moving[i].Velocity.sqrMagnitude < 1e-4f) continue;
                float angle = Vector2.SignedAngle(localDirection, Moving[i].Velocity);
                if (Mathf.Abs(angle) > maximumSide) continue;
                if (angle >= 0f) left = true;
                if (angle <= 0f) right = true;
            }
            return left && right;
        }
    }
}
