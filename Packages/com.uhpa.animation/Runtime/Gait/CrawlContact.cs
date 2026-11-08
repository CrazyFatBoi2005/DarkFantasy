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

        /// <summary>Surface samples the host probes behind each knee (UHPAShinProfile).</summary>
        public const int ShinSamples = 3;
        /// <summary>Steepest shin the terrain may raise it to (radians above the knee's surface plane).</summary>
        public const float MaximumShinElevation = 1.3962634f; // 80 deg

        /// <summary>
        /// World point k (0..ShinSamples-1) under the shin behind a knee support: (k + 1) / ShinSamples
        /// of the lower leg behind the knee, along the root's backward direction (vertical probes, so
        /// only the horizontal position matters).
        /// </summary>
        public static float3 ShinSamplePoint(float3 kneeSupport, quaternion rootRotation, in UHPALimbData leg, int k)
            => kneeSupport + math.rotate(rootRotation, new float3(0, 0, -1)) * (leg.LowerLength * (k + 1) / ShinSamples);

        /// <summary>
        /// World point just ahead of a knee support: the scheduled roll plus the knee's material depth
        /// (the patella rolls forward that far over stance, so that stretch of tread must be free).
        /// </summary>
        public static float3 KneeFrontPoint(float3 kneeSupport, quaternion rootRotation, in UHPALimbData leg)
            => kneeSupport + math.rotate(rootRotation, new float3(0, 0, 1)) * KneeFrontDistance(leg);

        public static float KneeFrontDistance(in UHPALimbData leg) => KneeRollFraction * leg.LowerLength + leg.MiddleContactDepth;

        /// <summary>
        /// World rotation that carries the flat-floor kneeling shin and foot (KneelingFoot, applied in
        /// world space) onto the terrain: the shin first lies on the knee's own surface plane (a downhill
        /// slope no longer swallows it, an uphill one no longer leaves it in the air), then rises over any
        /// sampled surface behind the knee that is higher than that plane (a riser behind a knee on a
        /// tread when crawling down stairs). An obstacle edge lies somewhere between the last lower
        /// sample and the first higher one; the nearer distance is assumed (conservative), and for the
        /// first sample half its spacing (hypothesis: the edge is at least that far behind the knee).
        /// </summary>
        public static quaternion ShinFrame(in UHPALimbData leg, quaternion rootRotation, float3 knee, float3 normal,
            in UHPAShinProfile profile)
        {
            KneelingFoot(leg, out _, out float3 trailingInRoot);
            float3 up = math.rotate(rootRotation, new float3(0, 1, 0));
            float3 n = math.normalizesafe(normal, up);
            quaternion align = UHPA.Animation.BurstTwoSegmentSolver.FromToRotation(up, n);
            float3 flat = math.rotate(align, math.rotate(rootRotation, trailingInRoot));
            if (profile.Valid == 0) return align;
            float3 back = math.normalizesafe(flat - n * math.dot(flat, n), math.rotate(align, math.rotate(rootRotation, new float3(0, 0, -1))));
            float elevation = math.asin(math.clamp(math.dot(flat, n), -1f, 1f));
            float required = elevation;
            // A knee lands with the first sample not raised (CrawlCycle.ShiftKneeLanding), so an edge behind it
            // lies beyond that sample; without probes for the landing, half the spacing is assumed.
            float previous = .5f * leg.LowerLength / ShinSamples;
            if (math.dot(profile.PointA - knee, n) <= RaisedEdge(leg))
                previous = math.max(previous, math.dot(profile.PointA - knee, back));
            for (int k = 0; k < ShinSamples; k++)
            {
                float3 delta = profile.Point(k) - knee;
                float along = math.dot(delta, back), height = math.dot(delta, n);
                if (along > 1e-4f && height > 0f)
                    required = math.max(required, math.atan2(height, math.max(previous, 1e-4f)));
                previous = math.max(previous, along);
            }
            required = math.min(required, MaximumShinElevation);
            if (required <= elevation) return align;
            float3 raised = back * math.cos(required) + n * math.sin(required);
            return math.mul(UHPA.Animation.BurstTwoSegmentSolver.FromToRotation(flat, raised), align);
        }

        /// <summary>A surface higher than this above a knee's plane is an edge the shin or patella must clear
        /// (hypothesis: smaller steps are absorbed by the knee's soft tissue, like its material depth).</summary>
        public static float RaisedEdge(in UHPALimbData leg) => leg.MiddleContactDepth;

        public static float3 Lift(float3 target, float3 evaluatedContact, float3 planePoint, float3 normal)
            => target + normal * math.max(0f, -math.dot(evaluatedContact - planePoint, normal));
    }
}
