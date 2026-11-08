using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    /// <summary>
    /// Mantle (terrain spec §6b) on analytic boxes: the query's height classes and rejection reasons, and a
    /// headless run of the whole mantle (root path, palms, feet) on the test rig.
    /// </summary>
    public sealed class MantleTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;

        [SetUp]
        public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body;
            settings = UHPAGaitSettings.Default;
        }

        [TearDown]
        public void TearDown()
        {
            baked?.Dispose();
            rig?.Dispose();
        }

        internal struct Box
        {
            public float3 Min, Max;
            public bool Contains(float3 p, float margin = 0f)
                => math.all(p > Min + margin) && math.all(p < Max - margin);
        }

        private float L => body.MinimumLegReach;
        private float H => body.Height;
        private float Capsule => .15f * H;

        // A box whose face is `distance` ahead of the origin (facing +Z), top at `height`, `depth` deep.
        private Box Ledge(float height, float distance, float depth = -1f)
        {
            if (depth < 0f) depth = 2f * L;
            return new Box { Min = new float3(-H, 0, distance), Max = new float3(H, height, distance + depth) };
        }

        private static UHPAMantleHit Cast(Box[] boxes, in UHPAMantleRay ray)
        {
            var best = new UHPAMantleHit();
            float nearest = float.MaxValue;
            foreach (var box in boxes)
            {
                if (box.Contains(ray.Origin)) return new UHPAMantleHit { Blocked = 1 };
                float t0 = 0f, t1 = ray.Length;
                float3 normal = default;
                bool miss = false;
                for (int a = 0; a < 3 && !miss; a++)
                {
                    float o = ray.Origin[a], d = ray.Direction[a];
                    if (math.abs(d) < 1e-8f) { if (o < box.Min[a] || o > box.Max[a]) miss = true; continue; }
                    float n = (box.Min[a] - o) / d, f = (box.Max[a] - o) / d;
                    if (n > f) (n, f) = (f, n);
                    // Entering through the min face (d > 0) the outward normal is -axis.
                    if (n > t0) { t0 = n; normal = default; normal[a] = d > 0 ? -1f : 1f; }
                    t1 = math.min(t1, f);
                    if (t0 > t1) miss = true;
                }
                if (miss || t0 >= nearest) continue;
                nearest = t0;
                best = new UHPAMantleHit { Point = ray.Origin + ray.Direction * t0, Normal = normal, Valid = 1 };
            }
            return best;
        }

        private UHPAMantleQueryInput Input(float yawDegrees = 0f) => new UHPAMantleQueryInput
        {
            RootPosition = float3.zero, SupportPoint = float3.zero,
            RootRotation = quaternion.RotateY(math.radians(yawDegrees)),
            CapsuleRadius = Capsule, Grounded = 1
        };

        private UHPAMantleResult Query(Box[] boxes, UHPAMantleQueryInput input, float ledgeMotion = 0f)
        {
            var faces = new UHPAMantleFaceHits();
            for (int k = 0; k < UHPAMantleQuery.FaceRayCount; k++) faces[k] = Cast(boxes, UHPAMantleQuery.FaceRay(body, input, k));
            var face = UHPAMantleQuery.Face(input, faces);
            var tops = new UHPAMantleTopHits();
            if (face.Valid != 0)
                for (int k = 0; k < UHPAMantleQuery.TopRayCount; k++) tops[k] = Cast(boxes, UHPAMantleQuery.TopRay(body, settings, input, face, k));
            tops.LedgeMotion = ledgeMotion;
            return UHPAMantleQuery.Evaluate(body, settings, input, faces, tops);
        }

        private float StepUpHeight => .7f * L;
        private float PressHeight => .5f * (.88f * L + .69f * H);
        private float PullHeight => .5f * (.69f * H + .82f * H);

        [Test]
        public void HeightClassesFollowTheSpecTable()
        {
            float near = Capsule + .05f * L;
            Assert.That(Query(new[] { Ledge(.45f * L, near) }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TooLow));
            var step = Query(new[] { Ledge(StepUpHeight, near) }, Input());
            Assert.That(step.Allowed, Is.EqualTo(1), step.Reason.ToString());
            Assert.That(step.Class, Is.EqualTo(UHPAMantleClass.StepUp));
            Assert.That(step.Height, Is.EqualTo(StepUpHeight).Within(1e-4f));
            var press = Query(new[] { Ledge(PressHeight, near) }, Input());
            Assert.That(press.Allowed, Is.EqualTo(1), press.Reason.ToString());
            Assert.That(press.Class, Is.EqualTo(UHPAMantleClass.Press));
            var pull = Query(new[] { Ledge(PullHeight, near) }, Input());
            Assert.That(pull.Allowed, Is.EqualTo(1), pull.Reason.ToString());
            Assert.That(pull.Class, Is.EqualTo(UHPAMantleClass.PullPress));
            // Over the cap: still probed (0.84 H) and above the probe origin (0.9 H) both read as too high.
            Assert.That(Query(new[] { Ledge(.84f * H, near) }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TooHigh));
            Assert.That(Query(new[] { Ledge(.9f * H, near) }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TooHigh));
            Assert.That(Query(new[] { Ledge(3f * H, near) }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TooHigh));
        }

        [Test]
        public void ResultGeometryLiesOnTheLedge()
        {
            float near = Capsule + .05f * L;
            var r = Query(new[] { Ledge(PressHeight, near) }, Input());
            Assert.That(r.Allowed, Is.EqualTo(1));
            Assert.That(r.EdgePoint.z, Is.EqualTo(near).Within(1e-4f));
            Assert.That(r.EdgePoint.y, Is.EqualTo(PressHeight).Within(1e-4f));
            Assert.That(r.FaceNormal.z, Is.EqualTo(-1f).Within(1e-4f));
            Assert.That(r.TopNormal.y, Is.EqualTo(1f).Within(1e-4f));
            // Palms half a palm inside the edge, 0.26 H apart.
            Assert.That(r.LeftPalm.z - near, Is.EqualTo(UHPAMantleQuery.HalfPalm(body)).Within(1e-4f));
            Assert.That(r.RightPalm.x - r.LeftPalm.x, Is.EqualTo(.26f * H).Within(1e-4f));
            Assert.That(r.StandPoint.z - near, Is.GreaterThanOrEqualTo(settings.FootLengthHeightFraction * H));
        }

        [Test]
        public void RejectionReasons()
        {
            float near = Capsule + .05f * L;
            var ledge = Ledge(PressHeight, near);
            Assert.That(Query(new Box[0], Input()).Reason, Is.EqualTo(UHPAMantleReason.NoFace));
            Assert.That(Query(new[] { Ledge(PressHeight, Capsule + .2f * L) }, Input(60f)).Reason, Is.EqualTo(UHPAMantleReason.NoFace).Or.EqualTo(UHPAMantleReason.NotFacing));
            // An oblique face (box rotated 50 deg is approximated by facing the box at 50 deg).
            Assert.That(Query(new[] { new Box { Min = new float3(-.1f * L, 0, near), Max = new float3(H, PressHeight, near + 2f * L) } }, Input(50f)).Reason,
                Is.EqualTo(UHPAMantleReason.NotFacing).Or.EqualTo(UHPAMantleReason.NoFace));
            // A thin wall: the top is narrower than a foot.
            Assert.That(Query(new[] { Ledge(PressHeight, near, UHPAMantleQuery.HalfPalm(body) + .05f * L) }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TopTooShallow));
            // A ceiling half a body over the top.
            var ceiling = new Box { Min = new float3(-H, PressHeight + .5f * H, near - L), Max = new float3(H, PressHeight + .6f * H, near + 2f * L) };
            Assert.That(Query(new[] { ledge, ceiling }, Input()).Reason, Is.EqualTo(UHPAMantleReason.NoHeadroom));
            // Uneven top: a step under one hand spot.
            var bump = new Box { Min = new float3(-H, 0, near), Max = new float3(-.05f * H, PressHeight + .05f * L, near + 2f * L) };
            Assert.That(Query(new[] { ledge, bump }, Input()).Reason, Is.EqualTo(UHPAMantleReason.TopTooSteep));
            Assert.That(Query(new[] { ledge }, Input(), .02f * L).Reason, Is.EqualTo(UHPAMantleReason.LedgeMoving));
            var airborne = Input(); airborne.Grounded = 0;
            Assert.That(Query(new[] { ledge }, airborne).Reason, Is.EqualTo(UHPAMantleReason.Airborne));
            var both = Input(); both.LeftHandHeld = both.RightHandHeld = 1;
            Assert.That(Query(new[] { ledge }, both).Reason, Is.EqualTo(UHPAMantleReason.HandsOccupied));
            var one = Input(); one.RightHandHeld = 1;
            Assert.That(Query(new[] { ledge }, one).Reason, Is.EqualTo(UHPAMantleReason.HandsOccupied));
            var stepOne = Query(new[] { Ledge(StepUpHeight, near) }, one);
            Assert.That(stepOne.Allowed, Is.EqualTo(1), "with one hand held the step-up class is allowed");
            Assert.That(MantleCycle.TryPlan(stepOne, body, settings, one, out var plan), Is.True);
            Assert.That(plan.RightPalmUsed, Is.Zero, "the held hand is not planted");
            Assert.That(plan.LeftPalmUsed, Is.EqualTo(1));
        }

        [Test]
        public void SteepTopIsRejected()
        {
            float near = Capsule + .05f * L;
            var input = Input();
            var faces = new UHPAMantleFaceHits();
            var boxes = new[] { Ledge(PressHeight, near) };
            for (int k = 0; k < UHPAMantleQuery.FaceRayCount; k++) faces[k] = Cast(boxes, UHPAMantleQuery.FaceRay(body, input, k));
            var face = UHPAMantleQuery.Face(input, faces);
            var tops = new UHPAMantleTopHits();
            for (int k = 0; k < UHPAMantleQuery.TopRayCount; k++) tops[k] = Cast(boxes, UHPAMantleQuery.TopRay(body, settings, input, face, k));
            var tilted = tops.Centre;
            tilted.Normal = math.normalize(new float3(0, 1, -math.tan(math.radians(40f))));
            tops.Centre = tilted;
            Assert.That(UHPAMantleQuery.Evaluate(body, settings, input, faces, tops).Reason, Is.EqualTo(UHPAMantleReason.TopTooSteep));
        }

        [Test]
        public void DurationGrowsWithHeight()
        {
            float low = MantleCycle.Duration(body, settings, StepUpHeight), high = MantleCycle.Duration(body, settings, PullHeight);
            Assert.That(high, Is.GreaterThan(low));
            Assert.That(low, Is.InRange(.5f, 1.5f));
            Assert.That(high, Is.InRange(.5f, 1.6f));
        }

        public struct RunMetrics
        {
            public float HandError, ArmRatio, LegRatio, SoleInside, RootStep, FinalFootError, Duration;
            public int Resets, NonFinite, HandFrames;
            public float MinimumPalmWeight;
            /// <summary>Slowest hips speed (L/s) between the palm plant and 0.95 T: no dead hold.</summary>
            public float SlowestHips;
            /// <summary>Hips peak acceleration (g) over the mantle.</summary>
            public float HipsPeak;
            /// <summary>Largest shoulder-wrist distance of a planted palm (fraction of the arm's maximum).</summary>
            public float Lockout;
            /// <summary>Smallest trail knee flexion (degrees) while the trail foot is off the floor.</summary>
            public float TrailKnee;
            /// <summary>Largest lead hip flexion against the pelvis (degrees) and smallest lead knee distance from
            /// the trunk line (fraction of the thigh), from the leg IK's knee for the output foot.</summary>
            public float LeadFlexion, LeadKneeClearance;
            /// <summary>Leg pops (2026-11-08 review): largest per-frame step of a leg-IK knee and of an ankle
            /// target, and of the knee's turn about the hip-ankle line (degrees), during the mantle and its
            /// fade; the largest left-minus-right ankle offset across the root (positive: feet crossed).</summary>
            public float KneeStep, AnkleStep, KneeTurn, FeetCrossing;
        }

        // Stand at the standoff, mantle at 60 Hz along the root path, then stand on the top.
        private RunMetrics Mantle(float height, out UHPAMantlePlan plan)
        {
            float standoff = math.max(Capsule, .65f * settings.FootLengthHeightFraction * H + .03f * L);
            var box = Ledge(height, standoff + .02f * L);
            var query = Input();
            var result = Query(new[] { box }, query);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = 1f / 60f
            };
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int i = 0; i < 30; i++) GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(MantleCycle.TryPlan(result, body, settings, query, out plan), Is.True);
            var metrics = new RunMetrics { Duration = plan.Duration, MinimumPalmWeight = 1f, SlowestHips = float.MaxValue, TrailKnee = 180f, LeadKneeClearance = float.MaxValue, FeetCrossing = float.MinValue };
            var previousKnee = new float3[2]; var previousAnkle = new float3[2]; var previousBend = new float3[2];
            float3 previousHips = default, hipsVelocity = default;
            float t = 0f;
            float3 previousRoot = input.RootPosition;
            float footLength = settings.FootLengthHeightFraction * H;
            int frames = (int)math.ceil(plan.Duration * 60f) + 60;
            for (int frame = 0; frame < frames; frame++)
            {
                bool active = t < 1f;
                t = math.min(1f, t + input.DeltaTime / plan.Duration);
                if (active)
                {
                    MantleCycle.SampleRoot(plan, t, out input.RootPosition, out input.RootRotation);
                    input.Mantle = new UHPAMantleCommand { Active = 1, Time = t, Plan = plan };
                }
                else
                {
                    input.Mantle = default;
                    input.GroundPoint = plan.EdgePoint;
                }
                metrics.RootStep = math.max(metrics.RootStep, math.distance(previousRoot, input.RootPosition));
                previousRoot = input.RootPosition;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                var phase = MantleCycle.PhaseAt(t);
                float3 hips = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
                if (frame > 0 && active)
                {
                    float3 velocity = (hips - previousHips) / input.DeltaTime;
                    if (frame > 1) metrics.HipsPeak = math.max(metrics.HipsPeak, math.length(velocity - hipsVelocity) / input.DeltaTime / settings.Gravity);
                    if (t >= plan.Times.HandPlant && t <= .95f) metrics.SlowestHips = math.min(metrics.SlowestHips, math.length(velocity) / L);
                    hipsVelocity = velocity;
                }
                previousHips = hips;
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var foot = left ? output.LeftFoot : output.RightFoot;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                    for (int point = 0; point < 4; point++)
                    {
                        float3 p = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point));
                        if (box.Contains(p))
                            metrics.SoleInside = math.max(metrics.SoleInside, math.cmin(math.min(p - box.Min, box.Max - p)));
                    }
                    float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot
                        + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference));
                    metrics.LegRatio = math.max(metrics.LegRatio, math.distance(hip, foot.Position) / leg.Reach);
                    if (output.Mantle.Blend > 0f || active)
                    {
                        // The knee as the motion source and the leg IK place it (hinge bend, faded with the mantle).
                        quaternion pelvisWorld = math.mul(input.RootRotation, output.PelvisRotation);
                        float3 forward = math.rotate(input.RootRotation, new float3(0, 0, 1));
                        float3 bend = math.normalizesafe(math.lerp(forward, MantleCycle.KneeBend(leg, foot.Position - hip, pelvisWorld),
                            math.saturate(output.Mantle.KneeHingeWeight)), forward);
                        float3 kneeIk = MantleCycle.KneePoint(leg, hip, foot.Position, bend);
                        float3 reach = math.normalizesafe(foot.Position - hip);
                        float3 plane = math.normalizesafe(kneeIk - hip - reach * math.dot(kneeIk - hip, reach));
                        if (frame > 0)
                        {
                            metrics.KneeStep = math.max(metrics.KneeStep, math.distance(kneeIk, previousKnee[side]) / L);
                            metrics.AnkleStep = math.max(metrics.AnkleStep, math.distance(foot.Position, previousAnkle[side]) / L);
                            metrics.KneeTurn = math.max(metrics.KneeTurn, math.degrees(math.acos(math.clamp(math.dot(plane, previousBend[side]), -1f, 1f))));
                        }
                        previousKnee[side] = kneeIk; previousAnkle[side] = foot.Position; previousBend[side] = plane;
                        if (left)
                        {
                            float3 right = math.rotate(input.RootRotation, new float3(1, 0, 0));
                            metrics.FeetCrossing = math.max(metrics.FeetCrossing, math.dot(output.LeftFoot.Position - output.RightFoot.Position, right) / L);
                        }
                    }
                    bool trail = left != (plan.LeadLeft != 0);
                    if (!trail && active)
                    {
                        float3 knee = MantleCycle.KneePoint(leg, hip, foot.Position, MantleCycle.KneeBend(leg, foot.Position - hip, math.mul(input.RootRotation, output.PelvisRotation)));
                        metrics.LeadFlexion = math.max(metrics.LeadFlexion, MantleCycle.HipFlexion(leg, knee - hip, math.mul(input.RootRotation, output.PelvisRotation)));
                        metrics.LeadKneeClearance = math.min(metrics.LeadKneeClearance, MantleCycle.TrunkDistance(body, hips, input.RootRotation,
                            output.PelvisRotation, output.TorsoLeanRadians, knee) / leg.UpperLength);
                    }
                    if (trail && active && foot.Planted == 0 && t > plan.Times.TrailOff + .05f && t < plan.Times.TrailOn)
                    {
                        float d = math.distance(hip, foot.Position), a = leg.UpperLength, b = leg.LowerLength;
                        float interior = math.degrees(math.acos(math.clamp((a * a + b * b - d * d) / (2f * a * b), -1f, 1f)));
                        metrics.TrailKnee = math.min(metrics.TrailKnee, 180f - interior);
                    }
                    var arm = left ? body.LeftArm : body.RightArm;
                    if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0 || !active) continue;
                    // The posed shoulder: pelvis, then the spine and chest lean (as the motion source applies it).
                    quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians));
                    float3 shoulder = input.RootPosition + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm,
                        body.HipsReference + output.PelvisOffsetInRoot, output.PelvisRotation, torso));
                    float3 palm = left ? output.Mantle.LeftPalm : output.Mantle.RightPalm;
                    float weight = left ? output.Mantle.LeftPalmWeight : output.Mantle.RightPalmWeight;
                    float3 wrist = palm + output.Mantle.PalmNormal * CrawlContact.PalmDepth(arm, body, settings);
                    if (weight > .999f)
                    {
                        metrics.ArmRatio = math.max(metrics.ArmRatio, math.distance(shoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm));
                        metrics.Lockout = math.max(metrics.Lockout, metrics.ArmRatio);
                    }
                    // Support phase: from the plant until this palm starts to push off.
                    if (t >= plan.Times.HandPlant && t < (left ? plan.Times.LeftRelease : plan.Times.RightRelease))
                    {
                        metrics.HandFrames++;
                        metrics.MinimumPalmWeight = math.min(metrics.MinimumPalmWeight, weight);
                        metrics.HandError = math.max(metrics.HandError, math.distance(palm, left ? plan.LeftPalm : plan.RightPalm));
                    }
                }
            }
            metrics.Resets = state.ResetCount;
            metrics.NonFinite = state.NonFiniteInputCount;
            bool leadLeft = plan.LeadLeft != 0;
            metrics.FinalFootError = math.max(
                math.distance(state.LeftFoot.ContactPosition, leadLeft ? plan.LeadLanding : plan.TrailLanding),
                math.distance(state.RightFoot.ContactPosition, leadLeft ? plan.TrailLanding : plan.LeadLanding));
            Debug.Log($"[Mantle] {result.Class} h {height / L:F2} L: T {plan.Duration:F2} s, hand err {metrics.HandError / L:F4} L, arm {metrics.ArmRatio:F3}, leg {metrics.LegRatio:F3}, sole inside {metrics.SoleInside / L:F4} L, root step {metrics.RootStep / L:F3} L, final foot {metrics.FinalFootError / L:F4} L, slowest hips {metrics.SlowestHips:F2} L/s, hips peak {metrics.HipsPeak:F1} g, trail knee >= {metrics.TrailKnee:F0} deg, lead hip flexion {metrics.LeadFlexion:F0} deg, lead knee-trunk {metrics.LeadKneeClearance:F2} thigh, knee first {plan.KneeFirst}, knee step {metrics.KneeStep:F3} L, ankle step {metrics.AnkleStep:F3} L, knee turn {metrics.KneeTurn:F0} deg, feet crossing {metrics.FeetCrossing:F2} L");
            return metrics;
        }

        [TestCase(UHPAMantleClass.StepUp)]
        [TestCase(UHPAMantleClass.Press)]
        [TestCase(UHPAMantleClass.PullPress)]
        public void MantleRunsCleanly(UHPAMantleClass kind)
        {
            float height = kind == UHPAMantleClass.StepUp ? StepUpHeight : kind == UHPAMantleClass.Press ? PressHeight : PullHeight;
            var m = Mantle(height, out var plan);
            Assert.That(plan.Class, Is.EqualTo(kind));
            Assert.That(m.Resets, Is.Zero, "gait reset");
            Assert.That(m.NonFinite, Is.Zero, "non-finite output");
            Assert.That(m.HandFrames, Is.GreaterThan(0));
            Assert.That(m.MinimumPalmWeight, Is.GreaterThan(.999f), "palm let go while supporting");
            Assert.That(m.HandError, Is.LessThan(.01f * L), "palm off the edge while supporting");
            Assert.That(m.ArmRatio, Is.LessThanOrEqualTo(1f), "planted arm overstretched");
            Assert.That(m.LegRatio, Is.LessThanOrEqualTo(1.0f), "leg overstretched");
            Assert.That(m.SoleInside, Is.LessThanOrEqualTo(.003f * L), "sole inside the ledge");
            Assert.That(m.RootStep, Is.LessThan(.25f * L), "root teleport");
            Assert.That(m.FinalFootError, Is.LessThan(1e-3f * L), "feet not where the mantle left them");
            // The redesigned motion (2026-11-08 frame review): one continuous pelvis curve with no dead hold
            // (hypothesis floor 0.15 L/s), hips smoother than the old stop-go path (21 g), the press locks the
            // elbows out, the trail leg never hangs straight (knee flexion at least 30 deg in the air).
            Assert.That(m.SlowestHips, Is.GreaterThan(.15f), "dead hold: the hips stop between the plant and the stand");
            Assert.That(m.HipsPeak, Is.LessThan(21f), "hips acceleration peak");
            // A press the body cannot finish foot first within the hip flexion limit goes knee first: the hips
            // rise through the lockout to the kneel and the palms push off as the arms straighten (sampled at
            // 60 Hz while the shoulders rise fast, so a lower floor).
            if (kind == UHPAMantleClass.Press)
                Assert.That(m.Lockout, Is.GreaterThanOrEqualTo(plan.KneeFirst == 0 ? MantleCycle.LockoutFraction - .01f : .9f), "no elbow lockout in the press");
            Assert.That(m.TrailKnee, Is.GreaterThan(30f), "trail leg straight");
            // Leg posture (2026-11-08 review: the knee came up to the head, the thigh into the torso): the lead
            // hip within the flexion limit (AAOS 120°) and its knee clear of the trunk.
            Assert.That(m.LeadFlexion, Is.LessThanOrEqualTo(settings.MantleHipFlexionDegrees + 3f), "lead hip over-flexed");
            Assert.That(m.LeadKneeClearance, Is.GreaterThanOrEqualTo(.95f * settings.MantleKneeClearanceFraction), "lead knee in the trunk");
            // Leg pops (2026-11-08 review: the knee flipped sideways and snapped back, the leg folded across under
            // the pelvis). Before the fix on the real showcase rigs: knee steps 0.56-0.69 L and turns 60-72° in one
            // 60 Hz frame; after: at most 0.19 L and 20° (this rig: 0.16 L, 15°). Bounds between the two
            // (hypotheses), and the feet never cross.
            Assert.That(m.KneeStep, Is.LessThan(.3f), "knee pops in one frame");
            Assert.That(m.AnkleStep, Is.LessThan(.3f), "ankle target jumps in one frame");
            Assert.That(m.KneeTurn, Is.LessThan(30f), "knee bend direction flips");
            Assert.That(m.FeetCrossing, Is.LessThan(0f), "feet cross");
        }

        [Test]
        public void KneeBendStaysInFrontOfTheLegAllAroundTheHip()
        {
            // The ankle circles the hip in the sagittal plane (down, behind, up-behind, ..., in front): the hinge bend
            // stays perpendicular to the leg, in the sagittal plane, a quarter turn forward of it, and turns as
            // smoothly as the ankle does. A fixed forward-up hint flips the knee (sideways) where the ankle passes it.
            var leg = body.LeftLeg;
            float3 previous = default;
            for (int i = 0; i <= 72; i++)
            {
                float angle = math.radians(5f * i);
                float3 reach = new float3(0, -math.cos(angle), -math.sin(angle));
                float3 bend = MantleCycle.KneeBend(leg, reach, quaternion.identity);
                Assert.That(math.abs(math.dot(bend, reach)), Is.LessThan(1e-4f), $"bend not across the leg at {5 * i}°");
                Assert.That(math.abs(bend.x), Is.LessThan(.2f), $"knee sideways at {5 * i}°");
                // A quarter turn forward about the hinge: straight down → forward, straight back → down.
                float3 expected = new float3(0, reach.z, -reach.y);
                Assert.That(math.dot(bend, expected), Is.GreaterThan(.97f), $"knee not in front of the leg at {5 * i}°");
                if (i > 0) Assert.That(math.degrees(math.acos(math.clamp(math.dot(bend, previous), -1f, 1f))), Is.LessThan(10f), $"knee turn jump at {5 * i}°");
                previous = bend;
            }
        }

        [Test]
        public void TooNearAnkleIsPushedOutWithinTheLegPlane()
        {
            // An ankle passing close by the hip keeps its sideways offset (a radial push threw it out sideways).
            var leg = body.LeftLeg;
            float near = MantleCycle.MinimumLegFraction * L, far = L;
            float3 joint = new float3(0, 1, 0);
            float3 ankle = joint + new float3(-.1f * L, -.05f * L, .02f * L);
            float3 kept = MantleCycle.KeepLegSpan(leg, joint, quaternion.identity, ankle, near, far);
            Assert.That(math.distance(kept, joint), Is.EqualTo(near).Within(1e-4f));
            Assert.That(kept.x - joint.x, Is.EqualTo(-.1f * L).Within(1e-4f), "sideways offset changed");
            Assert.That(kept.y, Is.LessThan(joint.y), "pushed out of its side of the hip");
            float3 farAnkle = joint + new float3(0, -2f * L, 0);
            Assert.That(math.distance(MantleCycle.KeepLegSpan(leg, joint, quaternion.identity, farAnkle, near, far), joint), Is.EqualTo(far).Within(1e-4f));
        }

        [Test]
        public void AbortBlendsBackWithoutReset()
        {
            float standoff = math.max(Capsule, .65f * settings.FootLengthHeightFraction * H + .03f * L);
            var result = Query(new[] { Ledge(PressHeight, standoff + .02f * L) }, Input());
            Assert.That(MantleCycle.TryPlan(result, body, settings, Input(), out var plan), Is.True);
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = 1f / 60f
            };
            GaitCycle.Initialize(ref state, body, settings, input);
            float t = 0f;
            for (int i = 0; i < 12; i++)
            {
                t += input.DeltaTime / plan.Duration;
                MantleCycle.SampleRoot(plan, t, out input.RootPosition, out input.RootRotation);
                input.Mantle = new UHPAMantleCommand { Active = 1, Time = t, Plan = plan };
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            // Support lost: the controller drops back to the floor and stops mantling.
            input.Mantle = default;
            input.RootPosition.y = 0f;
            UHPAGaitOutput output = default;
            for (int i = 0; i < 30; i++) GaitCycle.Step(ref state, body, settings, input, out output);
            Assert.That(state.ResetCount, Is.Zero);
            Assert.That(output.Mantle.Blend, Is.Zero, "blended back to the gait");
            Assert.That(state.NonFiniteInputCount, Is.Zero);
        }
    }
}
