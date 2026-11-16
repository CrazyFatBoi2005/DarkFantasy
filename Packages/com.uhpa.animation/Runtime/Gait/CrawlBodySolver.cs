using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>
    /// Whole-body crawl pose: pelvis position and full orientation (6 DOF) solved together against
    /// all four supports, instead of per-limb rules. Levenberg-Marquardt on a small residual set:
    /// planted knees at exact thigh length, free palms at a slightly bent arm, and soft priors
    /// toward the nominal crawl posture. Supports in swing fade out towards mid-swing and back in
    /// for landing, and every frame starts from the previous solution, so the result is
    /// continuous without extra smoothing. Allocation-free; Burst-compatible data only.
    /// </summary>
    public static class CrawlBodySolver
    {
        public const float NominalPitchDegrees = 72f;
        // Median stance elbow angle in hands-and-knees crawling: 151 deg (Righetti et al. 2015,
        // Front. Neurol. 6:17). Distances follow from each body's own segment lengths.
        public const float StanceElbowDegrees = 151f;

        static float ArmDistance(in UHPALimbData arm, float elbowInteriorRadians)
            => math.sqrt(math.max(0f, arm.UpperLength * arm.UpperLength + arm.LowerLength * arm.LowerLength
                - 2f * arm.UpperLength * arm.LowerLength * math.cos(elbowInteriorRadians)));

        /// <summary>Shoulder-wrist distance at the measured stance elbow angle.</summary>
        public static float PreferredArmDistance(in UHPALimbData arm) => ArmDistance(arm, math.radians(StanceElbowDegrees));

        /// <summary>Shoulder-wrist distance at the profile's elbow extension limit (minimum flexion).</summary>
        public static float MaximumArmDistance(in UHPALimbData arm)
            => ArmDistance(arm, math.PI - math.clamp(arm.FlexionLimitsRadians.x, 0f, math.PI));
        public const float NominalThighDegrees = 10f;
        /// <summary>
        /// Contact weight of the palm reach bound: the palm's load-free contact weight (CrawlCycle.SupportWeight),
        /// times how far the other supports (knees, the other palm; planted or landing) lie off the palm's surface plane beyond
        /// a raised edge, ramping to full over a second edge depth, or while the stride is shortened by a flight. On flat ground and slopes the knees lie in that plane and the bound keeps its
        /// load weight only (applied by contact there it moved Watcher's flat crawl entry, arms past the limit at
        /// touchdown, enough to put a shin 3 mm under the floor); on a flight the treads are a step apart.
        /// </summary>
        // Where a support rests or is about to: its anchor, or its landing target in swing (a palm swinging up a
        // step already tips the trunk towards it, CrawlBodySolver.Incline).
        private static float3 Rest(in UHPAFootGaitState s) => s.Planted != 0 ? s.LastPlantPosition : s.LandingTarget;

        public static float StepReach(in UHPACrawlState state, in UHPAFootGaitState palm, in UHPAFootGaitState otherPalm,
            bool otherPalmFree, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            float3 n = math.normalizesafe(palm.Normal, new float3(0, 1, 0));
            float3 p = CrawlCycle.SupportBase(palm);
            float offset = 0f;
            offset = math.max(offset, math.abs(math.dot(Rest(state.LeftKnee) - p, n)));
            offset = math.max(offset, math.abs(math.dot(Rest(state.RightKnee) - p, n)));
            if (otherPalmFree) offset = math.max(offset, math.abs(math.dot(Rest(otherPalm) - p, n)));
            float edge = math.max(CrawlContact.RaisedEdge(body.LeftLeg), 1e-4f);
            float step = math.saturate((offset - edge) / edge);
            // Just past a flight every support may rest on the landing while the arm is still stretched from the
            // climb: the stride stays shortened for a while (CrawlCycle.AdaptStride), so the bound holds until it
            // has recovered a quarter of the way back to the profile stride (continuous; 0 off stairs).
            float nominal = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            float flight = math.saturate((nominal - state.Stride) / (.25f * nominal));
            return CrawlCycle.SupportWeight(palm) * math.max(step, flight);
        }
        private const int Parameters = 6, Residuals = 20;
        private const float Step = 1e-4f;
        private const float KneeStiffness = 5f;
        // Solver weights, relative to a 1 m knee-length mismatch (residual units are metres).
        private const float PelvisPitchStiffness = .5f, PelvisTwistStiffness = 0.8f;
        private const float TemporalPosition = 1.5f, TemporalRotation = 4f;

        /// <summary>Pitch at which the crawl shoulder offsets were baked (UHPABodyData).</summary>
        public static quaternion Baked => quaternion.RotateX(math.radians(NominalPitchDegrees));

        public static quaternion Nominal(float pitchRadians) => quaternion.RotateX(pitchRadians);

        public static quaternion Rotation(float pitchRadians, float3 rotationVector)
            => Rotation(quaternion.identity, pitchRadians, rotationVector);

        public static quaternion Rotation(quaternion incline, float pitchRadians, float3 rotationVector)
        {
            float angle = math.length(rotationVector);
            quaternion nominal = math.mul(incline, Nominal(pitchRadians));
            return angle < 1e-7f ? nominal : math.mul(nominal, quaternion.AxisAngle(rotationVector / angle, angle));
        }

        /// <summary>
        /// Root-frame rotation from level ground onto the plane the supports rest on. Palms and knees both
        /// rest on the incline, so with unchanged limb lengths the trunk lies parallel to it: the nominal
        /// crawl posture is defined relative to the support plane, not to gravity. Pitch comes from the
        /// palm midpoint against the knee midpoint, roll from the right supports against the left ones,
        /// all at their ground-level base points (planted anchors, swing paths without lift), which move
        /// continuously; the controller's ground normal is not used, as it jumps at stair ends and edges.
        /// On flat ground every support is level and the incline is the identity.
        /// </summary>
        public static quaternion Incline(in UHPACrawlState state, in UHPAGaitInput input)
        {
            quaternion inverseRoot = math.inverse(input.RootRotation);
            float3 lp = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftPalm) - input.RootPosition);
            float3 rp = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightPalm) - input.RootPosition);
            float3 lk = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftKnee) - input.RootPosition);
            float3 rk = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightKnee) - input.RootPosition);
            // Weighted by load (CrawlCycle.SupportWeight, 1 planted, 0 at mid-swing): a palm swinging two treads
            // up does not tip the trunk away from the palm still planted below until it lands.
            // A held hand is no support.
            float wlp = 1e-3f + (input.LeftHandHeld != 0 ? 0f : CrawlCycle.SupportWeight(state.LeftPalm));
            float wrp = 1e-3f + (input.RightHandHeld != 0 ? 0f : CrawlCycle.SupportWeight(state.RightPalm));
            float wlk = 1e-3f + (input.LeftLegMissing != 0 ? 0f : CrawlCycle.SupportWeight(state.LeftKnee)), wrk = 1e-3f + (input.RightLegMissing != 0 ? 0f : CrawlCycle.SupportWeight(state.RightKnee));
            float3 front = (wlp * lp + wrp * rp) / (wlp + wrp), rear = (wlk * lk + wrk * rk) / (wlk + wrk);
            float3 rightSide = (wrp * rp + wrk * rk) / (wrp + wrk), leftSide = (wlp * lp + wlk * lk) / (wlp + wlk);
            float3 along = front - rear, across = rightSide - leftSide;
            if (state.Initialized == 0 || along.z < 1e-4f || across.x < 1e-4f) return quaternion.identity;
            float3 forward = math.normalize(new float3(0f, along.y, along.z));
            float3 right = math.normalize(new float3(across.x, across.y, 0f));
            float3 normal = math.normalizesafe(math.cross(forward, right), new float3(0, 1, 0));
            return UHPA.Animation.BurstTwoSegmentSolver.FromToRotation(new float3(0, 1, 0), normal);
        }

        /// <summary>
        /// Body-specific trunk pitch: the shoulders sit at a height from which the arm reaches its palm
        /// over the whole stance (palm travel = palm duty x stride relative to the shoulder) at the
        /// stance arm length (151 deg elbow, Righetti et al. 2015) at touchdown and liftoff. One
        /// pitch for every body put Watcher's shoulders at its full reach even over a vertical arm, so
        /// the whole-body solve kept re-pitching the trunk (visible chest and head jerks).
        /// </summary>
        public static float NominalPitch(in UHPABodyData body, in UHPAGaitSettings settings, float stride)
        {
            float halfTravel = .5f * CrawlCycle.PalmDuty * stride;
            float target = float.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                var arm = side == 0 ? body.LeftArm : body.RightArm;
                // Plan at the comfortable stance arm (151 deg elbow) at both ends of the stance; the
                // extension limit stays the hard bound for disturbances. Planning to the limit put the
                // arm at 95-99% of its reach at every touchdown, so tiny bobs re-planned the palm (an
                // extra hand step per cycle).
                float preferred = PreferredArmDistance(arm);
                float height = math.sqrt(math.max(0f, preferred * preferred - halfTravel * halfTravel));
                target = math.min(target, height + CrawlContact.PalmDepth(arm, body, settings));
            }
            // Shoulder height falls monotonically as the trunk pitches from upright towards horizontal.
            float low = math.radians(NominalPitchDegrees), high = math.radians(100f);
            if (ShoulderHeight(body, low) <= target) return low;
            for (int i = 0; i < 24; i++)
            {
                float mid = .5f * (low + high);
                if (ShoulderHeight(body, mid) > target) low = mid; else high = mid;
            }
            return .5f * (low + high);
        }

        private static float ShoulderHeight(in UHPABodyData body, float pitch)
        {
            quaternion q = Nominal(pitch);
            float y = DesiredOffsetY(body, 0f, pitch) + body.HipsReference.y;
            return y + math.max(math.rotate(q, ShoulderLocal(body, true)).y, math.rotate(q, ShoulderLocal(body, false)).y);
        }

        /// <summary>Shoulder joint in the pelvis frame (torso lean included, as the job applies it).</summary>
        public static float3 ShoulderLocal(in UHPABodyData body, bool left)
            => math.rotate(math.inverse(Baked), left ? body.CrawlLeftShoulderOffset : body.CrawlRightShoulderOffset);

        public static float3 HipLocal(in UHPALimbData leg, in UHPABodyData body) => leg.UpperReference - body.HipsReference;

        /// <summary>Pelvis offset that puts the hip joints above the knee plane with thighs near vertical.</summary>
        public static float DesiredOffsetY(in UHPABodyData body, float kneePlaneY, float pitch)
            => .5f * (LegOffsetY(body.LeftLeg, body, kneePlaneY, pitch) + LegOffsetY(body.RightLeg, body, kneePlaneY, pitch));

        private static float LegOffsetY(in UHPALimbData leg, in UHPABodyData body, float kneePlaneY, float pitch)
            => kneePlaneY + leg.MiddleContactDepth
                + math.cos(math.radians(NominalThighDegrees)) * leg.UpperLength
                - math.rotate(Nominal(pitch), HipLocal(leg, body)).y - body.HipsReference.y;

        public static void Solve(ref UHPACrawlState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, out float3 offset, out quaternion rotation)
        {
            quaternion inverseRoot = math.inverse(input.RootRotation);
            float3 normal = math.normalizesafe(math.rotate(inverseRoot, input.GroundNormal), new float3(0, 1, 0));
            // Each knee joint sits above its own surface (a tread is level while the stair plane is not).
            float3 leftKneeNormal = math.normalizesafe(math.rotate(inverseRoot, state.LeftKnee.Normal), normal);
            float3 rightKneeNormal = math.normalizesafe(math.rotate(inverseRoot, state.RightKnee.Normal), normal);
            var problem = new Problem
            {
                Body = body,
                // Knee joints where the IK puts them: contact + depth + the scheduled roll along the ground.
                LeftKnee = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftKnee) - input.RootPosition) + leftKneeNormal * body.LeftLeg.MiddleContactDepth
                    + CrawlCycle.KneeRollOffset(state, state.LeftKnee, body.LeftLeg, input),
                RightKnee = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightKnee) - input.RootPosition) + rightKneeNormal * body.RightLeg.MiddleContactDepth
                    + CrawlCycle.KneeRollOffset(state, state.RightKnee, body.RightLeg, input),
                LeftWrist = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftPalm) - input.RootPosition) + normal * CrawlContact.PalmDepth(body.LeftArm, body, settings),
                RightWrist = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightPalm) - input.RootPosition) + normal * CrawlContact.PalmDepth(body.RightArm, body, settings),
                // Swinging knees at their lifted path point (joint height): the thigh must be able to
                // carry them over the floor, which bounds the pelvis from below during swing.
                LeftSwingKnee = math.rotate(inverseRoot, state.LeftKnee.ContactPosition - input.RootPosition) + normal * body.LeftLeg.MiddleContactDepth,
                RightSwingKnee = math.rotate(inverseRoot, state.RightKnee.ContactPosition - input.RootPosition) + normal * body.RightLeg.MiddleContactDepth,
                // Every support counts fully at its continuously moving base point (planted anchor, or
                // the liftoff-to-landing path during swing). Fading a swinging support out and back in
                // made the trunk chase the changing support set (pelvis, chest and head re-pitching
                // whenever a diagonal pair swung). Landings are planned reachable from the nominal body.
                LeftKneeWeight = input.LeftLegMissing != 0 ? 0f : 1f,
                RightKneeWeight = input.RightLegMissing != 0 ? 0f : 1f,
                // A palm carries load like a stance ground reaction: a half-sine over its stance (sine-wave
                // force model, Morin et al. 2005), squared for a smooth start, zero in swing. With full weight
                // the trunk followed the swinging hand's path; with a swing fade-in the trunk re-pitched to
                // each new palm within a quarter cycle (Watcher pitch jerks).
                LeftPalmWeight = input.LeftHandHeld != 0 ? 0f : CrawlCycle.StanceLoad(state.LeftPalm, CrawlCycle.Duty(false, true)),
                RightPalmWeight = input.RightHandHeld != 0 ? 0f : CrawlCycle.StanceLoad(state.RightPalm, CrawlCycle.Duty(false, true)),
                // Where a palm and the knees rest on surfaces a step apart, the extension limit holds whenever the
                // palm bears on the ground, not only at its load peak: the load half-sine is zero at touchdown and
                // liftoff, which is where a flight's start and end left the arm unconstrained (stairs: 1.18-1.41
                // of its limit). See StepReach.
                LeftPalmReach = input.LeftHandHeld != 0 ? 0f : StepReach(state, state.LeftPalm, state.RightPalm, input.RightHandHeld == 0, body, settings),
                RightPalmReach = input.RightHandHeld != 0 ? 0f : StepReach(state, state.RightPalm, state.LeftPalm, input.LeftHandHeld == 0, body, settings),
                Scale = math.max(body.MinimumLegReach, 1e-4f),
            };
            float kneePlane = .5f * (problem.LeftKnee.y - body.LeftLeg.MiddleContactDepth + problem.RightKnee.y - body.RightLeg.MiddleContactDepth);
            // A lost leg is no support: the plane is the remaining knee's (or the root plane with both gone).
            if (input.LeftLegMissing != 0 && input.RightLegMissing == 0) kneePlane = problem.RightKnee.y - body.RightLeg.MiddleContactDepth;
            else if (input.RightLegMissing != 0 && input.LeftLegMissing == 0) kneePlane = problem.LeftKnee.y - body.LeftLeg.MiddleContactDepth;
            else if (input.LeftLegMissing != 0) kneePlane = math.dot(input.GroundPoint - input.RootPosition, input.GroundNormal);
            problem.Pitch = state.NominalPitch;
            problem.Incline = Incline(state, input);
            problem.Desired = new float3(0f, DesiredOffsetY(body, kneePlane, state.NominalPitch), 0f);
            // Temporal damping toward the previous solution (damped least squares across frames):
            // warm start alone does not stop the pelvis from snapping between near-equal optima.
            problem.HasPrevious = state.BodySolved;
            problem.PreviousOffset = state.BodyOffset;
            problem.PreviousRotation = state.BodyRotation;
            problem.TemporalWeight = math.saturate(input.DeltaTime > 0f ? (1f / 60f) / input.DeltaTime : 1f);

            var x = new FixedList64Bytes<float>();
            float3 o = state.BodySolved != 0 ? state.BodyOffset : problem.Desired;
            // The trunk travels with the controller-driven root; the pelvis does not chase the momentary
            // support set fore-aft or sideways (that made it surge ~10 cm within a few frames whenever a
            // diagonal pair swung). Supports are planned reachable from this nominal pelvis, and the
            // rolling knees and arm IK absorb the rest. Height and orientation still adapt.
            o.x = problem.Desired.x; o.z = problem.Desired.z;
            float3 w = state.BodySolved != 0 ? state.BodyRotation : float3.zero;
            x.Add(o.x); x.Add(o.y); x.Add(o.z); x.Add(w.x); x.Add(w.y); x.Add(w.z);
            Minimize(ref problem, ref x);
            offset = new float3(x[0], x[1], x[2]);
            float3 rv = new float3(x[3], x[4], x[5]);
            if (!math.all(math.isfinite(offset)) || !math.all(math.isfinite(rv)))
            {
                offset = problem.Desired; rv = float3.zero;
                state.BodySolved = 0;
            }
            else state.BodySolved = 1;
            state.BodyOffset = offset;
            state.BodyRotation = rv;
            rotation = Rotation(problem.Incline, state.NominalPitch, rv);
        }

        // Levenberg-Marquardt with gain-ratio step acceptance (Madsen, Nielsen & Tingleff 2004, "Methods
        // for Non-Linear Least Squares Problems", Alg. 3.16, with their default tau and nu). A step is
        // kept only if it lowers the cost, so the iterate cannot overshoot and settle on alternating
        // sides of the minimum from frame to frame (plain fixed-count Gauss-Newton did, visibly).
        private const int MaxIterations = 20;
        private const float Tau = 1e-3f;

        private static void Minimize(ref Problem problem, ref FixedList64Bytes<float> x)
        {
            // Residual buffers: FixedList128Bytes holds 31 floats (Residuals must stay below that).
            var r = new FixedList128Bytes<float>();
            var shifted = new FixedList128Bytes<float>();
            var jacobian = new FixedList512Bytes<float>(); // 127 floats >= Residuals * Parameters
            var hessian = new FixedList512Bytes<float>();
            var system = new FixedList512Bytes<float>();
            var gradient = new FixedList64Bytes<float>();
            var step = new FixedList64Bytes<float>();
            var candidate = new FixedList64Bytes<float>();
            problem.Evaluate(x, ref r);
            float cost = Cost(r);
            float mu = -1f, nu = 2f;
            // Convergence tolerances relative to body size (metres) and to the cost gradient.
            float stepTolerance = 1e-6f * problem.Scale;
            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                Linearize(ref problem, x, r, ref shifted, ref jacobian, ref hessian, ref gradient);
                if (mu < 0f)
                {
                    float largest = 0f;
                    for (int p = 0; p < Parameters; p++) largest = math.max(largest, hessian[p * Parameters + p]);
                    mu = Tau * largest;
                }
                bool accepted = false;
                while (!accepted)
                {
                    system.Clear(); step.Clear();
                    for (int k = 0; k < Parameters * Parameters; k++) system.Add(hessian[k]);
                    for (int p = 0; p < Parameters; p++) { system[p * Parameters + p] += mu; step.Add(gradient[p]); }
                    if (!SolveLinear(ref system, ref step, Parameters)) return;
                    float length = 0f;
                    for (int p = 0; p < Parameters; p++) length += step[p] * step[p];
                    if (math.sqrt(length) < stepTolerance) return;
                    candidate = x;
                    for (int p = 0; p < Parameters; p++) candidate[p] = candidate[p] + step[p];
                    problem.Evaluate(candidate, ref shifted);
                    float trial = Cost(shifted);
                    // Gain ratio: actual over predicted decrease, predicted = h'(mu h + g) / 2.
                    float predicted = 0f;
                    for (int p = 0; p < Parameters; p++) predicted += step[p] * (mu * step[p] + gradient[p]);
                    float rho = predicted > 0f ? (cost - trial) / (.5f * predicted) : -1f;
                    if (rho > 0f && math.all(math.isfinite(new float3(trial, candidate[0], candidate[3]))))
                    {
                        x = candidate; r = shifted; cost = trial;
                        float t = 2f * rho - 1f;
                        mu *= math.max(1f / 3f, 1f - t * t * t);
                        nu = 2f;
                        accepted = true;
                    }
                    else
                    {
                        mu *= nu; nu *= 2f;
                        if (!math.isfinite(mu) || mu > 1e12f) return;
                    }
                }
            }
        }

        private static bool Locked(int parameter) => parameter == 0 || parameter == 2;

        private static float Cost(in FixedList128Bytes<float> r)
        {
            float sum = 0f;
            for (int k = 0; k < r.Length; k++) sum += r[k] * r[k];
            return .5f * sum;
        }

        // Forward-difference Jacobian; returns J'J and the descent direction -J'r.
        private static void Linearize(ref Problem problem, in FixedList64Bytes<float> x, in FixedList128Bytes<float> r,
            ref FixedList128Bytes<float> shifted, ref FixedList512Bytes<float> jacobian,
            ref FixedList512Bytes<float> hessian, ref FixedList64Bytes<float> gradient)
        {
            jacobian.Clear();
            for (int k = 0; k < Residuals * Parameters; k++) jacobian.Add(0f);
            for (int p = 0; p < Parameters; p++)
            {
                if (Locked(p)) continue;  // horizontal pelvis follows the root (zero column, zero step)
                var probe = x; probe[p] = probe[p] + Step;
                problem.Evaluate(probe, ref shifted);
                for (int k = 0; k < Residuals; k++) jacobian[k * Parameters + p] = (shifted[k] - r[k]) / Step;
            }
            hessian.Clear(); gradient.Clear();
            for (int a = 0; a < Parameters; a++)
            {
                float g = 0f;
                for (int k = 0; k < Residuals; k++) g += jacobian[k * Parameters + a] * r[k];
                gradient.Add(-g);
                for (int b = 0; b < Parameters; b++)
                {
                    float sum = 0f;
                    for (int k = 0; k < Residuals; k++) sum += jacobian[k * Parameters + a] * jacobian[k * Parameters + b];
                    hessian.Add(sum);
                }
            }
        }

        private struct Problem
        {
            public UHPABodyData Body;
            public float3 LeftKnee, RightKnee, LeftSwingKnee, RightSwingKnee, LeftWrist, RightWrist, Desired;
            public float LeftKneeWeight, RightKneeWeight, LeftPalmWeight, RightPalmWeight, LeftPalmReach, RightPalmReach, Scale;
            public byte HasPrevious;
            public float3 PreviousOffset, PreviousRotation;
            public float TemporalWeight;
            public float Pitch;
            public quaternion Incline;

            // Takes over exactly as the knee stops carrying load (1 - support weight), so liftoff does
            // not switch a full-stiffness bound on in one frame.
            private float Clearance(float3 hips, quaternion q, in UHPALimbData leg, float3 joint, float plantedWeight)
                => (1f - plantedWeight) * KneeStiffness
                    * math.max(0f, leg.UpperLength - math.distance(hips + math.rotate(q, HipLocal(leg, Body)), joint));

            public void Evaluate(in FixedList64Bytes<float> x, ref FixedList128Bytes<float> r)
            {
                r.Clear();
                float3 o = new float3(x[0], x[1], x[2]);
                float3 rv = new float3(x[3], x[4], x[5]);
                quaternion q = Rotation(Incline, Pitch, rv);
                float3 hips = Body.HipsReference + o;
                r.Add(LeftKneeWeight * Knee(hips, q, Body.LeftLeg, LeftKnee));
                r.Add(RightKneeWeight * Knee(hips, q, Body.RightLeg, RightKnee));
                // Airborne knees: the hip may not come closer than a thigh length to the swing path
                // point, or the rigid thigh would drive the knee through the floor.
                r.Add(Clearance(hips, q, Body.LeftLeg, LeftSwingKnee, LeftKneeWeight));
                r.Add(Clearance(hips, q, Body.RightLeg, RightSwingKnee, RightKneeWeight));
                float3 leftShoulder = hips + math.rotate(q, ShoulderLocal(Body, true));
                float3 rightShoulder = hips + math.rotate(q, ShoulderLocal(Body, false));
                r.Add(LeftPalmWeight * (Palm(leftShoulder, LeftWrist, Body.LeftArm) + Overreach(leftShoulder, LeftWrist, Body.LeftArm, 1f)));
                r.Add(RightPalmWeight * (Palm(rightShoulder, RightWrist, Body.RightArm) + Overreach(rightShoulder, RightWrist, Body.RightArm, 1f)));
                r.Add(LeftPalmReach * Overreach(leftShoulder, LeftWrist, Body.LeftArm, 1f));
                r.Add(RightPalmReach * Overreach(rightShoulder, RightWrist, Body.RightArm, 1f));
                // Posture priors: stay over the root, near the nominal height, little roll/yaw.
                float3 d = o - Desired;
                r.Add(.4f * d.x); r.Add(.15f * d.y); r.Add(.4f * d.z);
                // Pelvis orientation is stiff (Epic FBIK pelvis stiffness ~0.8): pitch may follow the
                // supports, yaw and roll stay near neutral so the torso does not wobble.
                r.Add(PelvisPitchStiffness * Scale * rv.x); r.Add(PelvisTwistStiffness * Scale * rv.y); r.Add(PelvisTwistStiffness * Scale * rv.z);
                float temporal = HasPrevious != 0 ? TemporalWeight : 0f;
                float3 dOffset = o - PreviousOffset, dRotation = rv - PreviousRotation;
                r.Add(temporal * TemporalPosition * dOffset.x); r.Add(temporal * TemporalPosition * dOffset.y); r.Add(temporal * TemporalPosition * dOffset.z);
                r.Add(temporal * TemporalRotation * Scale * dRotation.x); r.Add(temporal * TemporalRotation * Scale * dRotation.y); r.Add(temporal * TemporalRotation * Scale * dRotation.z);
            }

            // Planted knees are near-hard constraints (a rigid thigh on a fixed knee); posture priors
            // and palm preferences are soft, so the knees win wherever they conflict.
            private float Knee(float3 hips, quaternion q, in UHPALimbData leg, float3 joint)
                => KneeStiffness * (math.distance(hips + math.rotate(q, HipLocal(leg, Body)), joint) - leg.UpperLength);

            // Soft pull to the stance elbow angle, weighted by the palm's load.
            private static float Palm(float3 shoulder, float3 wrist, in UHPALimbData arm)
                => .5f * (math.distance(shoulder, wrist) - PreferredArmDistance(arm));

            // Past the anatomical extension limit (times scale) the arm acts like the knee (near-hard), so the
            // body moves instead of the hand leaving reach.
            private static float Overreach(float3 shoulder, float3 wrist, in UHPALimbData arm, float scale)
                => KneeStiffness * 2f * math.max(0f, math.distance(shoulder, wrist) - scale * MaximumArmDistance(arm));
        }

        // Gaussian elimination with partial pivoting on a dense n x n system (row-major in m); the KKT
        // matrix is indefinite, which partial pivoting handles for these small, well-scaled systems.
        private static bool SolveLinear(ref FixedList512Bytes<float> m, ref FixedList64Bytes<float> b, int n)
        {
            for (int c = 0; c < n; c++)
            {
                int pivot = c; float best = math.abs(m[c * n + c]);
                for (int row = c + 1; row < n; row++) { float v = math.abs(m[row * n + c]); if (v > best) { best = v; pivot = row; } }
                if (best < 1e-12f) return false;
                if (pivot != c)
                {
                    for (int k = 0; k < n; k++) { float t = m[c * n + k]; m[c * n + k] = m[pivot * n + k]; m[pivot * n + k] = t; }
                    float tb = b[c]; b[c] = b[pivot]; b[pivot] = tb;
                }
                for (int row = c + 1; row < n; row++)
                {
                    float f = m[row * n + c] / m[c * n + c];
                    for (int k = c; k < n; k++) m[row * n + k] = m[row * n + k] - f * m[c * n + k];
                    b[row] = b[row] - f * b[c];
                }
            }
            for (int row = n - 1; row >= 0; row--)
            {
                float sum = b[row];
                for (int k = row + 1; k < n; k++) sum -= m[row * n + k] * b[k];
                b[row] = sum / m[row * n + row];
            }
            return true;
        }
    }
}
