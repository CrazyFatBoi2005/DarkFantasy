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
        public void DurationPreservesBothRecordedClipsUnderHeightAndLegLengthRetargeting()
        {
            float lengthScale = math.sqrt(L / MantleReference.SourceLegLength);
            float lowHeight = MantleReference.SourceHeightOverLeg * L;
            float highHeight = MantleReference.HighHeightOverLeg * L;
            Assert.That(MantleReference.HeightBlend(MantleReference.SourceHeightOverLeg), Is.Zero);
            Assert.That(MantleReference.HeightBlend(MantleReference.HighHeightOverLeg), Is.EqualTo(1f));
            Assert.That(MantleCycle.Duration(body, settings, lowHeight),
                Is.EqualTo(MantleReference.SourceDuration * lengthScale).Within(1e-5f));
            Assert.That(MantleCycle.Duration(body, settings, highHeight),
                Is.EqualTo(MantleReference.HighDuration * lengthScale).Within(1e-5f));
            // The two actual recordings have different timing. Interpolate it by measured box height;
            // below/above their range retain the nearest recording's timing instead of inventing a slope.
            foreach (float height in new[] { StepUpHeight, PressHeight, PullHeight, (lowHeight + highHeight) * .5f, highHeight + L })
            {
                float weight = math.saturate((height - lowHeight) / (highHeight - lowHeight));
                float expected = math.lerp(MantleReference.SourceDuration, MantleReference.HighDuration, weight) * lengthScale;
                Assert.That(MantleCycle.Duration(body, settings, height), Is.EqualTo(expected).Within(1e-5f),
                    $"box height {height / L:F3} L");
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void FreeFootContactBlendAdvancesFromLiftoffToCrossing(float referenceBlend)
        {
            float height = math.lerp(MantleReference.SourceHeightOverLeg, MantleReference.HighHeightOverLeg, referenceBlend) * L;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True);
            foreach (bool left in new[] { false, true })
            {
                float off = left ? plan.Times.TrailOff : plan.Times.LeadOff;
                float on = left ? plan.Times.TrailOn : plan.Times.LeadOn;
                float crossing = math.lerp(off, on, .8f);
                Assert.That(MantleReference.FreeFootContactBlend(plan, off, left), Is.EqualTo(0f).Within(1e-6f));
                Assert.That(MantleReference.FreeFootContactBlend(plan, crossing, left), Is.EqualTo(1f).Within(1e-6f));
                Assert.That(MantleReference.FreeFootContactBlend(plan, on, left), Is.EqualTo(1f).Within(1e-6f));
                float previous = 0f;
                for (int i = 0; i <= 100; i++)
                {
                    float time = math.lerp(off, crossing, i / 100f);
                    float weight = MantleReference.FreeFootContactBlend(plan, time, left);
                    Assert.That(math.isfinite(weight), Is.True);
                    Assert.That(weight, Is.InRange(0f, 1f));
                    Assert.That(weight, Is.GreaterThanOrEqualTo(previous - 1e-6f),
                        $"blend {referenceBlend:F2}, {(left ? "left" : "right")} swing at {time:F4} reversed its contact blend");
                    previous = weight;
                }
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void ReferenceClocksRemainFiniteAndMonotoneAcrossContactBoundaries(float referenceBlend)
        {
            float height = math.lerp(MantleReference.SourceHeightOverLeg, MantleReference.HighHeightOverLeg, referenceBlend) * L;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True);
            Assert.That(math.min(plan.Times.LeftRelease, plan.Times.RightRelease), Is.GreaterThan(plan.Times.HandPlant),
                "both palms must initially plant before either releases");
            Assert.That(math.max(plan.Times.LeftRelease, plan.Times.RightRelease), Is.GreaterThan(plan.Times.LeadOn),
                "at least one palm supports through the right sole contact");
            Assert.That(MantleReference.SourceLowFrame(plan, 0f), Is.EqualTo(540f).Within(1e-3f));
            Assert.That(MantleReference.SourceLowFrame(plan, 1f), Is.EqualTo(960f).Within(1e-3f));
            Assert.That(MantleReference.SourceHighFrame(plan, 0f), Is.EqualTo(676f).Within(1e-3f));
            Assert.That(MantleReference.SourceHighFrame(plan, 1f), Is.EqualTo(1140f).Within(1e-3f));
            Assert.That(MantleReference.SourceLowFrame(plan, plan.Times.LeadOn), Is.EqualTo(645f).Within(1e-3f));
            Assert.That(MantleReference.SourceHighFrame(plan, plan.Times.LeadOn), Is.EqualTo(885f).Within(1e-3f));
            foreach (bool high in new[] { false, true })
            {
                float previousKey = -1f;
                for (int key = 0; key < MantleReference.KeyCount; key++)
                {
                    float time = MantleReference.ReferenceKeyTime(plan, key, high);
                    Assert.That(math.isfinite(time), Is.True);
                    Assert.That(time, Is.InRange(0f, 1f));
                    Assert.That(time, Is.GreaterThanOrEqualTo(previousKey));
                    previousKey = time;
                }
            }
            float previousLow = 540f, previousHigh = 676f;
            int samples = (int)math.ceil(plan.Duration / .008342f);
            for (int i = 0; i <= samples; i++)
            {
                float time = i / (float)samples;
                float low = MantleReference.SourceLowFrame(plan, time);
                float high = MantleReference.SourceHighFrame(plan, time);
                Assert.That(math.isfinite(low) && math.isfinite(high), Is.True);
                Assert.That(low, Is.InRange(540f, 960f));
                Assert.That(high, Is.InRange(676f, 1140f));
                Assert.That(low, Is.GreaterThanOrEqualTo(previousLow - 1e-4f));
                Assert.That(high, Is.GreaterThanOrEqualTo(previousHigh - 1e-4f));
                previousLow = low; previousHigh = high;
            }
            // I15 releases the leading hand before touchdown; the opposite hand stays planted.
            // Sample both boundaries explicitly so a short release phase cannot hide between grid samples.
            foreach (float time in new[] { plan.Times.HandPlant, plan.Times.LeadOn,
                (plan.Times.LeadOn + plan.Times.RightRelease) * .5f, plan.Times.RightRelease,
                plan.Times.LeftRelease, plan.Times.TrailOn })
            {
                Assert.That(math.isfinite(MantleReference.SourceLowFrame(plan, time)), Is.True);
                Assert.That(math.isfinite(MantleReference.SourceHighFrame(plan, time)), Is.True);
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void ReferenceChannelsPreserveTheMeasuredPlantPose(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            // Independent numbers from climb-keyposes.json f600 / climb-high-keyposes.json f795.
            // The outside wrist depth is snapped onto the real top at the documented .005 L margin.
            float right = math.lerp(.065849711f, .501027869f, blend);
            float left = math.lerp(-.301359383f, -.278765422f, blend);
            float rightDepth = math.lerp(.034528347f, .017472762f, blend);
            float leftDepth = math.max(.005f, math.lerp(-.030745399f, -.024114090f, blend));
            Assert.That(math.dot(plan.RightPalm - plan.EdgePoint, plan.Right) / L, Is.EqualTo(right).Within(1e-5f));
            Assert.That(math.dot(plan.LeftPalm - plan.EdgePoint, plan.Right) / L, Is.EqualTo(left).Within(1e-5f));
            Assert.That(math.dot(plan.RightPalm - plan.EdgePoint, plan.Into) / L, Is.EqualTo(rightDepth).Within(1e-5f));
            Assert.That(math.dot(plan.LeftPalm - plan.EdgePoint, plan.Into) / L, Is.EqualTo(leftDepth).Within(1e-5f));
            Assert.That(plan.RightPalm.y, Is.EqualTo(plan.EdgePoint.y).Within(1e-5f * L));
            Assert.That(plan.LeftPalm.y, Is.EqualTo(plan.EdgePoint.y).Within(1e-5f * L));
            Assert.That(math.distance(MantleReference.Palm(plan, plan.Times.HandPlant, false), plan.RightPalm), Is.LessThan(1e-5f * L));
            Assert.That(math.distance(MantleReference.Palm(plan, plan.Times.HandPlant, true), plan.LeftPalm), Is.LessThan(1e-5f * L));

            var sample = MantleReference.Sample(plan, plan.Times.HandPlant);
            Assert.That(math.dot(sample.Hips - plan.EdgePoint, plan.Right) / L,
                Is.EqualTo(math.lerp(-.049176499f, .016136386f, blend)).Within(1e-5f));
            Assert.That(math.dot(sample.Hips - plan.EdgePoint, plan.Into) / L,
                Is.EqualTo(math.lerp(-.461727042f, -.558322477f, blend)).Within(1e-5f));
            Assert.That(sample.Pitch, Is.EqualTo(math.radians(math.lerp(22.902116934f, 22.284688738f, blend))).Within(1e-5f));
            Assert.That(sample.PelvisPitch, Is.EqualTo(math.radians(math.lerp(8.345665783f, 5.567158655f, blend))).Within(1e-5f));
            var lowPelvis = new quaternion(.097448552f, .241834364f, .173958713f, .949609544f);
            var highPelvis = new quaternion(.135280644f, .138734637f, -.022796048f, .980781417f);
            var expectedPelvis = math.slerp(lowPelvis, highPelvis, blend);
            Assert.That(math.abs(math.dot(MantleReference.PelvisRotation(plan, plan.Times.HandPlant).value, expectedPelvis.value)),
                Is.GreaterThan(1f - 1e-6f));

            // Upper-arm and whole-arm vectors independently guard the elbow/reach channels that build
            // a proportioned source wrist. Losing a channel must not silently return a plausible zero pose.
            var lowUpper = new[] { new float3(-.146631026f, -.294327002f, -.078135781f), new float3(.185953022f, -.266874356f, .091835689f) };
            var highUpper = new[] { new float3(-.337867206f, -.002089251f, -.008696451f), new float3(.335876325f, .004137390f, .037472903f) };
            var lowReach = new[] { new float3(-.029613613f, -.429250639f, .161838155f), new float3(.064870774f, -.513617481f, .209911396f) };
            var highReach = new[] { new float3(-.194946237f, .022544930f, .252936320f), new float3(.237463851f, .010971834f, .319879044f) };
            for (int side = 0; side < 2; side++)
            {
                bool isLeft = side == 0;
                var arm = isLeft ? body.LeftArm : body.RightArm;
                float3 upper = math.lerp(lowUpper[side], highUpper[side], blend);
                float3 reach = math.lerp(lowReach[side], highReach[side], blend);
                float3 expected = math.normalize(upper) * arm.UpperLength + math.normalize(reach - upper) * arm.LowerLength;
                Assert.That(math.distance(MantleReference.ArmReferenceReach(plan, plan.Times.HandPlant, arm, isLeft), expected),
                    Is.LessThan(1e-5f * L), $"source arm channels, side {side}, height blend {blend:F2}");
            }
        }

        [Test]
        public void ReleasedHighHandFollowsItsMeasuredInboardRecovery()
        {
            var plan = PlanAtReferenceBlend(1f);
            Assert.That(plan.Times.RightRelease, Is.LessThan(plan.Times.LeadOn), "I15 releases the leading hand before the foot lands");
            Assert.That(plan.Times.LeftRelease, Is.GreaterThan(plan.Times.LeadOn), "the opposite palm continues to support");
            Assert.That(MantleReference.SourceHighFrame(plan, plan.Times.RightRelease), Is.EqualTo(855f).Within(1e-3f));
            float touchdown = MantleReference.ReferenceKeyTime(plan, 4, true); // Measured raw I15 frame885.
            Assert.That(MantleReference.SourceHighFrame(plan, touchdown), Is.EqualTo(885f).Within(1e-3f));
            // Canonical source right wrist at release855 and recovery885, in normalized right/up/depth.
            var atRelease = new float3(.408419479f, 1.514681565f, .028207602f);
            var atTouchdown = new float3(.141037508f, 1.511758527f, .300695662f);
            float3 delta = atTouchdown - atRelease;
            float3 expected = plan.RightPalm + plan.Right * (delta.x * L)
                + new float3(0, delta.y * L, 0) + plan.Into * (delta.z * L);
            float3 recovered = MantleReference.Palm(plan, touchdown, false);
            Assert.That(math.distance(recovered, expected), Is.LessThan(1e-5f * L));
            Assert.That(math.dot(recovered - plan.RightPalm, plan.Right) / L, Is.LessThan(0f),
                "the released hand must move inboard rather than freeze at a zero/default source channel");
            Assert.That(math.distance(MantleReference.Palm(plan, plan.Times.RightRelease, false), plan.RightPalm), Is.LessThan(1e-5f * L));
            Assert.That(math.distance(MantleReference.Palm(plan, touchdown, true), plan.LeftPalm), Is.LessThan(1e-5f * L));
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void ContactKnotsKeepExactClocksAndSupportingReachInManagedAndNativePlans(float blend)
        {
            var managed = PlanAtReferenceBlend(blend);
            var input = Input();
            var result = Query(new[] { Ledge(managed.Height, Capsule + .05f * L) }, input);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            foreach (var plan in new[] { managed, native })
            {
                // A source key can map one ULP past a release. Exact event clocks must replace
                // near-duplicates, otherwise that final supporting key skips hand retargeting.
                foreach (float contact in new[] { plan.Times.HandPlant, plan.Times.LeadOff,
                    plan.Times.TrailOff, plan.Times.LeadOn, plan.Times.TrailOn,
                    plan.Times.LeftRelease, plan.Times.RightRelease })
                {
                    bool exact = false;
                    for (int key = 0; key < plan.ReferencePoses.Length; key++)
                        exact |= math.asuint(plan.ReferencePoses[key].Time) == math.asuint(contact);
                    Assert.That(exact, Is.True, $"missing exact contact knot {contact:R}, blend {blend}");
                }
                foreach (bool left in new[] { true, false })
                {
                    float release = left ? plan.Times.LeftRelease : plan.Times.RightRelease;
                    var pose = MantleReference.Sample(plan, release);
                    var arm = left ? body.LeftArm : body.RightArm;
                    float3 shoulder = pose.Hips + math.rotate(plan.Rotation,
                        MantleReference.ShoulderInRoot(plan, release, body, arm, float3.zero));
                    float3 wrist = MantleReference.Palm(plan, release, left)
                        + plan.TopNormal * CrawlContact.PalmDepth(arm, body, settings);
                    Assert.That(math.distance(shoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm),
                        Is.LessThanOrEqualTo(1f), $"last supporting {(left ? "left" : "right")} key at {release:R}");
                }
            }
            foreach (float time in new[] { managed.Times.LeftRelease, managed.Times.RightRelease })
            {
                var a = MantleReference.Sample(managed, time);
                var b = MantleReference.Sample(native, time);
                Assert.That(math.distance(a.Hips, b.Hips), Is.LessThan(1e-5f * L));
                Assert.That(math.abs(a.TorsoHinge - b.TorsoHinge), Is.LessThan(1e-5f));
                Assert.That(math.distance(a.LeftSole, b.LeftSole), Is.LessThan(1e-5f * L));
                Assert.That(math.distance(a.RightSole, b.RightSole), Is.LessThan(1e-5f * L));
            }
        }

        [TestCase(.75f)]
        [TestCase(.9f)]
        public void LowerBoxesPreserveTheRecordedUpperBodyGeometryAtHandPlant(float heightOverLeg)
        {
            var recorded = PlanAtReferenceBlend(0f);
            var input = Input();
            var result = Query(new[] { Ledge(heightOverLeg * L, Capsule + .05f * L) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var managed), Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            var sourcePlant = MantleReference.Sample(recorded, recorded.Times.HandPlant);
            foreach (var lower in new[] { managed, native })
            {
                // The captured I7 plant is a box-relative pose. Lowering the box must already
                // lower the upper body when its palms arrive, rather than crouching after support begins.
                var lowerPlant = MantleReference.Sample(lower, lower.Times.HandPlant);
                Assert.That(lowerPlant.Hips.y - lower.EdgePoint.y,
                    Is.EqualTo(sourcePlant.Hips.y - recorded.EdgePoint.y).Within(1e-5f * L));
                foreach (bool left in new[] { true, false })
                {
                    var arm = left ? body.LeftArm : body.RightArm;
                    float3 sourceShoulder = sourcePlant.Hips + math.rotate(recorded.Rotation,
                        MantleReference.ShoulderInRoot(recorded, recorded.Times.HandPlant, body, arm, float3.zero));
                    float3 shoulder = lowerPlant.Hips + math.rotate(lower.Rotation,
                        MantleReference.ShoulderInRoot(lower, lower.Times.HandPlant, body, arm, float3.zero));
                    Assert.That(shoulder.y - lower.EdgePoint.y,
                        Is.EqualTo(sourceShoulder.y - recorded.EdgePoint.y).Within(1e-5f * L));
                    float3 wrist = MantleReference.Palm(lower, lower.Times.HandPlant, left)
                        + lower.TopNormal * CrawlContact.PalmDepth(arm, body, settings);
                    Assert.That(math.distance(shoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm),
                        Is.LessThanOrEqualTo(1f), $"{heightOverLeg:F2} L plant arm {(left ? "left" : "right")}");
                }
            }
        }

        private UHPAMantlePlan PlanAtReferenceBlend(float blend)
        {
            float height = math.lerp(MantleReference.SourceHeightOverLeg, MantleReference.HighHeightOverLeg, blend) * L;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True);
            return plan;
        }

        [TestCase(-1f)]
        [TestCase(1f)]
        public void MovingTheBindOriginPreservesMantleWorldContacts(float legOffsets)
        {
            using var shiftedRig = new HumanoidTestRig();
            // Translate the entire mapped skeleton relative to its visual root. This gives the same body
            // a different import origin, as on the zombie whose soles lie below the visual root.
            float offset = legOffsets * L;
            shiftedRig.Binding[UHPA.Anatomy.BoneRole.Hips].position -= shiftedRig.Root.transform.up * offset;
            using var shiftedBaked = UHPARigData.Bake(HumanoidMeasurements.Capture(shiftedRig.Binding));
            var shifted = shiftedBaked.Body;
            Assert.That(shifted.LeftLeg.ContactReference.y, Is.EqualTo(body.LeftLeg.ContactReference.y - offset).Within(1e-4f * L));
            Assert.That(shifted.Height, Is.EqualTo(body.Height).Within(1e-4f * L));
            Assert.That(shifted.MinimumLegReach, Is.EqualTo(L).Within(1e-4f * L));

            var input = Input();
            var result = Query(new[] { Ledge(PressHeight, Capsule + .05f * L) }, input);
            var shiftedInput = input;
            shiftedInput.RootPosition.y += offset;
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var original), Is.True);
            Assert.That(MantleCycle.TryPlan(result, shifted, settings, shiftedInput, out var translated), Is.True);
            Assert.That(translated.HipStandHeight, Is.EqualTo(original.HipStandHeight).Within(1e-4f * L));
            Assert.That(math.distance(translated.ReferenceLeadPlant, original.ReferenceLeadPlant), Is.LessThan(1e-4f * L));
            Assert.That(math.distance(translated.LeadLanding, original.LeadLanding), Is.LessThan(1e-4f * L));
            Assert.That(math.distance(translated.TrailLanding, original.TrailLanding), Is.LessThan(1e-4f * L));
            foreach (float time in new[] { 0f, MantleReference.HandPlant, MantleReference.LeadOn, MantleReference.TrailOn, 1f })
            {
                var a = MantleReference.Sample(original, time);
                var b = MantleReference.Sample(translated, time);
                Assert.That(math.distance(a.Hips, b.Hips), Is.LessThan(1e-4f * L), $"hips at {time:F3}");
                Assert.That(math.distance(a.RightSole, b.RightSole), Is.LessThan(1e-4f * L), $"right sole at {time:F3}");
                Assert.That(math.distance(a.LeftSole, b.LeftSole), Is.LessThan(1e-4f * L), $"left sole at {time:F3}");
            }
        }

        [TestCase(UHPAMantleClass.StepUp)]
        [TestCase(UHPAMantleClass.Press)]
        [TestCase(UHPAMantleClass.PullPress)]
        public void RecordedKneePolesRemainDefinedOnTheRetargetedLegPath(UHPAMantleClass kind)
        {
            float height = kind == UHPAMantleClass.StepUp ? StepUpHeight : kind == UHPAMantleClass.Press ? PressHeight : PullHeight;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True);
            // Sample at the source rate; projection of a raw source thigh onto the retargeted reach used
            // to vanish and flip the knee. The transported pole must stay unit and perpendicular.
            int samples = (int)math.ceil(plan.Duration / .008342f);
            for (int frame = 0; frame <= samples; frame++)
            {
                float time = frame / (float)samples;
                var pose = MantleReference.Sample(plan, time);
                quaternion pelvis = math.mul(plan.Rotation, MantleReference.PelvisRotation(plan, time));
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var limb = left ? body.LeftLeg : body.RightLeg;
                    var sole = left ? pose.LeftSole : pose.RightSole;
                    quaternion foot = UHPA.Gait.GaitMath.FootRotation(plan.Rotation, limb, plan.TopNormal, settings);
                    float3 ankle = sole + math.rotate(math.mul(foot, math.inverse(limb.EndRotationInRoot)), limb.EndReference - limb.ContactReference);
                    float3 hip = pose.Hips + math.rotate(pelvis, limb.UpperReference - body.HipsReference);
                    float3 reach = ankle - hip;
                    float3 pole = MantleReference.KneeBend(plan, time, limb, left, reach);
                    Assert.That(math.all(math.isfinite(pole)), Is.True, $"{kind} side {side} t {time:F3}");
                    Assert.That(math.length(pole), Is.EqualTo(1f).Within(1e-4f));
                    Assert.That(math.abs(math.dot(pole, math.normalizesafe(reach))), Is.LessThan(1e-4f), $"{kind} side {side} t {time:F3}: knee pole collapsed onto reach");
                }
            }
        }

        [TestCase(UHPAMantleClass.StepUp)]
        [TestCase(UHPAMantleClass.Press)]
        [TestCase(UHPAMantleClass.PullPress)]
        public void NativePlannerKeepsTheReferencePlanBlittable(UHPAMantleClass kind)
        {
            float height = kind == UHPAMantleClass.StepUp ? StepUpHeight : kind == UHPAMantleClass.Press ? PressHeight : PullHeight;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(Unity.Collections.LowLevel.Unsafe.UnsafeUtility.IsBlittable<UHPAMantlePlan>(), Is.True);
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var managed), Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            Assert.That(native.ReferenceDriven, Is.EqualTo(1));
            Assert.That(native.LeadLeft, Is.Zero);
            Assert.That(native.KneeFirst, Is.Zero);
            Assert.That(native.Times.HandPlant, Is.LessThan(native.Times.LeadOn));
            Assert.That(native.Times.LeadOn, Is.LessThan(native.Times.TrailOn));
            Assert.That(native.Duration, Is.EqualTo(managed.Duration).Within(1e-5f));
            Assert.That(math.distance(native.LeftPalm, managed.LeftPalm), Is.LessThan(1e-5f));
            Assert.That(math.distance(native.RightPalm, managed.RightPalm), Is.LessThan(1e-5f));
            Assert.That(math.distance(native.LeadLanding, managed.LeadLanding), Is.LessThan(1e-5f));
            Assert.That(math.distance(native.TrailLanding, managed.TrailLanding), Is.LessThan(1e-5f));
            foreach (float time in new[] { 0f, native.Times.HandPlant, native.Times.LeadOn, native.Times.TrailOn, 1f })
            {
                var pelvis = MantleCycle.PelvisPoint(native, time);
                Assert.That(math.all(math.isfinite(pelvis)), Is.True);
                Assert.That(math.distance(pelvis, MantleCycle.PelvisPoint(managed, time)), Is.LessThan(1e-5f));
            }
        }

        public struct RunMetrics
        {
            public float HandError, ArmRatio, LegRatio, SoleInside, RootStep, FinalFootError, Duration;
            public int Resets, NonFinite, HandFrames, MissingScheduledPalmFrames;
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
            public float BothHandsAt, RightTopAt, LeftTopAt, RightOutsidePalm;
            public float PlantedTopError, PlantedSoleTilt;
            public string ArmWhere, LegWhere, LeadFlexionWhere;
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
            var metrics = new RunMetrics { Duration = plan.Duration, MinimumPalmWeight = 1f, SlowestHips = float.MaxValue, TrailKnee = 180f, LeadKneeClearance = float.MaxValue, FeetCrossing = float.MinValue,
                BothHandsAt = -1f, RightTopAt = -1f, LeftTopAt = -1f };
            var previousKnee = new float3[2]; var previousAnkle = new float3[2]; var previousBend = new float3[2];
            var previousBendValid = new bool[2];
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
                if (active && metrics.BothHandsAt < 0f && output.Mantle.LeftPalmPlanted != 0 && output.Mantle.RightPalmPlanted != 0)
                    metrics.BothHandsAt = t;
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var foot = left ? output.LeftFoot : output.RightFoot;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                    if (active && foot.Planted != 0 && foot.ContactPosition.y > height - .01f * L)
                    {
                        metrics.PlantedTopError = math.max(metrics.PlantedTopError, math.abs(foot.ContactPosition.y - height));
                        metrics.PlantedSoleTilt = math.max(metrics.PlantedSoleTilt, math.degrees(math.acos(math.clamp(
                            math.dot(math.rotate(sole, new float3(0, 1, 0)), plan.TopNormal), -1f, 1f))));
                        if (left && metrics.LeftTopAt < 0f) metrics.LeftTopAt = t;
                        else if (!left && metrics.RightTopAt < 0f)
                        {
                            metrics.RightTopAt = t;
                            metrics.RightOutsidePalm = math.dot(foot.ContactPosition - output.Mantle.RightPalm, plan.Right);
                        }
                    }
                    for (int point = 0; point < 4; point++)
                    {
                        float3 p = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point));
                        if (box.Contains(p))
                            metrics.SoleInside = math.max(metrics.SoleInside, math.cmin(math.min(p - box.Min, box.Max - p)));
                    }
                    float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot
                        + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference));
                    float legRatio = math.distance(hip, foot.Position) / leg.Reach;
                    if (legRatio > metrics.LegRatio)
                    {
                        metrics.LegRatio = legRatio;
                        metrics.LegWhere = $"{(left ? "L" : "R")} t {t:F4} source frames I7 {MantleReference.SourceLowFrame(plan, t):F1}/I15 {MantleReference.SourceHighFrame(plan, t):F1}, planted {foot.Planted}, active {active}, sole above top {(foot.ContactPosition.y - plan.EdgePoint.y) / L:F4} L";
                    }
                    if (output.Mantle.Blend > 0f || active)
                    {
                        // The knee as the motion source and the leg IK place it (hinge bend, faded with the mantle).
                        quaternion pelvisWorld = math.mul(input.RootRotation, output.PelvisRotation);
                        float3 forward = math.rotate(input.RootRotation, new float3(0, 0, 1));
                        float3 hinge = MantleCycle.KneeBend(leg, foot.Position - hip, pelvisWorld);
                        float3 reference = left ? output.Mantle.LeftKneeHint : output.Mantle.RightKneeHint;
                        hinge = math.normalizesafe(math.lerp(hinge, reference, math.saturate(output.Mantle.ReferenceBendWeight)), hinge);
                        float3 bend = math.normalizesafe(math.lerp(forward, hinge,
                            math.saturate(output.Mantle.KneeHingeWeight)), forward);
                        float3 kneeIk = MantleCycle.KneePoint(leg, hip, foot.Position, bend);
                        float3 reach = math.normalizesafe(foot.Position - hip);
                        float3 plane = math.normalizesafe(kneeIk - hip - reach * math.dot(kneeIk - hip, reach));
                        float flexion = 180f - math.degrees(math.acos(math.clamp(math.dot(
                            math.normalizesafe(hip - kneeIk), math.normalizesafe(foot.Position - kneeIk)), -1f, 1f)));
                        // Match the real-rig oracle: below 15° flexion the knee plane is undefined.
                        // Still measure joint displacement and reach; only its angular pole is excluded.
                        bool bendValid = flexion >= 15f;
                        if (frame > 0)
                        {
                            metrics.KneeStep = math.max(metrics.KneeStep, math.distance(kneeIk, previousKnee[side]) / L);
                            metrics.AnkleStep = math.max(metrics.AnkleStep, math.distance(foot.Position, previousAnkle[side]) / L);
                            if (bendValid && previousBendValid[side])
                                metrics.KneeTurn = math.max(metrics.KneeTurn, math.degrees(math.acos(math.clamp(math.dot(plane, previousBend[side]), -1f, 1f))));
                        }
                        previousKnee[side] = kneeIk; previousAnkle[side] = foot.Position; previousBend[side] = plane;
                        previousBendValid[side] = bendValid;
                        if (left)
                        {
                            float3 right = math.rotate(input.RootRotation, new float3(1, 0, 0));
                            metrics.FeetCrossing = math.max(metrics.FeetCrossing, math.dot(output.LeftFoot.Position - output.RightFoot.Position, right) / L);
                        }
                    }
                    bool trail = left != (plan.LeadLeft != 0);
                    if (!trail && active)
                    {
                        float3 bend = MantleCycle.KneeBend(leg, foot.Position - hip, math.mul(input.RootRotation, output.PelvisRotation));
                        float3 hint = left ? output.Mantle.LeftKneeHint : output.Mantle.RightKneeHint;
                        bend = math.normalizesafe(math.lerp(bend, hint, math.saturate(output.Mantle.ReferenceBendWeight)), bend);
                        float3 knee = MantleCycle.KneePoint(leg, hip, foot.Position, bend);
                        float leadFlexion = MantleCycle.HipFlexion(leg, knee - hip, math.mul(input.RootRotation, output.PelvisRotation));
                        if (leadFlexion > metrics.LeadFlexion)
                        {
                            metrics.LeadFlexion = leadFlexion;
                            metrics.LeadFlexionWhere = $"{(left ? "L" : "R")} t {t:F4} source frames I7 {MantleReference.SourceLowFrame(plan, t):F1}/I15 {MantleReference.SourceHighFrame(plan, t):F1}, planted {foot.Planted}";
                        }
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
                    // Recorded torso rotations replace the walking scalar lean while reference pose weight
                    // is active. Use the same shoulder chain as the motion source for supporting contacts.
                    quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians));
                    float3 hipsInRoot = body.HipsReference + output.PelvisOffsetInRoot;
                    float3 shoulderInRoot = plan.ReferenceDriven != 0 && output.Mantle.ReferenceBendWeight > 0f
                        ? MantleReference.ShoulderInRoot(plan, t, body, arm, hipsInRoot)
                        : MantleCycle.ShoulderInRoot(body, arm, hipsInRoot, output.PelvisRotation, torso);
                    float3 shoulder = input.RootPosition + math.mul(input.RootRotation, shoulderInRoot);
                    float3 palm = left ? output.Mantle.LeftPalm : output.Mantle.RightPalm;
                    float weight = left ? output.Mantle.LeftPalmWeight : output.Mantle.RightPalmWeight;
                    float3 wrist = palm + output.Mantle.PalmNormal * CrawlContact.PalmDepth(arm, body, settings);
                    bool palmPlanted = (left ? output.Mantle.LeftPalmPlanted : output.Mantle.RightPalmPlanted) != 0;
                    // A fully weighted source pose also drives a released hand through its recovery.
                    // Only the explicit contact flag makes that target a supporting palm.
                    if (palmPlanted)
                    {
                        float armRatio = math.distance(shoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm);
                        if (armRatio > metrics.ArmRatio)
                        {
                            metrics.ArmRatio = armRatio;
                            metrics.ArmWhere = $"{(left ? "L" : "R")} t {t:F4} source frames I7 {MantleReference.SourceLowFrame(plan, t):F1}/I15 {MantleReference.SourceHighFrame(plan, t):F1}, palm planted {palmPlanted}, weight {weight:F3}";
                        }
                        metrics.Lockout = math.max(metrics.Lockout, metrics.ArmRatio);
                    }
                    bool scheduledPlant = t >= plan.Times.HandPlant && t < (left ? plan.Times.LeftRelease : plan.Times.RightRelease);
                    if (scheduledPlant && !palmPlanted) metrics.MissingScheduledPalmFrames++;
                    if (palmPlanted)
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
            Debug.Log($"[Mantle] {result.Class} h {height / L:F2} L: T {plan.Duration:F2} s, hand err {metrics.HandError / L:F4} L, arm {metrics.ArmRatio:F3}, leg {metrics.LegRatio:F3}, sole inside {metrics.SoleInside / L:F4} L, root step {metrics.RootStep / L:F3} L, final foot {metrics.FinalFootError / L:F4} L, slowest hips {metrics.SlowestHips:F2} L/s, hips peak {metrics.HipsPeak:F1} g, trail knee >= {metrics.TrailKnee:F0} deg, lead hip flexion {metrics.LeadFlexion:F0} deg, lead knee-trunk {metrics.LeadKneeClearance:F2} thigh, knee first {plan.KneeFirst}, knee step {metrics.KneeStep:F3} L, ankle step {metrics.AnkleStep:F3} L, knee turn {metrics.KneeTurn:F0} deg, feet crossing {metrics.FeetCrossing:F2} L\n  arm@ {metrics.ArmWhere}\n  leg@ {metrics.LegWhere}\n  lead hip@ {metrics.LeadFlexionWhere}");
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
            Assert.That(m.MissingScheduledPalmFrames, Is.Zero, "palm contact was lost before its measured release");
            Assert.That(m.MinimumPalmWeight, Is.GreaterThan(.999f), "palm let go while supporting");
            Assert.That(m.HandError, Is.LessThan(.01f * L), "palm off the edge while supporting");
            Assert.That(m.ArmRatio, Is.LessThanOrEqualTo(1f), "planted arm overstretched");
            Assert.That(m.LegRatio, Is.LessThanOrEqualTo(1.0f), "leg overstretched");
            Assert.That(m.SoleInside, Is.LessThanOrEqualTo(.003f * L), "sole inside the ledge");
            Assert.That(m.RootStep, Is.LessThan(.25f * L), "root teleport");
            Assert.That(m.FinalFootError, Is.LessThan(1e-3f * L), "feet not where the mantle left them");
            // HOLD I7 contains a slow weight transfer and a nearly straight trailing leg. Neither an
            // imposed minimum pelvis speed nor an elbow lockout/tuck is part of the recorded action.
            Assert.That(plan.LeadLeft, Is.Zero, "the requested right foot leads");
            Assert.That(plan.KneeFirst, Is.Zero, "the sole lands without a knee support");
            Assert.That(plan.LeftPalmUsed, Is.EqualTo(1));
            Assert.That(plan.RightPalmUsed, Is.EqualTo(1));
            Assert.That(m.BothHandsAt, Is.GreaterThanOrEqualTo(0f), "both hands never plant together");
            Assert.That(m.RightTopAt, Is.GreaterThan(m.BothHandsAt), "right foot must land after both hands");
            Assert.That(m.LeftTopAt, Is.GreaterThan(m.RightTopAt), "left foot must land after the right");
            Assert.That(m.RightOutsidePalm, Is.GreaterThan(0f), "right sole must land to the right of the right palm");
            Assert.That(m.PlantedTopError, Is.LessThan(.01f * L), "top contact is not on the real surface");
            Assert.That(m.PlantedSoleTilt, Is.LessThan(.1f), "top contact must be sole-down");
            Assert.That(m.HipsPeak, Is.LessThan(21f), "hips acceleration peak");
            // Keep the knee clear of the trunk while allowing the measured wide step.
            // The full measured pelvis frame puts source lead hip flexion at most 115.058° (frame 689),
            // inside the profile's 120° default. Retargeting keeps that profile limit and existing 3° tolerance.
            Assert.That(m.LeadFlexion, Is.LessThanOrEqualTo(settings.MantleHipFlexionDegrees + 3f), "lead hip exceeds the profile limit after retargeting");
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
