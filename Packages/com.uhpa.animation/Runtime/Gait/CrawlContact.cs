using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Material support points in world metres, independent of imported bone axes.</summary>
    public static class CrawlContact
    {
        public static float3 KneeOffset(float3 shin, float3 normal, float depth)
        {
            float3 axis = math.normalizesafe(shin, new float3(0, 0, -1));
            float3 down = -normal + axis * math.dot(normal, axis);
            return math.normalizesafe(down, -normal) * depth;
        }

        public static float3 PalmOffset(quaternion rotation, float3 palmNormalLocal, float depth)
            => math.rotate(rotation, palmNormalLocal) * depth;

        public const float FootPlantarFlexionDegrees = 75f;
        // Bind-root rotation of the kneeling foot with a flat shin: 90 deg (shin back) + plantar flexion.
        public const float KneelingFootPitchDegrees = 90f + FootPlantarFlexionDegrees;

        /// <summary>Wrist-to-palm-surface depth: mesh-calibrated when present, else the profile fraction.</summary>
        public static float PalmDepth(in UHPALimbData arm, in UHPABodyData body, in UHPAGaitSettings settings)
            => arm.PalmContactDepth > 0f ? arm.PalmContactDepth : settings.CrawlPalmOffsetFraction * body.MinimumLegReach;
        // Small rolling allowance at the front of the upper shin (patella/tibial plateau): absorbs
        // residual pelvis mismatch. The knee itself stays planted; the thigh rotates over it.
        public const float KneeRollFraction = .15f;

        /// <summary>Ground direction the knee joint rolls towards: opposite the trailing shin.</summary>
        public static float3 RollDirection(float3 trailingDirection, float3 up)
        {
            float3 shin = math.normalizesafe(trailingDirection, new float3(0, 0, -1));
            float3 forward = -(shin - up * math.dot(shin, up));
            return math.normalizesafe(forward, math.normalizesafe(math.cross(new float3(1, 0, 0), up), new float3(0, 0, 1)));
        }

        /// <summary>
        /// Scheduled knee roll: over stance the contact rolls monotonically from the knee cap (0) to the
        /// roll limit while the body passes over the knee (it lands ahead of the hip and lifts off
        /// behind, symmetrically), and returns over the swing. A delayed liftoff holds the limit.
        /// </summary>
        public static float KneeRoll(in UHPAFootGaitState knee, float duty, float limit)
        {
            if (knee.Planted == 0) return limit * (1f - UHPA.Gait.GaitMath.SmootherStep(knee.SwingProgress));
            if (knee.LiftPending != 0) return limit;
            // Landed before its phase wrapped to stance: the stance (and its roll) starts at zero.
            if (knee.Phase >= duty) return 0f;
            return limit * math.saturate(knee.Phase / math.max(duty, 1e-4f));
        }

        /// <summary>Evaluated rolling knee contact: the shin's floor-side point nearest the anchor.</summary>
        public static float3 RollingKneeContact(float3 knee, float3 ankle, float3 anchor, float3 normal, float depth, float rollMax)
        {
            float3 shin = math.normalizesafe(ankle - knee, new float3(0, 0, -1));
            float t = math.clamp(math.dot(anchor - knee, shin), 0f, rollMax);
            return knee + shin * t + KneeOffset(shin, normal, depth);
        }

        /// <summary>
        /// Kneeling foot: the shin trails back and the ankle is plantar-flexed so the foot extends
        /// behind with its top towards the floor (not the standing sole-down pose). The shin rises
        /// only as much as the rotated sole points and an instep-thickness proxy require.
        /// Outputs are in the bind root frame (Y up, Z forward).
        /// </summary>
        public static void KneelingFoot(in UHPALimbData leg, out quaternion rotationInRoot, out float3 trailing)
        {
            float3 down = new float3(0, -1, 0);
            trailing = new float3(0, 0, -1);
            quaternion delta = quaternion.identity;
            float ankleHeight = math.max(0f, leg.EndReference.y - leg.ContactReference.y);
            for (int iteration = 0; iteration < 2; iteration++)
            {
                delta = math.mul(UHPA.Animation.BurstTwoSegmentSolver.FromToRotation(down, trailing),
                    quaternion.RotateX(math.radians(FootPlantarFlexionDegrees)));
                float lowest;
                if (leg.SolePointsPresent != 0)
                    lowest = math.min(math.min(math.rotate(delta, leg.SoleToeOffsetInRoot).y,
                        math.rotate(delta, leg.SoleHeelOffsetInRoot).y),
                        math.min(math.rotate(delta, leg.SoleInnerOffsetInRoot).y,
                            math.rotate(delta, leg.SoleOuterOffsetInRoot).y));
                else lowest = math.rotate(delta, leg.ContactReference - leg.EndReference).y;
                // Ankle joint height above the floor: rotated sole must clear it, and the instep
                // (now facing down) sits roughly a third of the standing ankle height below the joint.
                // Calibrated whole-foot clearance when present (shoes, thick insteps), else a proxy.
                float required = math.max(-lowest, leg.KneelingAnkleHeight > 0f ? leg.KneelingAnkleHeight : .3f * ankleHeight);
                float rise = math.clamp(required - leg.MiddleContactDepth, 0f, .9f * leg.LowerLength);
                trailing = math.normalizesafe(new float3(0,
                    rise / math.sqrt(math.max(1e-8f, leg.LowerLength * leg.LowerLength - rise * rise)), -1),
                    new float3(0, 0, -1));
            }
            rotationInRoot = math.mul(delta, leg.EndRotationInRoot);
        }

        public static float3 Lift(float3 target, float3 evaluatedContact, float3 planePoint, float3 normal)
            => target + normal * math.max(0f, -math.dot(evaluatedContact - planePoint, normal));
    }
}
