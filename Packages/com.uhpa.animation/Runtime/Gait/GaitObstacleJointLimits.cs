using UHPA.Animation;
using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        /// <summary>Transport the calibrated knee bend with the abducted hip-to-ankle axis.
        /// A fixed root-space hinge becomes singular when a high transfer reaches sideways.</summary>
        public static float3 ObstacleKneeBend(in UHPALimbData limb, float3 reach, quaternion pelvis)
        {
            float3 bindReach = math.normalizesafe(limb.EndReference - limb.UpperReference, new float3(0, -1, 0));
            float3 fallback = math.normalizesafe(math.cross(bindReach, new float3(1, 0, 0)), new float3(0, 0, 1));
            float3 bindBend = math.normalizesafe(limb.BendDirectionInRoot
                - bindReach * math.dot(limb.BendDirectionInRoot, bindReach), fallback);
            float3 localReach = math.normalizesafe(math.mul(math.inverse(pelvis), reach), bindReach);
            float3 cross = math.cross(bindReach, localReach);
            float dot = math.clamp(math.dot(bindReach, localReach), -1f, 1f);
            quaternion transport;
            if (math.lengthsq(cross) < 1e-12f)
                transport = dot >= 0f ? quaternion.identity : new quaternion(new float4(bindBend, 0f));
            else
                transport = quaternion.AxisAngle(math.normalize(cross), math.atan2(math.length(cross), dot));
            float3 bend = math.mul(pelvis, math.mul(transport, bindBend));
            float3 axis = math.mul(pelvis, localReach);
            return math.normalizesafe(bend - axis * math.dot(bend, axis), math.mul(pelvis, bindBend));
        }

        private static float ObstacleSupportToeOff(in UHPAFootGaitState foot, in UHPALimbData leg,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            if (foot.Planted == 0) return float.MaxValue;
            var pairedFoot = leg.UpperRole == body.LeftLeg.UpperRole ? state.RightFoot : state.LeftFoot;
            var supportPlan = leg.UpperRole == body.LeftLeg.UpperRole ? state.RightObstacleCurve.PairPlan : state.LeftObstacleCurve.PairPlan;
            bool ownsPair = pairedFoot.Planted == 0 && pairedFoot.Obstacle.Valid != 0 && supportPlan.Valid != 0
                && math.all(supportPlan.Takeoff == pairedFoot.LiftoffPoint)
                && math.all(supportPlan.Landing == pairedFoot.LandingTarget)
                && math.all(supportPlan.SupportPosition == foot.ContactPosition);
            if (ownsPair)
            {
                return ObstaclePairSupportRoll(supportPlan, pairedFoot.SwingProgress, body, settings);
            }
            var span = ObstacleAheadOfSupport(foot.ContactPosition, state);
            if (span.Valid == 0 || span.Height <= 0f) return float.MaxValue;
            float3 along = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            if (math.dot(foot.ContactPosition - span.Near, along) >= 0f) return float.MaxValue;
            float reach = body.MinimumLegReach;
            float anticipation = GaitMath.SmootherStep(math.saturate(1f + math.dot(input.RootPosition - span.Near, along) / reach));
            if (ownsPair)
                anticipation = math.max(anticipation, GaitMath.SmootherStep(pairedFoot.SwingProgress / math.max(settings.SwingPeak, 1e-5f)));
            float height = math.saturate(span.Height / math.max(settings.StepOverFraction * reach, 1e-5f));
            return -math.radians(settings.AnklePlantarflexionDegrees) * anticipation * height;
        }

        internal static float ObstaclePairSupportRoll(in UHPAObstaclePairPlan plan, float progress,
            in UHPABodyData body, in UHPAGaitSettings settings)
        {
            float3 along = math.normalizesafe((plan.Far - plan.Near) * new float3(1f, 0f, 1f));
            float target = math.dot(plan.SupportPosition - plan.Near, along) < 0f
                ? math.min(plan.SupportRoll, -math.radians(settings.AnklePlantarflexionDegrees)
                    * math.saturate(plan.Height / math.max(settings.StepOverFraction * body.MinimumLegReach, 1e-5f))) : 0f;
            float local = math.saturate((progress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
            return math.lerp(plan.SupportRoll, target, GaitMath.SmootherStep(local / math.max(settings.SwingPeak, 1e-5f)));
        }

        private static bool ObstacleTrailReady(in UHPAFootGaitState foot, in UHPAFootGaitState other,
            in UHPABodyData body, in UHPAGaitSettings settings)
        {
            if (foot.Planted == 0 || other.Planted == 0) return false;
            var span = other.Obstacle.Valid != 0 ? other.Obstacle : foot.Obstacle;
            if (span.Valid == 0) return false;
            float3 along = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            float margin = settings.ObstacleClearanceFraction * body.MinimumLegReach;
            return math.dot(foot.ContactPosition - span.Near, along) < 0f
                && math.dot(other.ContactPosition - span.Far, along) > margin
                && math.dot(other.LiftoffPoint - span.Near, along) < 0f;
        }

        private static float ObstaclePelvisRise(in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            float weight = 0f;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                if (foot.Obstacle.Valid == 0 || foot.Planted != 0) continue;
                weight = math.max(weight, GaitMath.SwingLift(foot.SwingProgress, settings.SwingPeak)
                    * math.saturate(foot.Obstacle.Height / math.max(settings.StepOverFraction * body.MinimumLegReach, 1e-5f)));
            }
            return settings.ObstaclePelvisRiseFraction * body.MinimumLegReach * weight;
        }

        // A waiting body may still need its trailing heel raised. Flattening that foot while
        // it remains planted can invalidate reach even though the motor has not moved the root.
        private static void ConstrainObstacleSupportRoll(ref UHPAFootGaitState foot, float previousRoll,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            if (foot.Planted == 0 || state.Transition == UHPAGaitTransition.Resetting
                || state.LeftFoot.Obstacle.Valid == 0 && state.RightFoot.Obstacle.Valid == 0) return;
            float3 offset = state.PelvisOffsetInRoot;
            // Match the motor's available pelvis-drop budget while retaining material toe support.
            offset.y = -settings.MaxPelvisDropFraction * body.MinimumLegReach;
            float3 hip = input.RootPosition + math.mul(input.RootRotation,
                body.HipsReference + offset + math.mul(state.PelvisRotation, limb.UpperReference - body.HipsReference));
            float limit = settings.LegExtensionLimit * body.MinimumLegReach;
            float target = foot.RollRadians;
            if (ObstacleSupportReach(foot, target, hip, limb, body, settings) <= limit) return;
            float safe = previousRoll;
            if (ObstacleSupportReach(foot, safe, hip, limb, body, settings) > limit)
                safe = math.min(safe, -math.radians(state.Mode == UHPAGaitMode.Run
                    ? settings.RunToeDegrees : settings.WalkToeDegrees));
            if (ObstacleSupportReach(foot, safe, hip, limb, body, settings) > limit) return;
            float low = 0f, high = 1f;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float mid = .5f * (low + high);
                if (ObstacleSupportReach(foot, math.lerp(safe, target, mid), hip, limb, body, settings) <= limit) low = mid;
                else high = mid;
            }
            foot.RollRadians = math.lerp(safe, target, low);
        }

        private static float ObstacleSupportReach(UHPAFootGaitState foot, float roll, float3 hip,
            in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            foot.RollRadians = roll;
            foot.Pivot = GaitMath.RollPivot(roll);
            return math.distance(hip, FootOutput(foot, limb, body, settings).Position);
        }

        // The rig's maximum knee flexion defines an inner unreachable sphere. Route a lifted
        // foot minimally toward its own side instead of letting IK push its sole down into the top.
        private static float ConstrainObstacleInnerReach(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            if (foot.Obstacle.Valid == 0) return 0f;
            var output = FootOutput(foot, limb, body, settings);
            float3 hip = body.HipsReference + state.PelvisOffsetInRoot
                + math.mul(state.PelvisRotation, limb.UpperReference - body.HipsReference);
            float3 delta = math.mul(math.inverse(input.RootRotation), output.Position - input.RootPosition) - hip;
            float shift = ObstacleInnerReachShift(limb, body, settings, delta);
            float side = limb.UpperRole == body.LeftLeg.UpperRole ? -1f : 1f;
            if (shift > 0f) foot.ContactPosition += math.mul(input.RootRotation, new float3(side * shift, 0, 0));
            return shift;
        }

        public static float ObstacleInnerReachShift(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings settings, float3 delta)
        {
            float maximumFlexion = math.clamp(limb.FlexionLimitsRadians.y, 0f, math.PI);
            float inner = math.sqrt(math.max(0f, limb.UpperLength * limb.UpperLength
                + limb.LowerLength * limb.LowerLength
                + 2f * limb.UpperLength * limb.LowerLength * math.cos(maximumFlexion)));
            // Use the existing reach reserve on both boundaries of the limb workspace.
            inner += (1f - settings.LegExtensionLimit) * body.MinimumLegReach;
            float anticipation = math.max(settings.ObstacleClearanceFraction * body.MinimumLegReach,
                .5f * GaitMath.HipWidth(body));
            float outer = inner + anticipation;
            float distance = math.length(delta);
            if (distance >= outer) return 0f;
            float sagittal = delta.y * delta.y + delta.z * delta.z;
            float needed = math.sqrt(math.max(0f, inner * inner - sagittal));
            float buffered = math.sqrt(math.max(0f, outer * outer - sagittal));
            float side = limb.UpperRole == body.LeftLeg.UpperRole ? -1f : 1f;
            // Start outside the hard workspace boundary; its square-root projection alone has
            // an abrupt lateral velocity at entry. Use the existing lateral foot-separation distance as the minimum blend band.
            float weight = GaitMath.SmootherStep(math.saturate((outer - distance) / math.max(anticipation, 1e-6f)));
            float target = math.max(needed, math.lerp(side * delta.x, buffered, weight));
            float shift = math.max(0f, target - side * delta.x);
            return shift;
        }

        // An unreachable requested ankle and a flexion-limited knee change the solved shin.
        // Measure that shin using the animation job's solver rather than an unconstrained triangle.
        // All arguments and the solution remain in the same root rotation frame.
        private static float ObstacleAnkleDorsiflexion(in UHPALimbData limb, float3 hip,
            float3 ankle, quaternion footRotation, float3 bendHint)
        {
            var geometry = new BurstLimbGeometry
            {
                Root = hip,
                UpperLength = limb.UpperLength,
                LowerLength = limb.LowerLength,
                UpperAxis = limb.UpperAxisLocal,
                LowerAxis = limb.LowerAxisLocal,
                UpperRotation = limb.UpperRotationInRoot,
                LowerRotation = limb.MiddleRotationInRoot,
                FlexionLimitsRadians = limb.FlexionLimitsRadians,
                BendAxisLocal = math.mul(math.inverse(limb.UpperRotationInRoot), limb.BendDirectionInRoot)
            };
            var target = new BurstLimbTarget
            {
                Position = ankle,
                Rotation = footRotation,
                BendDirection = bendHint
            };
            var solution = BurstTwoSegmentSolver.Solve(geometry, target);
            if (!solution.Valid)
                return GaitMath.AnkleDorsiflexion(limb, hip, ankle, footRotation, bendHint);
            float3 shin = math.mul(math.inverse(footRotation),
                math.normalizesafe(solution.Joint - solution.End));
            quaternion inverseBind = math.inverse(limb.EndRotationInRoot);
            float3 bindShin = math.mul(inverseBind, new float3(0, 1, 0));
            float3 lateral = math.mul(inverseBind, new float3(1, 0, 0));
            float3 from = math.normalizesafe(bindShin - lateral * math.dot(bindShin, lateral));
            float3 to = math.normalizesafe(shin - lateral * math.dot(shin, lateral));
            return math.atan2(math.dot(math.cross(from, to), lateral), math.dot(from, to));
        }
    }
}
