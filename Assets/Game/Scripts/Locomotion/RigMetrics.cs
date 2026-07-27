using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Every length the locomotion system is allowed to reason about, measured off the actual
    /// rig instead of typed in. Tunables are factors of these, so swapping the model or
    /// editing its proportions rescales the whole system without touching code.
    ///
    /// This matters more than it sounds: the zombie is not human-proportioned. Its legs are
    /// 0.287 of its height where a human is ~0.52, its head is 0.381 where a human is ~0.13,
    /// its thigh is 2.33x its shin where a human is about 1:1, and its arms are longer than
    /// its legs. Numbers lifted from human locomotion are off by roughly a factor of two.
    ///
    /// Two different origins live in this struct and they are not interchangeable.
    /// <see cref="LegLength"/> is measured from the <c>Hips</c> bone down to the sole.
    /// Everything about reach — <see cref="LegChain"/>, <see cref="ReachLimit"/>, the IK solver
    /// itself — is rooted at the <c>UpperLeg</c> joint, because that is where the bone chain
    /// starts. <see cref="HipToJointDrop"/> is the only value that converts between the two;
    /// any reach calculation that skips it is measuring from the wrong point.
    /// </summary>
    [System.Serializable]
    public struct RigMetrics
    {
        public float Height;
        public float LegLength;    // Hips bone down to the sole, not the bone chain and not what IK can span
        public float Thigh;
        public float Shin;
        public float StanceWidth;
        public float AnkleHeight;  // vertical only: the Foot bone is the ankle, not the sole
        public float RootToSole;
        public float ArmLength;
        public float HeadSize;
        public float TorsoLength;

        /// <summary>
        /// Vertical drop from the <c>Hips</c> bone down to the <c>UpperLeg</c> joint, signed:
        /// positive when the joint hangs below the bone. This is the piece that reconciles
        /// <see cref="LegLength"/> (hips to sole) with <see cref="LegChain"/> (joint to ankle).
        ///
        /// On this rig it is -0.0030: the joints sit three millimetres <em>above</em> the Hips
        /// bone, so the pelvis buys the leg no extra reach at all. That is why standing the
        /// pelvis at <see cref="LegLength"/> does not work here — see <see cref="RestLegSpan"/>.
        ///
        /// <c>Measure()</c> must fill this from <c>hips.position.y - leftUpperLeg.position.y</c>.
        /// Leaving it at zero silently re-introduces the mismatch it exists to expose.
        /// </summary>
        public float HipToJointDrop;

        /// <summary>Sum of the two leg bones, measured from the <c>UpperLeg</c> joint to the
        /// ankle. Shorter than <see cref="LegLength"/> both because the rest pose is not fully
        /// extended and because it starts lower — this, not LegLength, bounds what IK can
        /// reach.</summary>
        public float LegChain => Thigh + Shin;

        /// <summary>Furthest a foot target may sit from the <c>UpperLeg</c> joint — not from the
        /// Hips bone — before the leg is asked to stretch. Kept just under the chain so the
        /// solver never sits exactly on the singularity.</summary>
        public float ReachLimit => 0.98f * LegChain;

        /// <summary>
        /// Height of the IK root (the <c>UpperLeg</c> joint) above the sole in the rest pose.
        /// Use this, never <see cref="LegLength"/>, as the origin of any reach calculation.
        /// </summary>
        public float IkRootHeight => LegLength - HipToJointDrop;

        /// <summary>
        /// Vertical distance the bone chain would have to span if the pelvis stood at
        /// <see cref="LegLength"/> above the ground: IK root down to a foot target sitting one
        /// <see cref="AnkleHeight"/> off the floor.
        ///
        /// On this rig that is 0.4616 against a <see cref="ReachLimit"/> of 0.4540 — already
        /// 1.7% past the limit and 99.6% of the raw chain, i.e. a locked-straight knee with the
        /// foot directly under the hips and zero stride. Anything that puts the pelvis at
        /// LegLength therefore hands the solver targets it cannot hit, and TwoBoneIk answers
        /// out-of-range targets by straightening rather than failing, so the feet would slide
        /// off their world targets silently. Use <see cref="HipsHeightForReach"/> instead.
        /// </summary>
        public float RestLegSpan => IkRootHeight - AnkleHeight;

        /// <summary>
        /// The highest the <c>Hips</c> bone may stand above the ground plane while a foot target
        /// <paramref name="horizontalOffset"/> away — half a stride plus whatever lateral offset
        /// the stance carries — is still inside <see cref="ReachLimit"/>. This is the rest height
        /// the hips solver wants; <see cref="LegLength"/> is not it.
        ///
        /// Offsets past the chain clamp to the joint sitting on the target's own height rather
        /// than producing a NaN.
        /// </summary>
        public float HipsHeightForReach(float horizontalOffset)
        {
            float span = ReachLimit * ReachLimit - horizontalOffset * horizontalOffset;
            return AnkleHeight + HipToJointDrop + Mathf.Sqrt(Mathf.Max(span, 0f));
        }

        /// <summary>Turns a tunable factor into a length on this particular rig.</summary>
        public float Scaled(float factor) => factor * LegLength;

        /// <summary><see cref="HipToJointDrop"/> is deliberately not checked: it is legitimately
        /// zero or negative on rigs whose hip joints sit level with the pelvis bone, this one
        /// included.</summary>
        public bool IsValid => Height > 0f && LegLength > 0f && Thigh > 0f && Shin > 0f;
    }
}
