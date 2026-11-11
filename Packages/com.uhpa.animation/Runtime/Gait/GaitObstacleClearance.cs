using UHPA.Animation;
using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        // Project controller velocity before the planted leg reaches the expanded front/top corner.
        // This constant-work safety constraint uses the actual calibrated IK, not a terrain query or
        // a trajectory search. The predictive foot envelope remains owned by the accepted swing.
        private static float3 ConstrainObstacleSupportGeometry(float3 current, float3 proposed,
            quaternion rotation, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float allowed = 1f;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                var output = FootOutput(foot, leg, body, s);
                var span = ObstacleAheadOfSupport(output.Position, state);
                if (span.Valid == 0) continue;
                float before = ObstacleSupportFrontSpace(current, rotation, output.Position, foot, leg, span, state, body, s);
                float after = ObstacleSupportFrontSpace(proposed, rotation, output.Position, foot, leg, span, state, body, s);
                if (after < 0f && !(before < 0f && after > before))
                    allowed = math.min(allowed, math.saturate(before / math.max(before - after, 1e-6f)));
            }
            return math.lerp(current, proposed, allowed);
        }

        private static UHPAObstacleSpan ObstacleAheadOfSupport(float3 ankle, in UHPAGaitState state)
        {
            UHPAObstacleSpan result = default;
            float nearest = float.MaxValue;
            for (int index = 0; index < 4; index++)
            {
                var candidate = index == 0 ? state.LeftFoot.Obstacle : index == 1 ? state.RightFoot.Obstacle
                    : index == 2 ? state.PreviousInput.LeftObstacle : state.PreviousInput.RightObstacle;
                if (candidate.Valid == 0) continue;
                float3 along = math.normalizesafe((candidate.Far - candidate.Near) * new float3(1, 0, 1));
                if (math.dot(ankle - candidate.Far, along) > 0f) continue;
                float distance = math.dot(candidate.Near - ankle, along);
                if (distance >= nearest) continue;
                nearest = distance; result = candidate;
            }
            return result;
        }

        private static float ObstacleSupportFrontSpace(float3 root, quaternion rotation, float3 ankle,
            in UHPAFootGaitState foot, in UHPALimbData leg, in UHPAObstacleSpan span,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float3 lowest = state.PelvisOffsetInRoot;
            // This guard is used only before a paired crossing owns the trajectory. Reserve the
            // support-height drop that the next pose can require as the controller approaches.
            lowest.y = math.min(lowest.y, span.Near.y - root.y - s.MaxPelvisDropFraction * body.MinimumLegReach);
            return ObstaclePoseFrontSpace(root, rotation, ankle, foot, leg, span, state, body, s,
                lowest, s.ObstacleClearanceFraction * body.MinimumLegReach, state.PelvisRotation);
        }

        private static float ObstaclePoseFrontSpace(float3 root, quaternion rotation, float3 ankle,
            in UHPAFootGaitState foot, in UHPALimbData leg, in UHPAObstacleSpan span,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, float3 pelvis, float reserve, quaternion pelvisRotation)
        {
            float3 hip = body.HipsReference + pelvis
                + math.mul(pelvisRotation, leg.UpperReference - body.HipsReference);
            float3 end = math.mul(math.inverse(rotation), ankle - root);
            var geometry = new BurstLimbGeometry
            {
                Root = hip, UpperLength = leg.UpperLength, LowerLength = leg.LowerLength,
                UpperAxis = leg.UpperAxisLocal, LowerAxis = leg.LowerAxisLocal,
                UpperRotation = leg.UpperRotationInRoot, LowerRotation = leg.MiddleRotationInRoot,
                FlexionLimitsRadians = leg.FlexionLimitsRadians,
                BendAxisLocal = math.mul(math.inverse(leg.UpperRotationInRoot), leg.BendDirectionInRoot)
            };
            var target = new BurstLimbTarget { Position = end, Rotation = leg.EndRotationInRoot,
                BendDirection = foot.Obstacle.Valid != 0 ? ObstacleKneeBend(leg, end - hip, pelvisRotation) : new float3(0, 0, 1) };
            var solution = BurstTwoSegmentSolver.Solve(geometry, target);
            if (!solution.Valid) return -s.ObstacleClearanceFraction * body.MinimumLegReach;
            float3 knee = root + math.mul(rotation, solution.Joint);
            float3 actualEnd = root + math.mul(rotation, solution.End);
            float3 actualHip = root + math.mul(rotation, hip);
            return math.min(ObstacleSpanGeometry.SegmentDistance(knee, actualEnd, span) - s.VaultShinRadiusFraction * body.Height - reserve,
                ObstacleSpanGeometry.SegmentDistance(actualHip, knee, span) - s.VaultThighRadiusFraction * body.Height - reserve);
        }

        /// <summary>Clearance of the complete segment below the expanded top against the front plane.
        /// Infinite lateral extent is conservative: runtime perception does not invent box side edges.</summary>
        public static float ObstacleFrontSpace(float3 a, float3 b, in UHPAObstacleSpan span, float radius)
        {
            float top = span.Near.y + span.Height + radius;
            if (a.y > top && b.y > top) return float.MaxValue;
            if (a.y > top) a = math.lerp(a, b, (a.y - top) / math.max(a.y - b.y, 1e-6f));
            else if (b.y > top) b = math.lerp(b, a, (b.y - top) / math.max(b.y - a.y, 1e-6f));
            float3 direction = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            return -radius - math.max(math.dot(a - span.Near, direction), math.dot(b - span.Near, direction));
        }
    }
}
