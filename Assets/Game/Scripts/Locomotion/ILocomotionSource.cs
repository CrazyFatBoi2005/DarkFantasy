using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Optional speed references for blending authored locomotion on scripted sources.</summary>
    public interface ILocomotionSpeeds
    {
        float WalkSpeed { get; }
        float SprintSpeed { get; }
    }

    /// <summary>
    /// Everything the procedural rig is allowed to know about whatever is moving the character.
    ///
    /// Facing and YawRate live here rather than being read off the transform so the test bench and
    /// the real player controller stay interchangeable — the rig never learns which one it has.
    ///
    /// Every vector on this interface is in world space, in metres and seconds. That is not a
    /// convention, it is a requirement: the consumers project onto <c>Vector3.up</c> and dot
    /// against world <c>Facing</c>, so a source that reported its own local frame would compile,
    /// run, and lean the character sideways at ninety degrees of yaw with nothing logged.
    /// </summary>
    public interface ILocomotionSource
    {
        /// <summary>Full velocity of the character in world space, m/s, vertical component included.</summary>
        Vector3 WorldVelocity { get; }

        /// <summary>
        /// Time derivative of <see cref="WorldVelocity"/>, in world space, m/s². Smoothing is the
        /// source's business; the frame and the content are not.
        ///
        /// World space, because every consumer treats it as such: the hips project it on the
        /// world horizontal plane and dot the result with <see cref="Facing"/>, the spring chain
        /// dots it against bone axes converted to world. A locally-framed vector is a silent bug —
        /// it type-checks and it leans the character in the wrong direction as it turns.
        ///
        /// Gravity and every other vertical component are included, i.e. this is the derivative of
        /// the whole velocity, not of the input-driven horizontal part. That is what makes the
        /// arms throw up at take-off and settle on landing with no jump-specific code anywhere in
        /// the rig. A source that reports only horizontal acceleration loses that behaviour
        /// entirely and reports no error while doing it.
        ///
        /// While in free fall this therefore reads near-zero on the vertical axis once the fall is
        /// steady — the step changes at take-off and touchdown are the signal, not the constant.
        /// </summary>
        Vector3 Acceleration { get; }

        /// <summary>Signed component of <see cref="WorldVelocity"/> along world up, m/s. Negative
        /// while falling — the opposite sign to <see cref="LandingImpact"/>.</summary>
        float VerticalSpeed { get; }

        bool IsGrounded { get; }

        /// <summary>Unit normal of the ground under the character, world space. <c>Vector3.up</c>
        /// when there is nothing better to report.</summary>
        Vector3 GroundNormal { get; }

        /// <summary>
        /// The point the character is standing on — the bottom of whatever collider actually decides
        /// that, in world space. Every foot target, every ground probe and the pelvis height are
        /// measured from here, so a source that reports the wrong plane moves the entire character
        /// without moving its collider.
        ///
        /// It is on the interface because the mover is the only thing that knows it. The rig can
        /// only guess, and the guess it used to make — <c>animator.transform.position</c> minus
        /// <see cref="RigMetrics.RootToSole"/> — is the model's own sole plane <em>as parked</em>:
        /// correct only if somebody placed the model child at exactly the right local height, which
        /// nothing checks and no test can see. On this rig the pivot is at the waist, 0.9264 m above
        /// the soles, so the plan's own bench recipe (child at local zero) had the two frames a full
        /// <see cref="RigMetrics.RootToSole"/> apart. Ask the mover and the two frames cannot drift:
        /// RootToSole goes back to being a placement value for dropping the mesh onto the capsule,
        /// which is all it ever was.
        ///
        /// Reported even while airborne, where it is simply the capsule's bottom in the air — that
        /// is what the rig follows up there.
        /// </summary>
        Vector3 GroundPoint { get; }

        /// <summary>
        /// Downward speed at the last touchdown, positive, latched until consumed. Zero means no
        /// landing is pending.
        ///
        /// The latch is a single-delivery event, so it has a protocol and both halves of it are
        /// binding:
        ///
        /// <list type="number">
        /// <item>Read before you acknowledge. A consumer must read this value and feed it into its
        /// pose on the same frame it calls <see cref="ConsumeLandingImpact"/>. Acknowledging on a
        /// frame where the value was not read destroys the event — and destroys it silently,
        /// because a landing that never reaches the squat throws no exception and no test can see
        /// it. This bites hardest when the consumer holds its pose on a slower clock: reading
        /// inside the "did the pose tick" branch while acknowledging outside it drops roughly
        /// every landing that misses a tick, and reads afterwards as a squat that needs tuning
        /// rather than as a dropped event. Read and acknowledge together, inside the same
        /// branch.</item>
        /// <item>Exactly one owner acknowledges. Whoever calls <see cref="ConsumeLandingImpact"/>
        /// owns the event for the whole frame; the first caller clears the latch for everybody.
        /// Any other interested system — camera shake, footstep audio, damage — must either read
        /// <see cref="LandingImpact"/> without ever consuming it, and be ordered before the owner,
        /// or take the landing from that owner rather than from the source. The rig is the owner
        /// by default.</item>
        /// </list>
        /// </summary>
        float LandingImpact { get; }

        /// <summary>
        /// Clears the latch, and only that: it does not return the value, so a consumer that has
        /// not already read <see cref="LandingImpact"/> this frame has simply thrown the landing
        /// away. See the protocol on <see cref="LandingImpact"/>.
        ///
        /// On the interface, not on the implementation: the rig must be able to acknowledge a
        /// landing without knowing who produced it, or the squat accumulates every frame forever
        /// the first time the bench is swapped out.
        ///
        /// Idempotent — calling it with no landing pending is a no-op.
        /// </summary>
        void ConsumeLandingImpact();

        /// <summary>Unit forward of the character in world space, on the horizontal plane. The
        /// reference direction every other world vector on this interface is read against.</summary>
        Vector3 Facing { get; }

        /// <summary>Yaw change in radians per second. Feeds the stride accumulator so turning on
        /// the spot still steps.</summary>
        float YawRate { get; }

        /// <summary>0 is a correct human walk, 1 is a dead thing. See design/12.</summary>
        float Wrongness { get; }

        /// <summary>Vertical speed a jump launches at, positive. Normalises the airborne tuck so
        /// the same jump reads the same at any jump height.</summary>
        float TakeoffSpeed { get; }

        /// <summary>Reference fall speed for full airborne reach, NEGATIVE. Actual descent may be
        /// faster; the pose saturates independently of movement. See AirPose.</summary>
        float TerminalSpeed { get; }
    }
}
