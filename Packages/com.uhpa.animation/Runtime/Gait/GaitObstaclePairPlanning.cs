using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public struct UHPAObstaclePairPlan
    {
        private uint heightAndValid;
        // Accepted obstacle heights are nonnegative; preserve all magnitude bits and use the
        // otherwise unused sign bit for validity, avoiding padding in the large gait state.
        public byte Valid { readonly get => (byte)(heightAndValid >> 31); set => heightAndValid = (heightAndValid & 0x7FFFFFFFu) | (value != 0 ? 0x80000000u : 0u); }
        public float Height { readonly get => math.asfloat(heightAndValid & 0x7FFFFFFFu); set => heightAndValid = (heightAndValid & 0x80000000u) | (math.asuint(value) & 0x7FFFFFFFu); }
        public int Revision;
        public float3 SupportPosition;
        private half4 startPelvisRotation;
        public quaternion StartPelvisRotation { readonly get => new quaternion(math.normalizesafe((float4)startPelvisRotation, quaternion.identity.value)); set => startPelvisRotation = (half4)value.value; }
        private half2 startErrorXZ;
        private float startErrorY;
        // Preserve vertical support height exactly; submillimetre horizontal correction is
        // quantized like the cached pitch table to keep the fixed gait state below Mono's limit.
        public float3 StartPelvisError
        {
            readonly get => new float3((float)startErrorXZ.x, startErrorY, (float)startErrorXZ.y);
            set { startErrorXZ = (half2)value.xz; startErrorY = value.y; }
        }
        public float3 StartRoot, EndRoot, StartPelvis, EndPelvis;
        public float3 Takeoff, Landing, Near, Far;
        public float Progress, StartProgress, SupportRoll;
        public float2 ReachRoll;
        public quaternion Rotation;
    }

    public static partial class GaitCycle
    {
        private static void CacheObstaclePair(ref UHPAObstaclePairPlan plan, ref UHPAFootGaitState foot,
            bool left, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            var span = foot.Obstacle;
            if (span.Valid == 0) { plan.Valid = 0; return; }
            float3 along = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            if (math.dot(foot.LandingTarget - span.Far, along) <= 0f) { plan.Valid = 0; return; }
            float2 parameters = new float2(s.LegExtensionLimit, s.AnklePlantarflexionDegrees);
            if (plan.Valid != 0 && foot.SwingProgress >= plan.Progress
                && math.all(plan.Takeoff == foot.LiftoffPoint) && math.all(plan.Landing == foot.LandingTarget)
                && math.all(plan.Near == span.Near) && math.all(plan.Far == span.Far) && plan.Height == span.Height
                && math.all(plan.SupportPosition == (left ? state.RightFoot.ContactPosition : state.LeftFoot.ContactPosition))
                && math.all(plan.ReachRoll == parameters) && math.all(plan.Rotation.value == state.PreviousRootRotation.value))
            { plan.Progress = foot.SwingProgress; return; }
            quaternion rotation = state.PreviousRootRotation;
            float3 root = state.PreviousRootPosition;
            if (!TryObstacleMeeting(foot, left, state, body, s, root, rotation, out float3 endRoot, out float3 endPelvis)
                || !ObstacleMeetingClear(foot, left, state, body, s, rotation, endRoot, endPelvis))
            { plan.Valid = 0; return; }
            // The source motion owns forward travel; prediction must give it enough time to reach
            // the same common support pose used by the pelvis and both anatomical IK solves.
            float speed = state.PreviousInput.ObstacleDesiredSpeed > 0f ? state.PreviousInput.ObstacleDesiredSpeed
                : math.max(math.length(state.SmoothedVelocity), s.WalkStrideMinFraction * body.MinimumLegReach * s.WalkFrequencyMin);
            float remaining = math.max(1f - foot.SwingProgress, 1e-5f);
            foot.SwingSeconds = math.max(foot.SwingSeconds, math.distance(root.xz, endRoot.xz) / (speed * remaining));
            var support = left ? state.RightFoot : state.LeftFoot;
            // Both foot pitch and support toe-off are interval-retimed together. A global
            // support-roll duration here stretched the entire path for one short initial interval.

            plan = new UHPAObstaclePairPlan { Valid = 1, Revision = plan.Revision + 1,
                SupportPosition = support.ContactPosition, SupportRoll = support.RollRadians, StartPelvisRotation = state.PelvisRotation, StartRoot = root, EndRoot = endRoot,
                StartPelvis = state.PelvisOffsetInRoot, EndPelvis = endPelvis,
                Takeoff = foot.LiftoffPoint, Landing = foot.LandingTarget, Near = span.Near, Far = span.Far,
                Height = span.Height, Progress = foot.SwingProgress, StartProgress = foot.SwingProgress, ReachRoll = parameters, Rotation = rotation };
            var ownLeg = left ? body.LeftLeg : body.RightLeg;
            var supportLeg = left ? body.RightLeg : body.LeftLeg;
            if (CurrentPairPelvis(plan, state.PelvisRotation, FootOutput(foot, ownLeg, body, s).Position, ownLeg,
                FootOutput(support, supportLeg, body, s).Position, supportLeg, body, s, out float3 ideal))
                plan.StartPelvisError = math.mul(math.inverse(rotation),
                    root + math.mul(rotation, body.HipsReference + state.PelvisOffsetInRoot) - ideal);
        }

        private static bool TryObstacleMeeting(in UHPAFootGaitState foot, bool left,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            float3 root, quaternion rotation, out float3 endRoot, out float3 endPelvis)
        {
            endRoot = root; endPelvis = state.PelvisOffsetInRoot;
            var span = foot.Obstacle;
            float3 along = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            var leg = left ? body.LeftLeg : body.RightLeg;
            var supportLeg = left ? body.RightLeg : body.LeftLeg;
            var support = left ? state.RightFoot : state.LeftFoot;
            if (support.Planted == 0) return false;
            if (math.dot(support.ContactPosition - span.Near, along) < 0f)
            {
                float height = math.saturate(span.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f));
                support.RollRadians = math.min(support.RollRadians, -math.radians(s.AnklePlantarflexionDegrees) * height);
                support.Pivot = GaitMath.RollPivot(support.RollRadians);
            }
            else
            {
                // The new lead support flattens during the trailing transfer. Predict that
                // lowest ankle, not its transient heel-strike elevation.
                support.RollRadians = 0f; support.Pivot = GaitMath.RollPivot(0f);
            }
            var landing = foot;
            landing.Planted = 1; landing.ContactPosition = foot.LandingTarget;
            landing.ContactRotation = foot.LandingRotation; landing.Normal = foot.LandingNormal;
            landing.RollRadians = foot.ObstacleTouchdownRoll;
            landing.Pivot = GaitMath.RollPivot(landing.RollRadians);
            float3 supportAnkle = FootOutput(support, supportLeg, body, s).Position;
            float3 landingAnkle = FootOutput(landing, leg, body, s).Position;
            float3 supportHip = math.mul(rotation, (supportLeg.UpperReference - body.HipsReference));
            float3 landingHip = math.mul(rotation, (leg.UpperReference - body.HipsReference));
            if (!ObstaclePairGeometry.TryHighestPelvis(supportAnkle, landingAnkle, supportHip, landingHip,
                (supportLeg.UpperLength + supportLeg.LowerLength) * s.LegExtensionLimit,
                (leg.UpperLength + leg.LowerLength) * s.LegExtensionLimit, out float3 pelvis))
            return false;
            float3 neutralHips = root + math.mul(rotation, body.HipsReference);
            endRoot = root + along * math.max(0f, math.dot(pelvis - neutralHips, along));
            endPelvis = math.mul(math.inverse(rotation), pelvis - endRoot) - body.HipsReference;
            return true;
        }

        private static bool ObstacleMeetingClear(in UHPAFootGaitState foot, bool left,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            quaternion rotation, float3 root, float3 pelvis)
        {
            var span = foot.Obstacle;
            float3 along = math.normalizesafe((span.Far - span.Near) * new float3(1, 0, 1));
            for (int index = 0; index < 2; index++)
            {
                bool own = index == 0;
                var leg = own ? (left ? body.LeftLeg : body.RightLeg) : (left ? body.RightLeg : body.LeftLeg);
                var pose = own ? foot : (left ? state.RightFoot : state.LeftFoot);
                if (own)
                {
                    pose.Planted = 1; pose.ContactPosition = foot.LandingTarget;
                    pose.ContactRotation = foot.LandingRotation; pose.Normal = foot.LandingNormal;
                    pose.RollRadians = foot.ObstacleTouchdownRoll;
                }
                else if (math.dot(pose.ContactPosition - span.Near, along) < 0f)
                    pose.RollRadians = math.min(pose.RollRadians, -math.radians(s.AnklePlantarflexionDegrees)
                        * math.saturate(span.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f)));
                else pose.RollRadians = 0f;
                pose.Pivot = GaitMath.RollPivot(pose.RollRadians);
                var output = FootOutput(pose, leg, body, s);
                var plane = span;
                if (own || math.dot(output.Position - span.Far, along) >= 0f)
                { plane.Near = span.Far; plane.Far = span.Near; }
                if (ObstaclePoseFrontSpace(root, rotation, output.Position, pose, leg, plane, state, body, s, pelvis, 0f, quaternion.identity) < 0f)
                    return false;
            }
            return true;
        }

        internal static float ObstacleRootProgress(in UHPAObstaclePairPlan plan, float progress, float peak)
        {
            float local = math.saturate((progress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
            float3 along = math.normalizesafe((plan.Far - plan.Near) * new float3(1, 0, 1));
            // Trail clearance peaks earlier: carry the body over its new lead support while
            // the trailing knee folds, rather than delaying that support transfer to touchdown.
            return math.dot(plan.SupportPosition - plan.Far, along) > 0f
                ? GaitMath.SmootherStep(local / math.max(peak, 1e-5f)) : local;
        }

        private static bool PlannedObstacleRoot(float3 current, ref float3 proposed, in UHPAGaitState state, in UHPAGaitSettings settings)
        {
            bool found = false;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                var plan = side == 0 ? state.LeftObstacleCurve.PairPlan : state.RightObstacleCurve.PairPlan;
                var support = side == 0 ? state.RightFoot : state.LeftFoot;
                if (foot.Planted != 0 || support.Planted == 0 || foot.Obstacle.Valid == 0 || plan.Valid == 0
                    || math.any(plan.Landing != foot.LandingTarget) || math.any(plan.Takeoff != foot.LiftoffPoint)
                    || math.any(plan.SupportPosition != support.ContactPosition)) continue;
                float3 along = math.normalizesafe((plan.Far - plan.Near) * new float3(1, 0, 1));
                float localProgress = math.saturate((foot.SwingProgress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
                float3 scheduled = math.lerp(plan.StartRoot, plan.EndRoot, ObstacleRootProgress(plan, foot.SwingProgress, settings.SwingPeak));
                float excess = math.dot(proposed - scheduled, along);
                if (excess > 0f) proposed -= along * math.min(excess, math.max(0f, math.dot(proposed - current, along)));
                found = true;
            }
            return found;
        }

        internal static float3 ObstaclePairOffset(in UHPAObstaclePairPlan plan, float progress,
            in UHPABodyData body, in UHPAGaitSettings settings)
        {
            float local = math.saturate((progress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
            float3 offset = math.lerp(plan.StartPelvis, plan.EndPelvis,
                GaitMath.SmootherStep(local / math.max(settings.SwingPeak, 1e-5f)));
            // The source motion carries the pelvis above its double-support endpoints. Keep that
            // anticipatory rise; endpoint reach alone leaves the planted knee beside the front edge.
            offset.y += settings.ObstaclePelvisRiseFraction * body.MinimumLegReach
                * math.saturate(plan.Height / math.max(settings.StepOverFraction * body.MinimumLegReach, 1e-5f))
                * (local <= settings.SwingPeak ? GaitMath.SmootherStep(local / math.max(settings.SwingPeak, 1e-5f))
                    : 1f - GaitMath.SmootherStep((local - settings.SwingPeak) / math.max(1f - settings.SwingPeak, 1e-5f)));
            return offset;
        }

        internal static float3 ObstaclePairReachHeight(in UHPAObstaclePairPlan plan, float progress,
            float3 offset, quaternion pelvisRotation, float3 ankleA, in UHPALimbData legA,
            float3 ankleB, in UHPALimbData legB, float3 root, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            if (!CurrentPairPelvis(plan, pelvisRotation, ankleA, legA, ankleB, legB, body, settings, out float3 ideal))
                return offset;
            float local = math.saturate((progress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
            float fade = 1f - GaitMath.SmootherStep(local / math.max(settings.SwingPeak, 1e-5f));
            float3 displacement = math.mul(plan.Rotation, plan.StartPelvisError) * fade;
            float3 hipA = math.mul(plan.Rotation, math.mul(pelvisRotation, legA.UpperReference - body.HipsReference));
            float3 hipB = math.mul(plan.Rotation, math.mul(pelvisRotation, legB.UpperReference - body.HipsReference));
            float scale = math.min(ReachRayLimit(ideal - ankleA + hipA, displacement,
                    (legA.UpperLength + legA.LowerLength) * settings.LegExtensionLimit),
                ReachRayLimit(ideal - ankleB + hipB, displacement,
                    (legB.UpperLength + legB.LowerLength) * settings.LegExtensionLimit));
            // A convex two-sphere projection preserves the captured starting pose and reaches
            // the shared highest support pose smoothly, independently of actor-root lag.
            return math.mul(math.inverse(plan.Rotation), ideal + displacement * scale - root) - body.HipsReference;
        }

        private static bool CurrentPairPelvis(in UHPAObstaclePairPlan plan, quaternion pelvisRotation,
            float3 ankleA, in UHPALimbData legA, float3 ankleB, in UHPALimbData legB,
            in UHPABodyData body, in UHPAGaitSettings settings, out float3 pelvis)
        {
            return ObstaclePairGeometry.TryHighestPelvis(ankleA, ankleB,
                math.mul(plan.Rotation, math.mul(pelvisRotation, legA.UpperReference - body.HipsReference)),
                math.mul(plan.Rotation, math.mul(pelvisRotation, legB.UpperReference - body.HipsReference)),
                (legA.UpperLength + legA.LowerLength) * settings.LegExtensionLimit,
                (legB.UpperLength + legB.LowerLength) * settings.LegExtensionLimit, out pelvis);
        }

        private static float ReachRayLimit(float3 fromCenter, float3 displacement, float radius)
        {
            float a = math.lengthsq(displacement);
            if (a < 1e-12f) return 1f;
            float b = math.dot(fromCenter, displacement);
            float c = math.min(0f, math.lengthsq(fromCenter) - radius * radius);
            return math.saturate((-b + math.sqrt(math.max(0f, b * b - a * c))) / a);
        }

        private static bool ObstaclePairPelvis(ref float3 offset, ref quaternion rotation, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, float dt, float3 root)
        {
            float weight = 0f; float3 target = offset; quaternion targetRotation = rotation;
            bool airborneOwner = false;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                var other = side == 0 ? state.RightFoot : state.LeftFoot;
                var plan = side == 0 ? state.LeftObstacleCurve.PairPlan : state.RightObstacleCurve.PairPlan;
                if (plan.Valid == 0 || foot.Obstacle.Valid == 0 || math.any(plan.Landing != foot.LandingTarget)
                    || math.any(plan.Takeoff != foot.LiftoffPoint)
                    || math.any(plan.SupportPosition != other.ContactPosition)) continue;
                float3 along = math.normalizesafe((plan.Far - plan.Near) * new float3(1, 0, 1));
                if (foot.Planted != 0 && other.Planted != 0
                    && math.dot(foot.ContactPosition - plan.Far, along) > 0f && math.dot(other.ContactPosition - plan.Far, along) > 0f) continue;
                float localProgress = math.saturate((foot.SwingProgress - plan.StartProgress) / math.max(1f - plan.StartProgress, 1e-5f));
                float blend = GaitMath.SmootherStep(localProgress / math.max(settings.SwingPeak, 1e-5f));
                float3 candidate = ObstaclePairOffset(plan, foot.SwingProgress, body, settings);
                quaternion predictedRotation = math.slerp(plan.StartPelvisRotation, quaternion.identity, blend);
                // Keep the same world-anchored support solve at touchdown. Switching to the
                // cached root-relative endpoint here moved hips backward when the motor lagged,
                // and the next trail swing captured that discontinuity as its starting pose.
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                var supportLeg = side == 0 ? body.RightLeg : body.LeftLeg;
                candidate = ObstaclePairReachHeight(plan, foot.SwingProgress, candidate, predictedRotation,
                    FootOutput(foot, leg, body, settings).Position, leg, FootOutput(other, supportLeg, body, settings).Position,
                    supportLeg, root, body, settings);
                bool airborne = foot.Planted == 0;
                if (weight == 0f || airborne && !airborneOwner || airborne == airborneOwner && candidate.y > target.y)
                {
                    airborneOwner = airborne; target = candidate; targetRotation = math.slerp(plan.StartPelvisRotation, quaternion.identity, blend);
                }
                weight = 1f;
            }
            if (weight > 0f) { offset = target; rotation = targetRotation; }
            else if (state.LeftObstacleCurve.PairPlan.Valid != 0 || state.RightObstacleCurve.PairPlan.Valid != 0)
                rotation = math.slerp(state.PelvisRotation, rotation, GaitMath.Response(dt, settings.PelvisSmoothingHalfLife));
            return weight > 0f;
        }
    }
}
