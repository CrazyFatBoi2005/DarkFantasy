using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Everything the procedural rig is allowed to know about whatever is moving the character.
    ///
    /// Facing and YawRate live here rather than being read off the transform so the test bench and
    /// the real player controller stay interchangeable — the rig never learns which one it has.
    /// </summary>
    public interface ILocomotionSource
    {
        Vector3 WorldVelocity { get; }
        Vector3 Acceleration { get; }
        float VerticalSpeed { get; }
        bool IsGrounded { get; }
        Vector3 GroundNormal { get; }

        /// <summary>Downward speed at the last touchdown, positive, latched until consumed.</summary>
        float LandingImpact { get; }

        /// <summary>
        /// Clears the latch. On the interface, not on the implementation: the rig must be able to
        /// acknowledge a landing without knowing who produced it, or the squat accumulates every
        /// frame forever the first time the bench is swapped out.
        /// </summary>
        void ConsumeLandingImpact();

        Vector3 Facing { get; }

        /// <summary>Yaw change in radians per second. Feeds the stride accumulator so turning on
        /// the spot still steps.</summary>
        float YawRate { get; }

        /// <summary>0 is a correct human walk, 1 is a dead thing. See design/12.</summary>
        float Wrongness { get; }
    }
}
