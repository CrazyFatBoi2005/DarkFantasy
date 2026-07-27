using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Where the pelvis sits and how it is tilted. Everything this returns is an offset in the
    /// character's own frame — the caller adds it to the capsule, which is the part that must never
    /// be quantised.
    /// </summary>
    public class HipsSolver
    {
        public struct Result
        {
            /// <summary>Height above the ground plane, already including the ankle offset.</summary>
            public float Height;

            /// <summary>Sideways offset along the character's right vector.</summary>
            public float LateralOffset;

            /// <summary>Degrees about the character's own right (pitch) and forward (roll).</summary>
            public float Pitch;
            public float Roll;

            /// <summary>Degrees the torso trails the intended facing.</summary>
            public float YawLag;
        }

        private float squat;
        private float yawLag;

        public void Reset()
        {
            squat = 0f;
            yawLag = 0f;
        }

        public Result Solve(
            float deltaTime,
            float leftFootHeight,
            float rightFootHeight,
            Vector3 acceleration,
            Vector3 facing,
            float landingImpact,
            float stepPhase,
            float strideLength,
            RigMetrics metrics,
            float bobFactor,
            float leanPerAccel,
            float maxLeanDegrees,
            float yawLagTime,
            float squatFactorPerImpact,
            float squatRecoveryTime)
        {
            // The foot targets sit one AnkleHeight above the ground and the reach envelope is rooted
            // at the UpperLeg joint, not the Hips bone. HipsHeightForReach folds both in. LegLength
            // is NOT this number: on this rig RestLegSpan is 0.4616 against a ReachLimit of 0.4540,
            // so standing at LegLength is already 1.7% beyond what the chain can span, before any
            // stride is added — and TwoBoneIk answers an out-of-range target by straightening, so
            // the feet would slide off their world targets with nothing logged.
            float horizontalReach = StridePhase.StepInterval(strideLength) * 0.5f;
            float restHeight = metrics.HipsHeightForReach(horizontalReach);

            float solved = HipsHeight.Solve(
                leftFootHeight, rightFootHeight, restHeight, metrics.Scaled(0.4f));

            // Two footfalls per stride, so two compressions: the bob runs at step frequency.
            // Running it once per stride puts it at exactly the period of the left/right stride
            // asymmetry from WrongnessProfile, and the two would beat against each other.
            float bob = Mathf.Sin(stepPhase * Mathf.PI * 2f * StridePhase.StepsPerStride)
                        * metrics.Scaled(bobFactor);

            squat += landingImpact * metrics.Scaled(squatFactorPerImpact);
            squat = Mathf.MoveTowards(
                squat, 0f, deltaTime / Mathf.Max(squatRecoveryTime, 1e-3f) * metrics.Scaled(0.3f));

            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Vector3 planar = Vector3.ProjectOnPlane(acceleration, Vector3.up);

            // Returned as angles about the character's own axes. The caller must apply them in the
            // character's frame — applying them about world axes only looks right when the
            // character happens to face +Z, and inverts at 180 degrees of yaw.
            float pitch = Mathf.Clamp(Vector3.Dot(planar, facing.normalized) * leanPerAccel,
                                      -maxLeanDegrees, maxLeanDegrees);
            float roll = Mathf.Clamp(Vector3.Dot(planar, right) * leanPerAccel,
                                     -maxLeanDegrees, maxLeanDegrees);

            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            yawLag = Mathf.LerpAngle(yawLag, targetYaw, 1f - Mathf.Exp(-deltaTime / Mathf.Max(yawLagTime, 1e-3f)));

            return new Result
            {
                Height = solved + bob - squat,
                LateralOffset = 0f,
                Pitch = pitch,
                Roll = -roll,
                YawLag = Mathf.DeltaAngle(targetYaw, yawLag),
            };
        }

        /// <summary>
        /// Sideways wander of the pelvis, the LateralSwayFactor half of the wrongness profile.
        /// Separated from Solve so the sway rides the same step phase as the bob without Solve
        /// needing the whole profile.
        /// </summary>
        public static float LateralSway(float stepPhase, RigMetrics metrics, WrongnessProfile wrongness)
        {
            return Mathf.Sin(stepPhase * Mathf.PI * 2f) * metrics.Scaled(wrongness.LateralSwayFactor);
        }
    }
}
