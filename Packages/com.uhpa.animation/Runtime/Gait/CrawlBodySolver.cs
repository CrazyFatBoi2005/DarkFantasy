using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>
    /// Whole-body crawl pose: pelvis position and full orientation (6 DOF) solved together against
    /// all four supports, instead of per-limb rules. Damped Gauss-Newton on a small residual set:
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
        private const int Parameters = 6, Residuals = 18, Iterations = 6;
        private const float Step = 1e-4f;
        private const float KneeStiffness = 5f;
        // Solver weights, relative to a 1 m knee-length mismatch (residual units are metres).
        private const float PelvisPitchStiffness = .5f, PelvisTwistStiffness = 0.8f;
        private const float TemporalPosition = 1.5f, TemporalRotation = 4f;

        public static quaternion Nominal => quaternion.RotateX(math.radians(NominalPitchDegrees));

        public static quaternion Rotation(float3 rotationVector)
        {
            float angle = math.length(rotationVector);
            return angle < 1e-7f ? Nominal
                : math.mul(Nominal, quaternion.AxisAngle(rotationVector / angle, angle));
        }

        /// <summary>Shoulder joint in the pelvis frame (torso lean included, as the job applies it).</summary>
        public static float3 ShoulderLocal(in UHPABodyData body, bool left)
            => math.rotate(math.inverse(Nominal), left ? body.CrawlLeftShoulderOffset : body.CrawlRightShoulderOffset);

        public static float3 HipLocal(in UHPALimbData leg, in UHPABodyData body) => leg.UpperReference - body.HipsReference;

        /// <summary>Pelvis offset that puts the hip joints above the knee plane with thighs near vertical.</summary>
        public static float DesiredOffsetY(in UHPABodyData body, float kneePlaneY)
            => .5f * (LegOffsetY(body.LeftLeg, body, kneePlaneY) + LegOffsetY(body.RightLeg, body, kneePlaneY));

        private static float LegOffsetY(in UHPALimbData leg, in UHPABodyData body, float kneePlaneY)
            => kneePlaneY + leg.MiddleContactDepth
                + math.cos(math.radians(NominalThighDegrees)) * leg.UpperLength
                - math.rotate(Nominal, HipLocal(leg, body)).y - body.HipsReference.y;

        public static void Solve(ref UHPACrawlState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, out float3 offset, out quaternion rotation)
        {
            quaternion inverseRoot = math.inverse(input.RootRotation);
            float3 normal = math.normalizesafe(math.rotate(inverseRoot, input.GroundNormal), new float3(0, 1, 0));
            var problem = new Problem
            {
                Body = body,
                LeftKnee = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftKnee) - input.RootPosition) + normal * body.LeftLeg.MiddleContactDepth,
                RightKnee = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightKnee) - input.RootPosition) + normal * body.RightLeg.MiddleContactDepth,
                LeftWrist = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.LeftPalm) - input.RootPosition) + normal * CrawlContact.PalmDepth(body.LeftArm, body, settings),
                RightWrist = math.rotate(inverseRoot, CrawlCycle.SupportBase(state.RightPalm) - input.RootPosition) + normal * CrawlContact.PalmDepth(body.RightArm, body, settings),
                // Swinging knees at their lifted path point (joint height): the thigh must be able to
                // carry them over the floor, which bounds the pelvis from below during swing.
                LeftSwingKnee = math.rotate(inverseRoot, state.LeftKnee.ContactPosition - input.RootPosition) + normal * body.LeftLeg.MiddleContactDepth,
                RightSwingKnee = math.rotate(inverseRoot, state.RightKnee.ContactPosition - input.RootPosition) + normal * body.RightLeg.MiddleContactDepth,
                LeftKneeWeight = CrawlCycle.SupportWeight(state.LeftKnee),
                RightKneeWeight = CrawlCycle.SupportWeight(state.RightKnee),
                LeftPalmWeight = input.LeftHandHeld != 0 ? 0f : CrawlCycle.SupportWeight(state.LeftPalm),
                RightPalmWeight = input.RightHandHeld != 0 ? 0f : CrawlCycle.SupportWeight(state.RightPalm),
                Scale = math.max(body.MinimumLegReach, 1e-4f),
            };
            float kneePlane = .5f * (problem.LeftKnee.y - body.LeftLeg.MiddleContactDepth + problem.RightKnee.y - body.RightLeg.MiddleContactDepth);
            problem.Desired = new float3(0f, DesiredOffsetY(body, kneePlane), 0f);
            // Temporal damping toward the previous solution (damped least squares across frames):
            // warm start alone does not stop the pelvis from snapping between near-equal optima.
            problem.HasPrevious = state.BodySolved;
            problem.PreviousOffset = state.BodyOffset;
            problem.PreviousRotation = state.BodyRotation;
            problem.TemporalWeight = math.saturate(input.DeltaTime > 0f ? (1f / 60f) / input.DeltaTime : 1f);

            var x = new FixedList64Bytes<float>();
            float3 o = state.BodySolved != 0 ? state.BodyOffset : problem.Desired;
            float3 w = state.BodySolved != 0 ? state.BodyRotation : float3.zero;
            x.Add(o.x); x.Add(o.y); x.Add(o.z); x.Add(w.x); x.Add(w.y); x.Add(w.z);

            // Residual buffers: FixedList128Bytes holds 31 floats (Residuals must stay below that).
            var r = new FixedList128Bytes<float>();
            var shifted = new FixedList128Bytes<float>();
            var jacobian = new FixedList512Bytes<float>(); // 127 floats >= Residuals * Parameters
            var normalMatrix = new FixedList512Bytes<float>();
            var gradient = new FixedList64Bytes<float>();
            for (int iteration = 0; iteration < Iterations; iteration++)
            {
                problem.Evaluate(x, ref r);
                jacobian.Clear();
                for (int k = 0; k < Residuals * Parameters; k++) jacobian.Add(0f);
                for (int p = 0; p < Parameters; p++)
                {
                    var probe = x; probe[p] = probe[p] + Step;
                    problem.Evaluate(probe, ref shifted);
                    for (int k = 0; k < Residuals; k++) jacobian[k * Parameters + p] = (shifted[k] - r[k]) / Step;
                }
                normalMatrix.Clear(); gradient.Clear();
                for (int a = 0; a < Parameters; a++)
                {
                    float g = 0f;
                    for (int k = 0; k < Residuals; k++) g += jacobian[k * Parameters + a] * r[k];
                    gradient.Add(-g);
                    for (int b = 0; b < Parameters; b++)
                    {
                        float sum = 0f;
                        for (int k = 0; k < Residuals; k++) sum += jacobian[k * Parameters + a] * jacobian[k * Parameters + b];
                        normalMatrix.Add(sum + (a == b ? 1e-6f : 0f));
                    }
                }
                if (!SolveLinear(ref normalMatrix, ref gradient, Parameters)) break;
                for (int p = 0; p < Parameters; p++)
                {
                    // Cap each step (metres / radians, scaled) so a poor warm start cannot jump.
                    float limit = p < 3 ? .1f * problem.Scale : .2f;
                    x[p] = x[p] + math.clamp(gradient[p], -limit, limit);
                }
            }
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
            rotation = Rotation(rv);
        }

        private struct Problem
        {
            public UHPABodyData Body;
            public float3 LeftKnee, RightKnee, LeftSwingKnee, RightSwingKnee, LeftWrist, RightWrist, Desired;
            public float LeftKneeWeight, RightKneeWeight, LeftPalmWeight, RightPalmWeight, Scale;
            public byte HasPrevious;
            public float3 PreviousOffset, PreviousRotation;
            public float TemporalWeight;

            private float Clearance(float3 hips, quaternion q, in UHPALimbData leg, float3 joint, float plantedWeight)
                => (plantedWeight < 1f ? KneeStiffness : 0f)
                    * math.max(0f, leg.UpperLength - math.distance(hips + math.rotate(q, HipLocal(leg, Body)), joint));

            public void Evaluate(in FixedList64Bytes<float> x, ref FixedList128Bytes<float> r)
            {
                r.Clear();
                float3 o = new float3(x[0], x[1], x[2]);
                float3 rv = new float3(x[3], x[4], x[5]);
                quaternion q = Rotation(rv);
                float3 hips = Body.HipsReference + o;
                r.Add(LeftKneeWeight * Knee(hips, q, Body.LeftLeg, LeftKnee));
                r.Add(RightKneeWeight * Knee(hips, q, Body.RightLeg, RightKnee));
                // Airborne knees: the hip may not come closer than a thigh length to the swing path
                // point, or the rigid thigh would drive the knee through the floor.
                r.Add(Clearance(hips, q, Body.LeftLeg, LeftSwingKnee, LeftKneeWeight));
                r.Add(Clearance(hips, q, Body.RightLeg, RightSwingKnee, RightKneeWeight));
                r.Add(LeftPalmWeight * Palm(hips + math.rotate(q, ShoulderLocal(Body, true)), LeftWrist, Body.LeftArm));
                r.Add(RightPalmWeight * Palm(hips + math.rotate(q, ShoulderLocal(Body, false)), RightWrist, Body.RightArm));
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

            // Soft pull to the stance elbow angle; past the anatomical extension limit the arm acts
            // like the knee (near-hard), so the body moves instead of the hand leaving reach.
            private static float Palm(float3 shoulder, float3 wrist, in UHPALimbData arm)
            {
                float d = math.distance(shoulder, wrist);
                float soft = .5f * (d - PreferredArmDistance(arm));
                float over = math.max(0f, d - MaximumArmDistance(arm));
                return soft + KneeStiffness * 2f * over;
            }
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
