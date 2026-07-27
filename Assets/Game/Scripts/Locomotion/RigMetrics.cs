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
    /// </summary>
    [System.Serializable]
    public struct RigMetrics
    {
        public float Height;
        public float LegLength;    // hips down to the sole, not the bone chain
        public float Thigh;
        public float Shin;
        public float StanceWidth;
        public float AnkleHeight;  // vertical only: the Foot bone is the ankle, not the sole
        public float RootToSole;
        public float ArmLength;
        public float HeadSize;
        public float TorsoLength;

        /// <summary>Sum of the two leg bones. Shorter than <see cref="LegLength"/> because the
        /// rest pose is not fully extended — this, not LegLength, bounds what IK can reach.</summary>
        public float LegChain => Thigh + Shin;

        /// <summary>Furthest a foot target may sit from the hip before the leg is asked to
        /// stretch. Kept just under the chain so the solver never sits exactly on the
        /// singularity.</summary>
        public float ReachLimit => 0.98f * LegChain;

        /// <summary>Turns a tunable factor into a length on this particular rig.</summary>
        public float Scaled(float factor) => factor * LegLength;

        public bool IsValid => Height > 0f && LegLength > 0f && Thigh > 0f && Shin > 0f;
    }
}
