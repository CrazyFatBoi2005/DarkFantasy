using AOT;
using System.Runtime.InteropServices;
using UHPA.Baked;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Coupled source-pitch curve and monotone cached physical-time parameterization.</summary>
    public struct UHPAObstacleRollCurve
    {
        private FixedList64Bytes<half> angles, timeKnots;
        private int planRevision;
        private float baselineSeconds;
        // These scalars occupy padding before the existing SIMD-aligned settings key.
        private float minimumSeconds;
        private float4 limits;
        private int pathRevision;
        public float StartProgress { get; private set; }
        public float MaximumDerivative { get; private set; }
        public int Revision { get; private set; }
        public readonly bool IsValid => angles.Length > 1;
        public readonly float MinimumSeconds => minimumSeconds;
        public readonly float BaseSeconds => baselineSeconds;
        public readonly float MaximumSourceDerivative
        {
            get
            {
                if (StartProgress >= 1f) return 0f;
                if (timeKnots.Length != angles.Length || angles.Length < 2) return 1f;
                float maximum = 0f;
                for (int i = 0; i < angles.Length - 1; i++)
                {
                    TimeCoefficients(i, out float a, out float b, out float c, out float h);
                    maximum = math.max(maximum, DerivativeMaximum(a, b, c, h));
                }
                return maximum;
            }
        }

        public void Invalidate() { angles.Clear(); timeKnots.Clear(); baselineSeconds = 0f; }

        /// <summary>Uniform source-phase pitch, quantized once to IEEE half radians.</summary>
        public void SetSamples(in FixedList128Bytes<float> values, float startProgress = 0f)
        {
            angles.Clear(); timeKnots.Clear(); StartProgress = math.saturate(startProgress);
            MaximumDerivative = minimumSeconds = 0f; Revision++;
            for (int i = 0; i < values.Length; i++) angles.Add((half)values[i]);
            if (angles.Length < 2) return;
            if (StartProgress >= 1f)
            {
                half endpoint = angles[angles.Length - 1];
                for (int i = 0; i < angles.Length; i++) angles[i] = endpoint;
                return;
            }
            for (int i = 0; i < angles.Length - 1; i++)
                MaximumDerivative = math.max(MaximumDerivative, AngleDerivativeMaximum(i));
        }

        /// <summary>MoveIt interval initialization dt=max(base dt,abs(delta angle)/velocity),
        /// followed by scalar monotone spline timing and exact composed derivative bounds.
        /// Source geometry is never refitted: runtime evaluates angle(GeometryProgress(time)).</summary>
        public void BuildTiming(float baseSeconds, float rollRateRadians)
            => BuildTimingCore(baseSeconds, rollRateRadians, false, default, default, false);

        /// <summary>Shared MoveIt-style interval timing for pitch, supporting roll and root travel.</summary>
        public void BuildTiming(float baseSeconds, float rollRateRadians, float planStartProgress,
            float supportRollStart, float supportRollEnd, float rootDistance, float rootSpeed, bool trailing, float peak)
            => BuildTimingCore(baseSeconds, rollRateRadians, true,
                new float4(planStartProgress, supportRollStart, supportRollEnd, peak), new float2(rootDistance, rootSpeed), trailing);

        private void BuildTimingCore(float baseSeconds, float rollRateRadians, bool coupled,
            float4 channels, float2 root, bool trailing)
        {
            timeKnots.Clear(); minimumSeconds = 0f;
            if (!IsValid || StartProgress >= 1f)
            { MaximumDerivative = 0f; return; }
            if (!math.isfinite(baseSeconds) || !math.isfinite(rollRateRadians)
                || baseSeconds <= 0f || rollRateRadians <= 0f) return;
            float remaining = 1f - StartProgress;
            float baseInterval = baseSeconds * remaining / (angles.Length - 1);
            baselineSeconds = baseSeconds;
            float total = 0f, firstCost = 0f; bool uniform = true;
            for (int i = 0; i < angles.Length - 1; i++)
            {
                float cost = IntervalCost(i, baseInterval, rollRateRadians, coupled, channels, root, trailing);
                if (i == 0) firstCost = cost; else uniform &= cost == firstCost;
                total += cost;
            }
            if (uniform)
            {
                // Equal interval costs need no warp. Keep identity exact rather than allowing
                // half time-knot rounding or endpoint flattening to slow an unconstrained path.
                MaximumDerivative = 0f;
                for (int i = 0; i < angles.Length - 1; i++)
                    MaximumDerivative = math.max(MaximumDerivative, AngleDerivativeMaximum(i));
                minimumSeconds = math.max(math.max(baseSeconds, total / remaining), MaximumDerivative / rollRateRadians);
                if (coupled)
                {
                    ChannelDerivativeBounds(StartProgress, 1f, channels, root.x, trailing, out float supportRate, out float rootRate);
                    minimumSeconds = math.max(minimumSeconds, supportRate / rollRateRadians);
                    if (root.x > 0f) minimumSeconds = math.max(minimumSeconds, rootRate / math.max(root.y, 1e-5f));
                }
                return;
            }
            timeKnots.Add((half)0f);
            float elapsed = 0f;
            // 2^-10 is at least the largest half ULP on [0,1]. Reserve room for all later
            // knots before quantizing, so even heavily stretched intervals stay strictly ordered.
            const float quantum = 1f / 1024f;
            for (int i = 1; i < angles.Length - 1; i++)
            {
                elapsed += IntervalCost(i - 1, baseInterval, rollRateRadians, coupled, channels, root, trailing);
                float low = (float)timeKnots[i - 1] + quantum;
                float high = 1f - (angles.Length - 1 - i) * quantum;
                timeKnots.Add((half)math.clamp(elapsed / total, low, high));
            }
            timeKnots.Add((half)1f);
            MaximumDerivative = 0f; float maximumSourceDerivative = 0f;
            float maximumSupportDerivative = 0f, maximumRootDerivative = 0f;
            for (int i = 0; i < angles.Length - 1; i++)
            {
                TimeCoefficients(i, out float a, out float b, out float c, out float h);
                float sourceRate = DerivativeMaximum(a, b, c, h);
                maximumSourceDerivative = math.max(maximumSourceDerivative, sourceRate);
                // Fixed interval subdivision tightens a conservative product bound. Each factor
                // is an exact restricted quadratic maximum, never a sampled derivative estimate.
                AngleCoefficients(i, out float aa, out float ab, out float ac);
                float sourceSpacing = (1f - StartProgress) / (angles.Length - 1);
                for (int part = 0; part < UHPASwingProfile.Samples; part++)
                {
                    float from = part / (float)UHPASwingProfile.Samples;
                    float to = (part + 1f) / UHPASwingProfile.Samples;
                    float sourceFrom = math.saturate(Polynomial(a, b, c, from) * (angles.Length - 1));
                    float sourceTo = math.saturate(Polynomial(a, b, c, to) * (angles.Length - 1));
                    float angleRate = DerivativeMaximum(aa, ab, ac, sourceSpacing, sourceFrom, sourceTo);
                    float mapRate = DerivativeMaximum(a, b, c, h, from, to);
                    MaximumDerivative = math.max(MaximumDerivative, angleRate * mapRate);
                    if (coupled)
                    {
                        float globalFrom = StartProgress + sourceSpacing * (i + sourceFrom);
                        float globalTo = StartProgress + sourceSpacing * (i + sourceTo);
                        ChannelDerivativeBounds(globalFrom, globalTo, channels, root.x, trailing,
                            out float supportRate, out float rootRate);
                        maximumSupportDerivative = math.max(maximumSupportDerivative, supportRate * mapRate);
                        maximumRootDerivative = math.max(maximumRootDerivative, rootRate * mapRate);
                    }
                }
            }
            // The summed MoveIt interval costs already bound every interval's mean ankle, support and
            // root rate. The extra composed-derivative product bounds were up to 1.4x longer (1.14 s versus
            // 0.81 s for a trail swing), which stretched a crossing to ~2 s; keep them only for the root,
            // whose speed is the controller's, and leave the within-interval peak to the runtime ankle limits.
            minimumSeconds = math.max(baseSeconds, total / remaining);
            if (coupled)
            {
                if (root.x > 0f) minimumSeconds = math.max(minimumSeconds, maximumRootDerivative / math.max(root.y, 1e-5f));
            }
            else minimumSeconds = math.max(minimumSeconds, baseSeconds * maximumSourceDerivative);
        }

        private readonly float IntervalCost(int index, float baseInterval, float rollRate, bool coupled,
            float4 channels, float2 root, bool trailing)
        {
            float cost = math.max(baseInterval, math.abs((float)angles[index + 1] - (float)angles[index]) / rollRate);
            if (!coupled) return cost;
            float from = StartProgress + (1f - StartProgress) * index / (angles.Length - 1);
            float to = StartProgress + (1f - StartProgress) * (index + 1) / (angles.Length - 1);
            float a = ChannelQuintic(from, channels.x, channels.w), b = ChannelQuintic(to, channels.x, channels.w);
            cost = math.max(cost, math.abs(channels.z - channels.y) * math.abs(b - a) / rollRate);
            if (root.x > 0f)
            {
                float rootFrom = ChannelLinear(from, channels.x);
                float rootTo = ChannelLinear(to, channels.x);
                cost = math.max(cost, root.x * math.abs(rootTo - rootFrom) / math.max(root.y, 1e-5f));
            }
            return cost;
        }

        private static float ChannelLinear(float source, float start)
            => math.saturate((source - start) / math.max(1f - start, 1e-5f));

        private static float ChannelQuintic(float source, float start, float peak)
            => GaitMath.SmootherStep(ChannelLinear(source, start) / math.max(peak, 1e-5f));

        private static void ChannelDerivativeBounds(float from, float to, float4 channels, float rootDistance,
            bool trailing, out float supportRate, out float rootRate)
        {
            float width = math.max(1f - channels.x, 1e-5f) * math.max(channels.w, 1e-5f);
            float a = math.saturate((from - channels.x) / width), b = math.saturate((to - channels.x) / width);
            float factor = math.max(QuinticDerivative(a), QuinticDerivative(b));
            if (a <= .5f && b >= .5f) factor = 1.875f;
            factor /= width;
            supportRate = math.abs(channels.z - channels.y) * factor;
            rootRate = rootDistance * (to > channels.x && from < 1f ? 1f / math.max(1f - channels.x, 1e-5f) : 0f);
        }

        private static float QuinticDerivative(float progress)
            => 30f * progress * progress * (1f - progress) * (1f - progress);

        /// <summary>Pitch at GEOMETRIC phase. Timing never changes this accepted source curve.</summary>
        public readonly float Evaluate(float progress)
        {
            if (angles.Length == 0) return 0f;
            if (progress >= 1f) return (float)angles[angles.Length - 1];
            if (angles.Length == 1 || progress <= StartProgress) return (float)angles[0];
            float index = math.saturate((progress - StartProgress) / (1f - StartProgress)) * (angles.Length - 1);
            int segment = math.min((int)index, angles.Length - 2);
            AngleCoefficients(segment, out float a, out float b, out float c);
            return Polynomial(a, b, c, index - segment) + (float)angles[segment];
        }

        /// <summary>Physical clock to geometric phase. No timing table means identity mapping.</summary>
        public readonly float GeometryProgress(float physicalProgress)
        {
            if (timeKnots.Length != angles.Length || angles.Length < 2) return math.saturate(physicalProgress);
            if (physicalProgress <= StartProgress) return StartProgress;
            if (physicalProgress >= 1f) return 1f;
            // Local normalized time avoids collapsing late .99999..1 anchors in half storage.
            float local = math.saturate((physicalProgress - StartProgress) / (1f - StartProgress));
            int low = 0, high = timeKnots.Length - 1;
            // At most 31 half samples: five bounded lookup comparisons resolve any interval.
            // This is table lookup, never a geometry or IK search.
            for (int step = 0; step < 5; step++)
            {
                int middle = (low + high) >> 1;
                if ((float)timeKnots[middle] <= local) low = middle; else high = middle;
            }
            low = math.min(low, timeKnots.Length - 2);
            TimeCoefficients(low, out float a, out float b, out float c, out float h);
            float t = math.saturate((local - (float)timeKnots[low]) / h);
            float source = low / (float)(angles.Length - 1) + Polynomial(a, b, c, t);
            return StartProgress + (1f - StartProgress) * math.saturate(source);
        }

        private static float Polynomial(float a, float b, float c, float t) => ((a * t + b) * t + c) * t;

        private readonly float AngleTangent(int index)
        {
            if (index <= 0 || index >= angles.Length - 1) return 0f;
            float before = (float)angles[index] - (float)angles[index - 1];
            float after = (float)angles[index + 1] - (float)angles[index];
            return before * after > 0f ? 2f * before * after / (before + after) : 0f;
        }

        private readonly void AngleCoefficients(int index, out float a, out float b, out float c)
        {
            float change = (float)angles[index + 1] - (float)angles[index];
            c = AngleTangent(index); float end = AngleTangent(index + 1);
            a = -2f * change + c + end; b = 3f * change - 2f * c - end;
        }

        private readonly float AngleDerivativeMaximum(int index)
        {
            AngleCoefficients(index, out float a, out float b, out float c);
            return DerivativeMaximum(a, b, c, (1f - StartProgress) / (angles.Length - 1));
        }

        private readonly float TimeSlope(int index)
        {
            float step = 1f / (angles.Length - 1);
            if (timeKnots.Length == 2) return step / ((float)timeKnots[1] - (float)timeKnots[0]);
            if (index == 0)
            {
                float h0 = (float)timeKnots[1] - (float)timeKnots[0];
                float h1 = (float)timeKnots[2] - (float)timeKnots[1];
                return EndpointSlope(h0, h1, step / h0, step / h1);
            }
            if (index == timeKnots.Length - 1)
            {
                float h0 = (float)timeKnots[index] - (float)timeKnots[index - 1];
                float h1 = (float)timeKnots[index - 1] - (float)timeKnots[index - 2];
                return EndpointSlope(h0, h1, step / h0, step / h1);
            }
            float beforeH = (float)timeKnots[index] - (float)timeKnots[index - 1];
            float afterH = (float)timeKnots[index + 1] - (float)timeKnots[index];
            float sourceStep = 1f / (angles.Length - 1);
            float before = sourceStep / beforeH, after = sourceStep / afterH;
            // Weighted harmonic PCHIP slope for nonuniform time intervals.
            float w1 = 2f * afterH + beforeH, w2 = afterH + 2f * beforeH;
            return (w1 + w2) / (w1 / before + w2 / after);
        }

        private static float EndpointSlope(float h0, float h1, float d0, float d1)
        {
            float slope = ((2f * h0 + h1) * d0 - h0 * d1) / (h0 + h1);
            if (math.sign(slope) != math.sign(d0)) return 0f;
            if (math.sign(d0) != math.sign(d1) && math.abs(slope) > 3f * math.abs(d0)) return 3f * d0;
            return slope;
        }

        private readonly void TimeCoefficients(int index, out float a, out float b, out float c, out float h)
        {
            h = (float)timeKnots[index + 1] - (float)timeKnots[index];
            float change = 1f / (angles.Length - 1);
            c = h * TimeSlope(index); float end = h * TimeSlope(index + 1);
            a = -2f * change + c + end; b = 3f * change - 2f * c - end;
        }

        private static float DerivativeMaximum(float a, float b, float c, float spacing, float from = 0f, float to = 1f)
        {
            float maximum = math.max(math.abs((3f * a * from + 2f * b) * from + c),
                math.abs((3f * a * to + 2f * b) * to + c));
            if (a != 0f)
            {
                float t = -b / (3f * a);
                if (t > from && t < to) maximum = math.max(maximum, math.abs((3f * a * t + 2f * b) * t + c));
            }
            return maximum / spacing;
        }

        internal readonly bool Matches(in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path,
            in UHPAFootGaitState foot, in UHPAGaitSettings settings)
            => IsValid && pathRevision == path.Revision
                && planRevision == plan.Revision
                && math.all(limits == new float4(settings.ObstacleToeUpDegrees, settings.AnklePlantarflexionDegrees,
                    settings.AnkleDorsiflexionDegrees, settings.RollRateDegrees));

        internal void Capture(in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path,
            in UHPAFootGaitState foot, in UHPAGaitSettings settings)
        {
            planRevision = plan.Revision; pathRevision = path.Revision;
            limits = new float4(settings.ObstacleToeUpDegrees, settings.AnklePlantarflexionDegrees,
                settings.AnkleDorsiflexionDegrees, settings.RollRateDegrees);
        }
    }

    [BurstCompile]
    public static class UHPAObstacleRollPlanner
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void BuildDelegate(ref UHPAObstacleRollCurve curve, in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path);
        private static readonly BuildDelegate Build;
        static UHPAObstacleRollPlanner() => Build = BurstCompiler.CompileFunctionPointer<BuildDelegate>(BuildNative).Invoke;
        public static void Warmup() { }

        public static void Ensure(ref UHPAObstacleRollCurve curve, in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path)
        {
            if (plan.Valid == 0 || foot.Obstacle.Valid == 0) { curve.Invalidate(); return; }
            if (curve.Matches(plan, path, foot, settings)) return;
            bool executed = false;
            TryBuild(ref executed, ref curve, foot, limb, state, body, settings, plan, path);
            if (!executed) GaitCycle.BuildObstacleRollCurveCore(ref curve, foot, limb, state, body, settings, plan, path);
        }

        [BurstDiscard]
        private static void TryBuild(ref bool executed, ref UHPAObstacleRollCurve curve, in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path)
        {
            if (!BurstCompiler.IsEnabled) return;
            Build(ref curve, foot, limb, state, body, settings, plan, path); executed = true;
        }

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(BuildDelegate))]
        private static void BuildNative(ref UHPAObstacleRollCurve curve, in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve path)
            => GaitCycle.BuildObstacleRollCurveCore(ref curve, foot, limb, state, body, settings, plan, path);
    }

    public static partial class GaitCycle
    {
        internal static void BuildObstacleRollCurveCore(ref UHPAObstacleRollCurve curve, in UHPAFootGaitState foot,
            in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAObstaclePairPlan plan, in UHPAObstacleSwingCurve sourcePath)
        {
            // Copy only the accepted foot-path cache; the large gait state is always borrowed.
            var path = sourcePath;
            FixedList128Bytes<float> values = default;
            const int count = 3 * UHPASwingProfile.Samples + 2;
            float start = math.saturate(math.max(plan.StartProgress, foot.SwingProgress));
            if (start >= 1f)
            {
                values.Add(foot.ObstacleTouchdownRoll); values.Add(foot.ObstacleTouchdownRoll);
                curve.SetSamples(values, 1f); curve.Capture(plan, sourcePath, foot, s); return;
            }
            float height = s.FootLiftFraction * body.MinimumLegReach
                * (s.LiftSpeedBase + (1f - s.LiftSpeedBase) * math.min(1f, state.Froude / s.LiftFroude))
                * (state.Mode == UHPAGaitMode.Run ? s.RunLiftFactor : 1f);
            float reserve = math.radians(s.RollRateDegrees / IntegrationHz);
            quaternion inverse = math.inverse(plan.Rotation);
            for (int i = 0; i < count; i++)
            {
                float u = math.lerp(start, 1f, i / (float)(count - 1));
                float local = math.saturate((u - plan.StartProgress) / (1f - plan.StartProgress));
                float2 point = path.Evaluate(foot.Obstacle, foot.LiftoffPoint, foot.LandingTarget,
                    foot.ObstacleLeading, foot.ObstacleTrailing, s.ObstacleToeClearanceFraction * body.MinimumLegReach, u, out _);
                var sample = foot;
                sample.Planted = 0; sample.SwingProgress = u; sample.RollRadians = 0f;
                sample.ContactRotation = math.slerp(foot.LiftoffRotation, foot.LandingRotation, GaitMath.SmootherStep(u));
                sample.Normal = math.normalizesafe(math.lerp(foot.LiftoffNormal, foot.LandingNormal, GaitMath.SmootherStep(u)), foot.LiftoffNormal);
                float3 swingNormal = math.normalizesafe(math.lerp(foot.LiftoffNormal, foot.LandingNormal, point.x), foot.LiftoffNormal);
                float baseLift = height * GaitMath.SwingLift(u, s.SwingPeak);
                sample.ContactPosition = math.lerp(foot.LiftoffPoint, foot.LandingTarget, point.x)
                    + swingNormal * baseLift + new float3(0f, math.max(0f, point.y - baseLift * swingNormal.y), 0f);
                var output = FootOutput(sample, limb, body, s);
                float3 root = math.lerp(plan.StartRoot, plan.EndRoot, ObstacleRootProgress(plan, u, s.SwingPeak));
                float3 pelvis = ObstaclePairOffset(plan, u, body, s);
                quaternion pelvisRotation = math.slerp(plan.StartPelvisRotation, quaternion.identity,
                    GaitMath.SmootherStep(local / math.max(s.SwingPeak, 1e-5f)));
                var supportLeg = limb.UpperRole == body.LeftLeg.UpperRole ? body.RightLeg : body.LeftLeg;
                var support = limb.UpperRole == body.LeftLeg.UpperRole ? state.RightFoot : state.LeftFoot;
                float3 along = math.normalizesafe((foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1f, 0f, 1f));
                float supportRoll = ObstaclePairSupportRoll(plan, u, body, s);
                // Support roll and root travel share normalized crossing phase. Retiming changes
                // their speed, not their geometry; cache validity is independent of elapsed time.
                support.RollRadians = supportRoll;
                support.Pivot = GaitMath.RollPivot(support.RollRadians);
                pelvis = ObstaclePairReachHeight(plan, u, pelvis, pelvisRotation, output.Position, limb,
                    FootOutput(support, supportLeg, body, s).Position, supportLeg, root, body, s);
                float ceiling = math.min(pelvis.y, PlantedPelvisCeiling(support, supportLeg, body, s,
                    pelvis, pelvisRotation, root, plan.Rotation));
                // Accepted pair endpoints already own touchdown. Mirror only the live planted
                // support cap here; generic future anticipation would erase the clearance hump.
                float3 up = math.mul(plan.Rotation, new float3(0f, 1f, 0f));
                float movingFloor = math.dot(math.lerp(foot.LiftoffPoint, foot.LandingTarget, GaitMath.SmootherStep(u))
                    - root - math.mul(plan.Rotation, limb.ContactReference), up);
                float supportFloor = math.dot(support.ContactPosition - root - math.mul(plan.Rotation, supportLeg.ContactReference), up);
                pelvis.y = math.max(math.min(movingFloor, supportFloor) - s.MaxPelvisDropFraction * body.MinimumLegReach, ceiling);
                float3 hip = body.HipsReference + pelvis + math.mul(pelvisRotation, limb.UpperReference - body.HipsReference);
                float3 ankle = math.mul(inverse, output.Position - root);
                float side = limb.UpperRole == body.LeftLeg.UpperRole ? -1f : 1f;
                ankle.x += side * ObstacleInnerReachShift(limb, body, s, ankle - hip);
                float angle = ObstacleAnkleDorsiflexion(limb, hip, ankle, math.mul(inverse, output.Rotation),
                    ObstacleKneeBend(limb, ankle - hip, pelvisRotation));
                // Start at the accepted pitch rather than the ordinary gait's nominal toe-off:
                // the planted obstacle heel rise can already exceed that nominal angle.
                float rollProgress = math.saturate((u - start) / (1f - start));
                float desired = math.lerp(foot.RollRadians, foot.ObstacleTouchdownRoll, GaitMath.SmootherStep(rollProgress));
                desired = math.lerp(desired, math.radians(s.ObstacleToeUpDegrees), GaitMath.SwingLift(rollProgress, s.SwingPeak));
                float minimum = -math.radians(s.AnklePlantarflexionDegrees) + reserve - angle;
                float maximum = math.radians(s.AnkleDorsiflexionDegrees) - reserve - angle;
                values.Add(i == 0 ? foot.RollRadians : i == count - 1 ? foot.ObstacleTouchdownRoll
                    : math.clamp(desired, math.min(minimum, maximum), math.max(minimum, maximum)));
            }
            curve.SetSamples(values, start);
            float3 travel = math.normalizesafe((plan.Far - plan.Near) * new float3(1f, 0f, 1f));
            bool trailing = math.dot(plan.SupportPosition - plan.Far, travel) > 0f;
            float supportEnd = ObstaclePairSupportRoll(plan, 1f, body, s);
            float speed = state.PreviousInput.ObstacleDesiredSpeed > 0f ? state.PreviousInput.ObstacleDesiredSpeed
                : math.max(math.length(state.SmoothedVelocity), s.WalkStrideMinFraction * body.MinimumLegReach * s.WalkFrequencyMin);
            curve.BuildTiming(foot.SwingSeconds, math.radians(s.RollRateDegrees), plan.StartProgress,
                plan.SupportRoll, supportEnd, math.distance(plan.StartRoot.xz, plan.EndRoot.xz), speed, trailing, s.SwingPeak);
            curve.Capture(plan, sourcePath, foot, s);
        }
    }
}
