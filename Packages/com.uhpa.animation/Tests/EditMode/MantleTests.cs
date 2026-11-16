using NUnit.Framework;
using System.Linq;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;
using GaitMath = UHPA.Gait.GaitMath;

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
        public void EveryAllowedHeightFitsTheFixedPoseCacheAndSamplesFinitely()
        {
            // The inline key store silently ignores a 33rd key (reads return default), so no height may overflow it.
            int planned = 0;
            for (float over = .51f; over <= 1.75f; over += .01f)
            {
                float height = over * L;
                if (height > UHPAMantleQuery.MaximumHeightFraction * H) break;
                float standoff = MantleReference.ApproachStandoff(body, Capsule, height);
                var input = Input();
                var result = Query(new[] { Ledge(height, standoff + .02f * L) }, input);
                if (result.Allowed == 0) continue;
                Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True, over.ToString());
                planned++;
                Assert.That(plan.ReferencePoses.Length, Is.LessThanOrEqualTo(32), "height/leg " + over);
                Assert.That(math.isfinite(plan.Duration) && plan.Duration > 0f, Is.True, "duration at " + over);
                Assert.That(plan.StandingTime, Is.InRange(plan.FirstHandContactTime, 1f), "standing time at " + over);
                for (int i = 0; i <= 40; i++)
                {
                    var key = MantleReference.Sample(plan, i / 40f);
                    Assert.That(math.all(math.isfinite(key.Hips)) && math.all(math.isfinite(key.LeftSole))
                        && math.all(math.isfinite(key.RightSole)) && math.isfinite(key.Pitch) && math.isfinite(key.TorsoHinge),
                        Is.True, "non-finite sample at height/leg " + over + ", t " + i / 40f);
                }
            }
            Assert.That(planned, Is.GreaterThan(20));
        }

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

        [TestCase(0f, 1f)]
        [TestCase(.5f, 1.25f)]
        [TestCase(1f, 1.5f)]
        public void DefaultDurationMeasuresHandContactToStanding(float blend, float expectedSeconds)
        {
            var plan = PlanAtReferenceBlend(blend);
            Assert.That((plan.StandingTime - plan.FirstHandContactTime) * plan.Duration,
                Is.EqualTo(expectedSeconds).Within(1e-5f),
                "the requested duration starts at hand contact, after the walking approach");
            Assert.That(plan.StandingTime, Is.LessThan(1f), "the recorded walk-out continues after standing");
            Assert.That(IsPlannedStanding(plan, plan.StandingTime), Is.True,
                "the timing event must represent both final soles, released hands, and standing hips");
            Assert.That(IsPlannedStanding(plan, plan.StandingTime - .001f / plan.Duration), Is.False,
                "the timing event must be the first standing crossing, not an arbitrary late marker");
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void CustomClimbDurationPreservesThePhysicalApproach(float blend)
        {
            var original = PlanAtReferenceBlend(blend);
            settings.MantleLowClimbSeconds = .8f;
            settings.MantleHighClimbSeconds = 1.8f;
            var custom = PlanAtReferenceBlend(blend);
            Assert.That((custom.StandingTime - custom.FirstHandContactTime) * custom.Duration,
                Is.EqualTo(math.lerp(.8f, 1.8f, blend)).Within(1e-5f));
            float approachSeconds = original.FirstHandContactTime * original.Duration;
            Assert.That(custom.FirstHandContactTime * custom.Duration,
                Is.EqualTo(approachSeconds).Within(1e-5f),
                "changing climb speed must not speed up the walking approach");
            foreach (float fraction in new[] { 0f, .25f, .5f, .75f, 1f })
            {
                float seconds = approachSeconds * fraction;
                float before = seconds / original.Duration, after = seconds / custom.Duration;
                Assert.That(MantleReference.SourceLowFrame(custom, after),
                    Is.EqualTo(MantleReference.SourceLowFrame(original, before)).Within(.001f));
                Assert.That(MantleReference.SourceHighFrame(custom, after),
                    Is.EqualTo(MantleReference.SourceHighFrame(original, before)).Within(.001f));
                Assert.That(MantleReference.EntryBlend(custom, after),
                    Is.EqualTo(MantleReference.EntryBlend(original, before)).Within(1e-6f));
                var a = MantleReference.Sample(original, before);
                var b = MantleReference.Sample(custom, after);
                Assert.That(math.distance(a.Hips, b.Hips), Is.LessThan(1e-5f * L),
                    $"approach fraction {fraction:R}, seconds {seconds:R}, default/custom normalized {before:R}/{after:R}, hips {a.Hips}/{b.Hips}, plant physical {approachSeconds:R}, source low {MantleReference.SourceLowFrame(original, before):R}/{MantleReference.SourceLowFrame(custom, after):R} high {MantleReference.SourceHighFrame(original, before):R}/{MantleReference.SourceHighFrame(custom, after):R}; default keys {DescribeReferenceInterval(original, before)}; custom keys {DescribeReferenceInterval(custom, after)}");
                Assert.That(math.distance(a.LeftSole, b.LeftSole), Is.LessThan(1e-5f * L));
                Assert.That(math.distance(a.RightSole, b.RightSole), Is.LessThan(1e-5f * L));
                Assert.That(b.Pitch, Is.EqualTo(a.Pitch).Within(1e-5f));
                Assert.That(b.PelvisPitch, Is.EqualTo(a.PelvisPitch).Within(1e-5f));
                Assert.That(b.TorsoHinge, Is.EqualTo(a.TorsoHinge).Within(1e-5f));
            }
            foreach (float h in new[] { custom.FirstHandContactTime, custom.Times.HandPlant })
            {
                float nearest = float.MaxValue;
                for (int i = 0; i < custom.ReferencePoses.Length; i++)
                {
                    float key = custom.ReferencePoses[i].Time;
                    if (key != h) nearest = math.min(nearest, math.abs(key-h)*custom.Duration);
                }
                // C1 is local to the adjoining polynomial segments. A fixed stencil can cross an
                // unrelated union key when independently measured low/high clocks nearly coincide.
                float epsilon = math.min(.001f, .1f*nearest);
                float3 fineDelta = HipsJoinRateDelta(custom,h,epsilon*.5f);
                float3 coarseDelta = HipsJoinRateDelta(custom,h,epsilon);
                float fine = math.length(fineDelta)/L;
                float coarse = math.length(coarseDelta)/L;
                // Second-order one-sided stencils have O(h²) error. Eliminate that term before
                // comparing the actual derivative limit, rather than requiring its finite-step bias.
                float limit = math.length((4f*fineDelta-coarseDelta)/3f)/L;
                string where = $"join {(h == custom.FirstHandContactTime ? "FIRST" : "HP")}, nearest key {nearest:R}s, local step {epsilon:R}s; error1/.5/.25/.125ms={math.length(HipsJoinRateDelta(custom,h,.001f))/L:R}/{math.length(HipsJoinRateDelta(custom,h,.0005f))/L:R}/{math.length(HipsJoinRateDelta(custom,h,.00025f))/L:R}/{math.length(HipsJoinRateDelta(custom,h,.000125f))/L:R}; local fine/coarse={fine:R}/{coarse:R}";
                Assert.That(limit, Is.LessThan(.01f), where+$"; extrapolated derivative difference={limit:R}");
                float roundoff = 16f*1.1920929e-7f*math.max(L,math.length(MantleReference.Sample(custom,h).Hips))/(epsilon*L);
                Assert.That(fine, Is.LessThanOrEqualTo(coarse+roundoff), "local derivative estimates must converge within float arithmetic error; "+where);
            }
        }

        private static float3 HipsJoinRateDelta(in UHPAMantlePlan plan, float time, float seconds)
        {
            float step = seconds/plan.Duration;
            float3 at = MantleReference.Sample(plan,time).Hips;
            float3 before = (3f*at-4f*MantleReference.Sample(plan,time-step).Hips
                +MantleReference.Sample(plan,time-2f*step).Hips)/(2f*seconds);
            float3 after = (-3f*at+4f*MantleReference.Sample(plan,time+step).Hips
                -MantleReference.Sample(plan,time+2f*step).Hips)/(2f*seconds);
            return after-before;
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void FirstHandContactUsesTheMeasuredSourceAnchorBeforeFullHandPlant(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            float first = plan.FirstHandContactTime;
            Assert.That(first, Is.GreaterThan(0f).And.LessThan(plan.Times.HandPlant));
            Assert.That(MantleReference.SourceLowFrame(plan, first), Is.EqualTo(580f).Within(.001f));
            Assert.That(MantleReference.SourceHighFrame(plan, first), Is.EqualTo(775f).Within(.001f));
            Assert.That(MantleReference.SourceLowFrame(plan, plan.Times.HandPlant), Is.EqualTo(600f).Within(.001f));
            Assert.That(MantleReference.SourceHighFrame(plan, plan.Times.HandPlant), Is.EqualTo(795f).Within(.001f));
            Assert.That(MantleReference.EntryBlend(plan, 0f), Is.EqualTo(0f));
            Assert.That(MantleReference.EntryBlend(plan, plan.Times.HandPlant), Is.EqualTo(1f));
            Assert.That(plan.ReferencePoses.Length, Is.LessThanOrEqualTo(32));
            bool exact = false;
            for (int key = 0; key < plan.ReferencePoses.Length; key++)
                exact |= math.asuint(plan.ReferencePoses[key].Time) == math.asuint(first);
            Assert.That(exact, Is.True, "FIRST contact needs an exact body key, separate from full hand plant");
            foreach (float fraction in new[] { 0f, .25f, .5f, .75f, 1f })
            {
                Assert.That(MantleReference.SourceLowFrame(plan, first * fraction),
                    Is.EqualTo(math.lerp(500f, 580f, fraction)).Within(.001f));
                Assert.That(MantleReference.SourceHighFrame(plan, first * fraction),
                    Is.EqualTo(math.lerp(676f, 775f, fraction)).Within(.001f));
            }
            const float dt = .001f;
            float step = dt / plan.Duration;
            float at = MantleReference.EntryBlend(plan, first);
            float rateBefore = (3f*at - 4f*MantleReference.EntryBlend(plan,first-step)
                + MantleReference.EntryBlend(plan,first-2f*step))/(2f*dt);
            float rateAfter = (-3f*at + 4f*MantleReference.EntryBlend(plan,first+step)
                - MantleReference.EntryBlend(plan,first+2f*step))/(2f*dt);
            Assert.That(math.abs(rateAfter-rateBefore), Is.LessThan(.01f), "entry capture must remain moving continuously through FIRST contact");
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void CustomProfileRetimingPreservesEveryCachedSourcePhaseAndEntryEnvelope(float blend)
        {
            var original = PlanAtReferenceBlend(blend);
            foreach (bool reverse in new[] { false, true })
            {
                settings.MantleLowClimbSeconds = reverse ? 3f : .25f;
                settings.MantleHighClimbSeconds = reverse ? .25f : 3f;
                var custom = PlanAtReferenceBlend(blend);
                Assert.That(custom.ReferencePoses.Length, Is.EqualTo(original.ReferencePoses.Length));
                for (int key = 0; key < original.ReferencePoses.Length; key++)
                {
                    float before = original.ReferencePoses[key].Time, after = custom.ReferencePoses[key].Time;
                    Assert.That(MantleReference.SourceLowFrame(custom, after),
                        Is.EqualTo(MantleReference.SourceLowFrame(original, before)).Within(.001f),
                        $"low source phase at cached key {key}, default/custom time {before:R}/{after:R}");
                    Assert.That(MantleReference.SourceHighFrame(custom, after),
                        Is.EqualTo(MantleReference.SourceHighFrame(original, before)).Within(.001f),
                        $"high source phase at cached key {key}, default/custom time {before:R}/{after:R}");
                    Assert.That(MantleReference.EntryBlend(custom, after),
                        Is.EqualTo(MantleReference.EntryBlend(original, before)).Within(1e-5f));
                }
                Assert.That(MantleReference.SourceLowFrame(custom, custom.HandApexTime),
                    Is.EqualTo(MantleReference.SourceLowFrame(original, original.HandApexTime)).Within(.001f));
                Assert.That(MantleReference.SourceHighFrame(custom, custom.HandApexTime),
                    Is.EqualTo(MantleReference.SourceHighFrame(original, original.HandApexTime)).Within(.001f));
                float low = 500f, high = 676f;
                for (int sample = 0; sample <= 200; sample++)
                {
                    float time = sample / 200f;
                    float nextLow = MantleReference.SourceLowFrame(custom, time);
                    float nextHigh = MantleReference.SourceHighFrame(custom, time);
                    Assert.That(math.isfinite(nextLow) && math.isfinite(nextHigh), Is.True);
                    Assert.That(nextLow, Is.GreaterThanOrEqualTo(low - 1e-4f));
                    Assert.That(nextHigh, Is.GreaterThanOrEqualTo(high - 1e-4f));
                    low = nextLow; high = nextHigh;
                }
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void WalkingLegsRemainLiveUntilTheirMeasuredCaptureAndJoinContinuously(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            var mantle = new UHPAGaitState();
            var walking = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0,1,0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                DeltaTime = 1f/240f, ActualVelocity = plan.Into*.8f*L
            };
            GaitCycle.Initialize(ref mantle,body,settings,input);
            GaitCycle.Initialize(ref walking,body,settings,input);
            for (int i = 0; i < 120; i++)
            {
                input.RootPosition += input.ActualVelocity*input.DeltaTime;
                GaitCycle.Step(ref mantle,body,settings,input,out _);
                GaitCycle.Step(ref walking,body,settings,input,out _);
            }
            float phaseBefore = mantle.Phase;
            const float epsSeconds = .0001f;
            float eps = epsSeconds/plan.Duration;
            float capture = plan.FootCaptureTime;
            float target = (capture-2f*eps)*plan.Duration;
            int ticks = (int)math.ceil(target*240f);
            Assert.That(ticks, Is.GreaterThan(0).And.LessThan(10000));
            float elapsed = 0f;
            var ankles = new float3[5,2];
            var hips = new float3[5];
            for (int tick = 1; tick <= ticks+4; tick++)
            {
                float seconds = tick <= ticks ? (tick == ticks ? target : math.min(target,tick/240f))
                    : target+(tick-ticks)*epsSeconds;
                float time = tick == ticks+2 ? capture : seconds/plan.Duration;
                float3 previous = input.RootPosition;
                input.DeltaTime = seconds-elapsed;
                Assert.That(input.DeltaTime, Is.GreaterThan(0f));
                MantleCycle.SampleRoot(plan,time,out input.RootPosition,out input.RootRotation);
                input.ActualVelocity = (input.RootPosition-previous)/input.DeltaTime;
                input.Mantle = new UHPAMantleCommand { Active=1, Time=time, Plan=plan };
                GaitCycle.Step(ref mantle,body,settings,input,out var actual);
                input.Mantle = default;
                GaitCycle.Step(ref walking,body,settings,input,out var expected);
                if (tick <= ticks+2)
                {
                    Assert.That(math.distance(actual.LeftFoot.Position,expected.LeftFoot.Position), Is.LessThan(1e-5f*L));
                    Assert.That(math.distance(actual.RightFoot.Position,expected.RightFoot.Position), Is.LessThan(1e-5f*L));
                    Assert.That(math.distance(actual.PelvisOffsetInRoot,expected.PelvisOffsetInRoot), Is.LessThan(1e-5f*L));
                    Assert.That(math.degrees(math.angle(actual.PelvisRotation,expected.PelvisRotation)), Is.LessThan(.01f));
                    Assert.That(actual.Mantle.ReferenceLegBendWeight, Is.EqualTo(0f));
                    Assert.That(mantle.Phase, Is.EqualTo(walking.Phase).Within(1e-6f));
                }
                if (tick == ticks+2)
                {
                    Assert.That(mantle.Mantle.LegsCaptured, Is.EqualTo(1));
                    Assert.That(mantle.Mantle.LegCaptureTime, Is.EqualTo(capture));
                    Assert.That(math.abs(mantle.Phase-phaseBefore), Is.GreaterThan(1e-5f), "walking phase must continue during the approach");
                }
                if (tick >= ticks)
                {
                    int k = tick-ticks;
                    ankles[k,0] = actual.LeftFoot.Position; ankles[k,1] = actual.RightFoot.Position;
                    hips[k] = input.RootPosition+math.rotate(input.RootRotation,body.HipsReference+actual.PelvisOffsetInRoot);
                }
                elapsed = seconds;
            }
            foreach (int direction in new[] {-1,1})
            {
                int fine=2+direction, coarse=2+2*direction;
                for (int side=0; side<2; side++)
                    Assert.That(math.distance(ankles[fine,side],ankles[2,side]),
                        Is.LessThanOrEqualTo(.8f*math.distance(ankles[coarse,side],ankles[2,side])+1e-5f*L),
                        $"late capture ankle side {side}, direction {direction}");
                Assert.That(math.distance(hips[fine],hips[2]),
                    Is.LessThanOrEqualTo(.8f*math.distance(hips[coarse],hips[2])+1e-5f*L),
                    $"late capture hips direction {direction}");
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void WorldEntryPhaseAndPalmTangentsMatchTheSourceEndpoints(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            Assert.That(MantleReference.EntryPhase(plan,0f), Is.EqualTo(0f));
            Assert.That(MantleReference.EntryPhase(plan,plan.HandApexTime), Is.EqualTo(1f));
            const float h = .0001f;
            float finiteRate = (4f*MantleReference.EntryPhase(plan,h)-MantleReference.EntryPhase(plan,2f*h))
                /(2f*h*plan.Duration);
            Assert.That(MantleReference.EntryPhaseRateAtStart(plan), Is.EqualTo(finiteRate).Within(.001f));
            foreach (bool left in new[] { false,true })
            foreach (bool outgoing in new[] { true,false })
            {
                float t = outgoing ? 0f : plan.HandApexTime;
                float sign = outgoing ? 1f : -1f;
                // The smaller stencil loses precision when subtracting metre-scale float palms.
                // This resolved stencil remains inside the measured initial/outgoing or apex/incoming
                // source segment, including mixed-height source575.88/high769.90.
                float3 derivative = NumericalPalmPhaseDerivative(plan,t,left,outgoing,.0008f);
                float3 expected = MantleReference.EntryPalmTangent(plan,t,left,outgoing);
                string diagnostic = $"source palm derivative side {left}, outgoing {outgoing}, time {t:R}, expected {expected}, numerical {derivative}, low/high {MantleReference.SourceLowFrame(plan,t):R}/{MantleReference.SourceHighFrame(plan,t):R}";
                foreach (float step in new[] {.00005f,.0001f,.0002f,.0004f,.0008f})
                    diagnostic += $" [h={step:R} err={math.distance(expected,NumericalPalmPhaseDerivative(plan,t,left,outgoing,step)):R}, lowSpan={MantleReference.SourceLowFrame(plan,t+sign*2f*step):R}, highSpan={MantleReference.SourceHighFrame(plan,t+sign*2f*step):R}]";
                // The eased approach reach (quadratic in time up to the apex) is strongly curved, so the one-sided
                // stencil's truncation error grows with its step while small steps lose float precision on
                // metre-scale palms: accept the best resolved stencil.
                float best = math.distance(expected,derivative);
                foreach (float step in new[] {.0001f,.0002f,.0004f})
                    best = math.min(best, math.distance(expected,NumericalPalmPhaseDerivative(plan,t,left,outgoing,step)));
                Assert.That(best, Is.LessThan(.001f*L), diagnostic);
            }
        }

        private static float3 NumericalPalmPhaseDerivative(in UHPAMantlePlan plan, float t,
            bool left, bool outgoing, float step)
        {
            float sign = outgoing ? 1f : -1f;
            float phase = MantleReference.EntryPhase(plan,t);
            float x1 = MantleReference.EntryPhase(plan,t+sign*step)-phase;
            float x2 = MantleReference.EntryPhase(plan,t+sign*2f*step)-phase;
            float3 at = MantleReference.Palm(plan,t,left);
            float3 slope1 = (MantleReference.Palm(plan,t+sign*step,left)-at)/x1;
            float3 slope2 = (MantleReference.Palm(plan,t+sign*2f*step,left)-at)/x2;
            return (x2*slope1-x1*slope2)/(x2-x1);
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void LiveTrunkCorrectionKeepsBothActualShouldersReachableAndTheNeckInsideTheCap(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            float3 hips = float3.zero, spine = new float3(0,.25f,0)*L;
            float3 leftOffset = new float3(-.2f,.4f,0)*L, rightOffset = new float3(.2f,.4f,0)*L;
            float reach = (float)((math.sqrt(plan.ReferenceArmMinimumSquared.x)+math.sqrt(plan.ReferenceArmMaximumSquared.x))*.5);
            float3 leftWrist = spine+leftOffset-new float3(0,reach,0);
            reach = (float)((math.sqrt(plan.ReferenceArmMinimumSquared.y)+math.sqrt(plan.ReferenceArmMaximumSquared.y))*.5);
            float3 rightWrist = spine+rightOffset-new float3(0,reach,0);
            quaternion lean = quaternion.RotateX(math.radians(120f));
            float3 neck = spine+math.rotate(lean,new float3(0,.55f*L,0));
            float3 left = spine+math.rotate(lean,leftOffset), right = spine+math.rotate(lean,rightOffset);
            Assert.That(MantleReference.TryLiveTrunkHinge(plan,hips,spine,neck,left,right,leftWrist,rightWrist,
                true,true,out float angle), Is.True);
            quaternion correction = quaternion.RotateX(angle);
            float3 actualNeck = spine+math.rotate(correction,neck-spine);
            Assert.That(math.abs(math.atan2(actualNeck.z-hips.z,actualNeck.y-hips.y)),
                Is.LessThanOrEqualTo(plan.PeakPitch+1e-5f));
            foreach (bool isLeft in new[] {false,true})
            {
                float3 shoulder = spine+math.rotate(correction,(isLeft?left:right)-spine);
                float span2 = math.lengthsq(shoulder-(isLeft?leftWrist:rightWrist));
                int side = isLeft?0:1;
                Assert.That(span2, Is.GreaterThanOrEqualTo((float)plan.ReferenceArmMinimumSquared[side]-1e-6f*L*L));
                Assert.That(span2, Is.LessThanOrEqualTo((float)plan.ReferenceArmMaximumSquared[side]+1e-6f*L*L));
            }
            Assert.That(MantleReference.TryLiveTrunkHinge(plan,hips,spine,spine+new float3(0,.55f*L,0),
                spine+leftOffset,spine+rightOffset,leftWrist,rightWrist,true,true,out float unchanged), Is.True);
            Assert.That(unchanged, Is.EqualTo(0f), "a valid live body must retain its measured pose");
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void SourceKneeAnticipationReachesTheDerivedHipLimitWithC2EventBoundaries(float blend)
        {
            var plan=PlanAtReferenceBlend(blend);
            float start=plan.PoleAnticipationStartTime, peak=plan.PoleAnticipationPeakTime, end=plan.PoleAnticipationEndTime;
            Assert.That(start,Is.LessThan(peak));Assert.That(peak,Is.LessThan(end));
            if(blend==0f||blend==1f)
            {
                float[] times={start,peak,end};float[] frames=blend==0f?new[]{615f,645f,705f}:new[]{825f,855f,885f};
                for(int k=0;k<3;k++) Assert.That(blend==0f?MantleReference.SourceLowFrame(plan,times[k]):MantleReference.SourceHighFrame(plan,times[k]),
                    Is.EqualTo(frames[k]).Within(.001f));
            }
            Assert.That(MantleReference.KneePoleAnticipation(plan,start),Is.EqualTo(0f));
            Assert.That(MantleReference.KneePoleAnticipation(plan,end),Is.EqualTo(0f));
            Assert.That(MantleReference.KneePoleAnticipation(plan,peak),Is.EqualTo(plan.RightPoleAnticipation));
            var raw=plan;raw.RightPoleAnticipation=0f;
            GaitCycle.ReferenceLegGoalForPlan(plan,body,settings,peak,false,out var hips,out var pelvis,out var ankle);
            var leg=body.RightLeg;
            float3 reach=ankle-hips-math.rotate(pelvis,leg.UpperReference-body.HipsReference);
            float3 before=MantleReference.KneeBend(raw,peak,leg,false,reach);
            quaternion inverse=math.inverse(plan.Rotation);
            float3 expected=math.rotate(plan.Rotation,MantleCycle.LimitHipPole(leg,math.rotate(inverse,reach),
                math.rotate(inverse,before),math.mul(inverse,pelvis),settings.MantleHipFlexionDegrees));
            Assert.That(math.distance(MantleReference.KneeBend(plan,peak,leg,false,reach),expected),Is.LessThan(1e-5f),
                "the middle-key adaptation must be derived from the actual goal and existing hip cap");
            foreach(bool rising in new[]{true,false})
            {
                float boundary=rising?start:end, direction=rising?1f:-1f;
                float step=(rising?peak-start:end-peak)*.001f;
                float first=math.abs(MantleReference.KneePoleAnticipation(plan,boundary+direction*step));
                float second=math.abs(MantleReference.KneePoleAnticipation(plan,boundary+direction*2f*step));
                Assert.That(first,Is.LessThanOrEqualTo(.2f*second+1e-8f),"C2 entry/exit must approach zero cubically");
                float nearPeak=math.abs(MantleReference.KneePoleAnticipation(plan,peak-direction*step)-plan.RightPoleAnticipation);
                float farther=math.abs(MantleReference.KneePoleAnticipation(plan,peak-direction*2f*step)-plan.RightPoleAnticipation);
                Assert.That(nearPeak,Is.LessThanOrEqualTo(.2f*farther+1e-7f),"C2 peak must join without a derivative kick");
            }
            foreach(float time in new[]{start,peak,end})
            {
                var a=MantleReference.Sample(plan,time);var b=MantleReference.Sample(raw,time);
                Assert.That(math.all(math.asuint(a.Hips)==math.asuint(b.Hips)),Is.True);
                Assert.That(math.all(math.asuint(a.LeftSole)==math.asuint(b.LeftSole)),Is.True);
                Assert.That(math.all(math.asuint(a.RightSole)==math.asuint(b.RightSole)),Is.True);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LowerBodyHybridRetainsIndependentI1GeometryAndI7UpperChannels(int sample)
        {
            float height=.623590517f*L;
            var input=Input();var result=Query(new[]{Ledge(height,Capsule+.05f*L)},input);
            Assert.That(result.Allowed,Is.EqualTo(1));
            Assert.That(MantleCycle.TryPlan(result,body,settings,input,out var plan),Is.True);
            Assert.That(MantleReference.LowerReferenceBlend(plan),Is.EqualTo(1f));
            var upper=PlanAtReferenceBlend(0f);
            float[] frames={540f,645f,735f,570f+75f*16f/82f,570f+75f*47f/82f};
            float time=TimeAtLowSourceFrame(plan,frames[sample]);
            float upperTime=TimeAtLowSourceFrame(upper,frames[sample]);
            Assert.That(MantleReference.SourceLowFrame(plan,time),Is.EqualTo(frames[sample]).Within(.001f));
            var source=SourceSample(plan,time);var upperSource=SourceSample(upper,upperTime);
            float3[][] expectedVectors={
                new[]{new float3(0f,1.09423272467f,-1.13783050701f),new float3(0.0373398562073f,0.11939084623f,-1.28046139738f),new float3(-0.114157525364f,0.156659018581f,-0.909598019749f),new float3(-0.0215219473761f,-0.515122118406f,-0.00701684929095f),new float3(-0.0291834125973f,-0.44934745231f,0.251193994346f),new float3(-0.0573008704504f,-0.979448474173f,-0.14022946006f),new float3(-0.0195167987063f,-0.932967110354f,0.225831056947f)},
                new[]{new float3(-0.026434314565f,1.02571702756f,-0.375861667694f),new float3(0.0158994226341f,0.720167123058f,0.0477262275896f),new float3(-0.0961457350074f,0.13776548671f,-0.605186760894f),new float3(0.0325603671815f,0.144545620291f,0.493872061781f),new float3(-0.0350338466888f,-0.504465001139f,0.100751771576f),new float3(-0.049104791511f,-0.325137899632f,0.40812307559f),new float3(0.0217271082677f,-0.868363545716f,-0.213860273507f)},
                new[]{new float3(-0.0071507211886f,1.19141803177f,-0.239464163217f),new float3(0.0131206250626f,0.716668697771f,0.0639577929359f),new float3(-0.11771503312f,0.224603632649f,-0.509843301181f),new float3(-0.0117877695793f,-0.0628619970068f,0.511637220191f),new float3(-0.0231769987138f,-0.512140911566f,-0.0551157027952f),new float3(-0.0722222321686f,-0.487993139543f,0.287503592545f),new float3(-0.0180707335113f,-0.953570593582f,-0.254460774356f)},
                new[]{new float3(-0.0461738637248f,1.06251599554f,-0.780672557252f),new float3(0.077338164636f,0.423107282423f,-0.869151191784f),new float3(-0.0907658085866f,0.11224632499f,-0.61831395104f),new float3(0.0842526295724f,-0.392961217884f,0.323026628799f),new float3(0.0171848484098f,-0.467295210928f,0.217262730567f),new float3(0.028771312876f,-0.642245055315f,-0.0885606493791f),new float3(0.0501487706231f,-0.947433328354f,0.162440621059f)},
                new[]{new float3(-0.0387673624626f,1.11043583629f,-0.58539003148f),new float3(0.0510884003119f,0.765213360998f,-0.166189293658f),new float3(-0.0918196800606f,0.114729570688f,-0.617828965915f),new float3(0.069288021747f,0.107104117398f,0.499590938011f),new float3(-0.00124454500749f,-0.507946792914f,0.0886100103838f),new float3(-0.0026901178297f,-0.363407182969f,0.409796955394f),new float3(0.0394935630062f,-0.977521557924f,-0.0230351520079f)}
            };
            quaternion[][] expectedRotations={
                new[]{new quaternion(0.0150336997394f,-0.000792436021733f,0.01297249033f,0.999802517706f),new quaternion(-0.000869608780074f,-0.0488515785902f,-0.00480304385782f,0.998794121839f),new quaternion(-0.00894576347436f,0.00530956714919f,0.0376596907296f,0.999236473267f)},
                new[]{new quaternion(-0.084058096891f,-0.105832308623f,0.0870722340002f,0.986991481658f),new quaternion(-0.0532255619563f,-0.0895942964872f,-0.0446171243747f,0.99355383035f),new quaternion(0.0711359209339f,0.0197651486108f,0.0153786366351f,0.997152203622f)},
                new[]{new quaternion(0.0699759403149f,-0.092590654267f,0.06409634533f,0.991172032008f),new quaternion(0.00858423570121f,-0.0932448817277f,-0.021189726816f,0.995380680145f),new quaternion(0.355064447989f,0.0150398118754f,0.0888182699403f,0.930491459798f)},
                new[]{new quaternion(0.00490939851783f,-0.0143010872832f,0.00395870280797f,0.99987784523f),new quaternion(0.402053735301f,0.015117165137f,-0.108826883413f,0.908999986081f),new quaternion(-0.0125755056651f,0.0133014614573f,-0.0155505949251f,0.999711511776f)},
                new[]{new quaternion(-0.0893942832961f,-0.0733969601482f,0.0819400577398f,0.989902710014f),new quaternion(-0.170415557879f,-0.0474605859387f,-0.0426230432244f,0.983305296742f),new quaternion(-0.00298505493194f,0.0138413784624f,-0.0107875300916f,0.999841554889f)}
            };
            // The approved lower-body source frame uses I7's whole-body XZ origin. Preserve
            // independent I1 body-relative geometry, while retaining its measured absolute height.
            float3 delta=SourceField<float3>(upperSource,"Hips")-expectedVectors[sample][0];
            delta.y=0f;
            for(int k=0;k<3;k++) expectedVectors[sample][k]+=delta;
            string[] vectors={"Hips","RightAnkle","LeftAnkle","RightKnee","LeftKnee","RightReach","LeftReach"};
            string[] rotations={"PelvisRotation","RightFootRotation","LeftFootRotation"};
            for(int k=0;k<vectors.Length;k++) Assert.That(math.distance(SourceField<float3>(source,vectors[k]),expectedVectors[sample][k]),Is.LessThan(1e-5f),vectors[k]);
            for(int k=0;k<rotations.Length;k++) Assert.That(math.distance(SourceField<quaternion>(source,rotations[k]).value,expectedRotations[sample][k].value),Is.LessThan(1e-5f),rotations[k]);
            // After the last hand lets go the lower box takes its trunk from the measured I1 take (the I7
            // trunk folds ~87 degrees); before that window both tracks share the loaded I7 trunk.
            bool trunkFromI1=frames[sample]>=540f+420f*(MantleReference.LeftRelease-.05f);
            foreach(string field in trunkFromI1?new[]{"LeftClavicleMotion","RightClavicleMotion"}:new[]{"SpineRotation","ChestRotation","LeftClavicleMotion","RightClavicleMotion"})
                Assert.That(math.distance(SourceField<quaternion>(source,field).value,SourceField<quaternion>(upperSource,field).value),Is.LessThan(1e-5f),field);
            foreach(string field in new[]{"LeftArmReach","RightArmReach","LeftPalm","RightPalm"})
                Assert.That(math.distance(SourceField<float3>(source,field),SourceField<float3>(upperSource,field)),Is.LessThan(1e-5f),field);
        }

        [TestCase(.623590517f)]
        [TestCase(.66f)]
        [TestCase(.7f)]
        public void LowerHybridKeepsMeasuredHeightAndSequentialFloorDepartureInNativePlans(float heightOverLeg)
        {
            float height=heightOverLeg*L;var input=Input();var result=Query(new[]{Ledge(height,Capsule+.05f*L)},input);
            Assert.That(MantleCycle.TryPlan(result,body,settings,input,out var managed),Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result,body,settings,input,out var native),Is.True);
            foreach(var plan in new[]{managed,native})
            {
                float expected=math.saturate((MantleReference.SourceHeightOverLeg-heightOverLeg)/(MantleReference.SourceHeightOverLeg-.623590517f));
                Assert.That(MantleReference.LowerReferenceBlend(plan),Is.EqualTo(expected).Within(1e-6f));
                Assert.That(plan.Times.TrailOff,Is.GreaterThan(plan.Times.LeadOn),"the I1 trail foot stays on the floor until the lead foot reaches the low box");
                Assert.That(plan.ReferencePoses.Length,Is.LessThanOrEqualTo(32));
                Assert.That((plan.StandingTime-plan.FirstHandContactTime)*plan.Duration,Is.EqualTo(1f).Within(1e-5f));
            }
            Assert.That(native.Times.TrailOff,Is.EqualTo(managed.Times.TrailOff).Within(1e-6f));
            Assert.That(native.TrailRiseTime,Is.EqualTo(managed.TrailRiseTime).Within(1e-6f));
        }

        private static float3 LegCaptureOffsetSample(in UHPAMantleState state,in UHPAMantlePlan plan,float time)
            => (float3)typeof(GaitCycle).GetMethod("LegCaptureOffset",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
                .Invoke(null,new object[]{state,plan,time});

        [Test]
        public void CapturedHipCorrectionMatchesItsOnsetAndVanishesWithItsVelocityAtHandPlant()
        {
            var plan=PlanAtReferenceBlend(.5f);
            var state=new UHPAMantleState{LegCaptureTime=plan.FootCaptureTime,
                LegStartHipOffset=new float3(.01f,.03f,-.02f)*L,LegStartHipVelocity=new float3(.04f,-.02f,.03f)*L};
            Assert.That(math.distance(LegCaptureOffsetSample(state,plan,state.LegCaptureTime),state.LegStartHipOffset),Is.LessThan(1e-6f*L));
            Assert.That(math.length(LegCaptureOffsetSample(state,plan,plan.Times.HandPlant)),Is.EqualTo(0f));
            const float dt=.0001f;float step=dt/plan.Duration;
            float3 at=LegCaptureOffsetSample(state,plan,state.LegCaptureTime);
            float3 onset=(-3f*at+4f*LegCaptureOffsetSample(state,plan,state.LegCaptureTime+step)
                -LegCaptureOffsetSample(state,plan,state.LegCaptureTime+2f*step))/(2f*dt);
            Assert.That(math.distance(onset,state.LegStartHipVelocity),Is.LessThan(.001f*L));
            float3 end=(-4f*LegCaptureOffsetSample(state,plan,plan.Times.HandPlant-step)
                +LegCaptureOffsetSample(state,plan,plan.Times.HandPlant-2f*step))/(2f*dt);
            Assert.That(math.length(end),Is.LessThan(.001f*L));
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void WalkingHandKeepsItsMappedShoulderOriginUntilTheReferenceTorsoFinishes(float blend)
        {
            using var mapped=new HumanoidTestRig();
            var definitions=mapped.Definition.Bones.ToList();
            foreach(bool left in new[]{false,true})
            {
                var t=new GameObject(left?"MappedLeftClavicle":"MappedRightClavicle").transform;
                t.SetParent(mapped.Root.transform,false);
                t.localPosition=new Vector3(left?-.15f:.15f,1.5f,0);
                definitions.Add(new BoneDefinition(left?BoneRole.LeftShoulder:BoneRole.RightShoulder,
                    t.name,t.localPosition,t.localRotation));
            }
            mapped.Definition.Configure(definitions,"mantle-walking-shoulder-fade-regression");
            Assert.That(RigBinder.TryBind(mapped.Root.transform,mapped.Definition,out var binding,out _),Is.True);
            using var data=UHPARigData.Bake(HumanoidMeasurements.Capture(binding));
            Assert.That(data.Body.HasLeftClavicle&&data.Body.HasRightClavicle,Is.True);
            var source=new UHPAGaitMotionSource(data,settings);
            var plan=PlanAtReferenceBlend(blend);
            var pose=new UHPAPoseInput();
            var input=new UHPAGaitInput
            {
                RootRotation=quaternion.identity,GroundNormal=new float3(0,1,0),
                SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,
                Grounded=1,HasGroundedSample=1,DeltaTime=1f/120f
            };
            for(int i=0;i<60;i++){source.SetInput(input);source.Fill(ref pose,input.DeltaTime);}
            int activeLastFrame=(int)math.ceil(plan.Duration/input.DeltaTime);
            int frames=activeLastFrame+120;
            int walkingHandFrames=0;
            for(int i=0;i<frames;i++)
            {
                float time=math.min(1f,i*input.DeltaTime/plan.Duration);
                MantleCycle.SampleRoot(plan,time,out input.RootPosition,out input.RootRotation);
                // Emit the exact final reference frame before returning control to walking.
                // Skipping t=1 leaves the last captured hand weight positive throughout inertia.
                input.Mantle=i<=activeLastFrame?new UHPAMantleCommand{Active=1,Time=time,Plan=plan}:default;
                source.SetInput(input);source.Fill(ref pose,input.DeltaTime);
                var output=source.Output;
                foreach(bool left in new[]{false,true})
                {
                    float handWeight=left?output.Mantle.LeftPalmWeight:output.Mantle.RightPalmWeight;
                    var arm=left?pose.LeftArm:pose.RightArm;
                    if(output.Mantle.ReferenceBendWeight>0f&&handWeight<=0f)
                    {
                        walkingHandFrames++;
                        Assert.That(arm.UsesShoulderTarget,Is.True,
                            "returning the hand to walking must retain the still-evaluated reference clavicle");
                        Assert.That(arm.ShoulderTargetWeight,Is.EqualTo(1f));
                        Assert.That(math.all(math.isfinite(arm.ShoulderPosition)),Is.True);
                    }
                }
            }
            Assert.That(walkingHandFrames,Is.GreaterThan(0),"the test must exercise hand-weight zero before the torso fade ends");
        }

        [Test]
        public void MeasuredShortShinRemainsInItsPhysicalAnnulusAboveTheTopAfterCrossing()
        {
            using var measuredRig=new HumanoidTestRig();ConfigureMeasuredZombieLegs(measuredRig);
            using var measured=UHPARigData.Bake(HumanoidMeasurements.Capture(measuredRig.Binding));
            var anatomy=measured.Body;var leg=anatomy.RightLeg;float l=anatomy.MinimumLegReach;
            var query=Input();query.CapsuleRadius=.15f*anatomy.Height;
            float height=.7f*l;
            var boxes=new[]{Ledge(height,query.CapsuleRadius+.05f*l)};
            var faces=new UHPAMantleFaceHits();
            for(int k=0;k<UHPAMantleQuery.FaceRayCount;k++) faces[k]=Cast(boxes,UHPAMantleQuery.FaceRay(anatomy,query,k));
            var face=UHPAMantleQuery.Face(query,faces);var tops=new UHPAMantleTopHits();
            for(int k=0;k<UHPAMantleQuery.TopRayCount;k++) tops[k]=Cast(boxes,UHPAMantleQuery.TopRay(anatomy,settings,query,face,k));
            var hit=UHPAMantleQuery.Evaluate(anatomy,settings,query,faces,tops);
            Assert.That(hit.Allowed,Is.EqualTo(1),hit.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(hit,anatomy,settings,query,out var plan),Is.True);
            float crossing=MantleReference.FreeFootCrossingTime(plan,false);
            float lo=crossing,hi=plan.Times.LeadOn;
            for(int i=0;i<30;i++){float mid=(lo+hi)*.5f;if(MantleReference.SourceLowFrame(plan,mid)<633.5558f)lo=mid;else hi=mid;}
            float failingPhase=hi;
            Assert.That(failingPhase,Is.GreaterThan(crossing).And.LessThan(plan.Times.LeadOn));
            float near=math.sqrt(leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength
                +2f*leg.UpperLength*leg.LowerLength*math.cos(leg.FlexionLimitsRadians.y));
            float far=math.sqrt(leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength
                +2f*leg.UpperLength*leg.LowerLength*math.cos(leg.FlexionLimitsRadians.x));
            foreach(float time in new[]{crossing,failingPhase,(crossing+plan.Times.LeadOn)*.5f})
            {
                float length=settings.FootLengthHeightFraction*anatomy.Height;
                quaternion foot=MantleReference.ReferenceFootRotation(plan,time,leg,settings,false,length);
                quaternion sole=math.mul(foot,math.inverse(leg.EndRotationInRoot));
                float bottom=float.MaxValue;
                for(int k=0;k<4;k++) bottom=math.min(bottom,math.rotate(sole,FootClearance.SoleOffset(leg,length,k)).y);
                float3 joint=new float3(0,height-bottom+.06f,-2f*l);
                float3 raw=joint+new float3(0,-.06f,.08f);
                Assert.That(math.distance(joint,raw),Is.LessThan(near),"the input must reproduce the short-shin near-hole");
                Assert.That(MantleReference.TryProjectFreeAnkle(plan,time,leg,false,joint,raw,foot,length,out var projected),Is.True);
                Assert.That(math.distance(joint,projected),Is.GreaterThanOrEqualTo(near).And.LessThanOrEqualTo(far));
                Assert.That(FootClearance.MinimumHeight(projected,foot,leg,length,plan.EdgePoint,plan.TopNormal),Is.GreaterThanOrEqualTo(-1e-6f*l));
                Assert.That(math.dot(projected-raw,plan.Into),Is.EqualTo(0f).Within(1e-6f*l));
            }
        }

        [TestCase(.623590517f)]
        [TestCase(.7f)]
        public void ActualZombieProportionsKeepTheLowBodySmoothAndTheWarpedFreeLegReachable(float heightOverLeg)
        {
            var anatomy=MantleMeasuredBodyFixtures.ExactZombieBody043752();
            Assert.That(anatomy.LeftLeg.UpperLength,Is.EqualTo(.324180573f));
            Assert.That(anatomy.RightLeg.UpperLength,Is.EqualTo(.323540032f));
            float l=anatomy.MinimumLegReach,height=heightOverLeg*l;
            var query=Input();query.CapsuleRadius=.15f*anatomy.Height;
            float standoff=MantleReference.ApproachStandoff(anatomy,query.CapsuleRadius,height);
            var boxes=new[]{Ledge(height,standoff)};var faces=new UHPAMantleFaceHits();
            for(int k=0;k<UHPAMantleQuery.FaceRayCount;k++) faces[k]=Cast(boxes,UHPAMantleQuery.FaceRay(anatomy,query,k));
            var face=UHPAMantleQuery.Face(query,faces);var tops=new UHPAMantleTopHits();
            for(int k=0;k<UHPAMantleQuery.TopRayCount;k++) tops[k]=Cast(boxes,UHPAMantleQuery.TopRay(anatomy,settings,query,face,k));
            var hit=UHPAMantleQuery.Evaluate(anatomy,settings,query,faces,tops);
            Assert.That(hit.Allowed,Is.EqualTo(1),hit.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(hit,anatomy,settings,query,out var plan),Is.True);
            var state=new UHPAGaitState();
            var input=new UHPAGaitInput
            {
                RootPosition=new float3(0,.928414643f,0),RootRotation=quaternion.identity,
                GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,
                SupportDeltaRotation=quaternion.identity,Grounded=1,HasGroundedSample=1,DeltaTime=1f/120f
            };
            GaitCycle.Initialize(ref state,anatomy,settings,input);
            for(int k=0;k<60;k++) GaitCycle.Step(ref state,anatomy,settings,input,out _);
            float previousSeconds=0f;float3 previousHips=default,previousVelocity=default;
            float peak=0f;int accelerationSamples=0,warpedSamples=0;
            string where="";
            int frames=(int)math.ceil(plan.Duration*120f);
            for(int frame=1;frame<=frames;frame++)
            {
                float seconds=math.min(plan.Duration,frame/120f),time=seconds/plan.Duration;
                float3 previousRoot=input.RootPosition;
                input.DeltaTime=seconds-previousSeconds;
                MantleCycle.SampleRoot(plan,time,out input.RootPosition,out input.RootRotation);
                input.ActualVelocity=(input.RootPosition-previousRoot)/input.DeltaTime;
                input.Mantle=new UHPAMantleCommand{Active=1,Time=time,Plan=plan};
                GaitCycle.Step(ref state,anatomy,settings,input,out var output);
                float source=MantleReference.SourceLowFrame(plan,time);
                float3 hip=input.RootPosition+math.rotate(input.RootRotation,anatomy.HipsReference+output.PelvisOffsetInRoot);
                float3 velocity=(hip-previousHips)/input.DeltaTime;
                if(frame>2&&source>=578f&&source<=603f)
                {
                    float acceleration=math.length(velocity-previousVelocity)/input.DeltaTime/9.81f;
                    accelerationSamples++;
                    if(acceleration>peak){peak=acceleration;where=$"source {source:R}, t {time:R}, hips {hip}, frame {frame}";}
                }
                if(source>=630f&&source<=638f)
                {
                    warpedSamples++;
                    var foot=output.RightFoot;var leg=anatomy.RightLeg;
                    Assert.That(foot.Planted,Is.EqualTo(0),"the witness is after crossing and before right landing");
                    float3 joint=hip+math.rotate(math.mul(input.RootRotation,output.PelvisRotation),leg.UpperReference-anatomy.HipsReference);
                    float span=math.distance(joint,foot.Position);
                    float minimum=math.sqrt(leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength
                        +2f*leg.UpperLength*leg.LowerLength*math.cos(leg.FlexionLimitsRadians.y));
                    float maximum=math.sqrt(leg.UpperLength*leg.UpperLength+leg.LowerLength*leg.LowerLength
                        +2f*leg.UpperLength*leg.LowerLength*math.cos(leg.FlexionLimitsRadians.x));
                    Assert.That(span,Is.GreaterThanOrEqualTo(minimum-1e-5f*l).And.LessThanOrEqualTo(maximum+1e-5f*l),
                        $"actual Zombie post-warp goal at source {source:R}, joint {joint}, ankle {foot.Position}");
                }
                previousVelocity=velocity;previousHips=hip;previousSeconds=seconds;
            }
            Assert.That(accelerationSamples,Is.GreaterThan(1));
            Assert.That(warpedSamples,Is.GreaterThan(1));
            Assert.That(peak,Is.LessThan(21f),"the low source580→600 body must keep the existing physical acceleration guard; "+where);
        }

        [TestCase(.7f)]
        [TestCase(MantleReference.SourceHeightOverLeg)]
        [TestCase(MantleReference.HighHeightOverLeg)]
        public void FloorLaunchUsesTheMeasuredHipSocketDeltaOnlyAcrossTheLedge(float heightOverLeg)
        {
            var anatomy=MantleMeasuredBodyFixtures.ExactZombieBody043752();float l=anatomy.MinimumLegReach;
            float height=heightOverLeg*l;var query=Input();query.CapsuleRadius=.15f*anatomy.Height;
            var boxes=new[]{Ledge(height,query.CapsuleRadius+.05f*l)};var faces=new UHPAMantleFaceHits();
            for(int k=0;k<UHPAMantleQuery.FaceRayCount;k++) faces[k]=Cast(boxes,UHPAMantleQuery.FaceRay(anatomy,query,k));
            var face=UHPAMantleQuery.Face(query,faces);var tops=new UHPAMantleTopHits();
            for(int k=0;k<UHPAMantleQuery.TopRayCount;k++) tops[k]=Cast(boxes,UHPAMantleQuery.TopRay(anatomy,settings,query,face,k));
            var hit=UHPAMantleQuery.Evaluate(anatomy,settings,query,faces,tops);
            Assert.That(MantleCycle.TryPlan(hit,anatomy,settings,query,out var plan),Is.True);
            Assert.That(math.distance(plan.ReferenceHipsReference,anatomy.HipsReference),Is.LessThan(1e-6f));
            // Independent performer bind sockets, measured from canonical source frame0.
            float3 i7=new float3(.094679318852f,-.002295469321f,.003796331959f);
            float3 i1=new float3(.094723397264f,.002073599991f,-.002651966798f);
            float3 i15=new float3(.094729268102f,-.001634246708f,.002747678412f);
            float3 rightSocket=math.lerp(math.lerp(i7,i1,MantleReference.LowerReferenceBlend(plan)),i15,MantleReference.ReferenceBlend(plan));
            quaternion yaw=quaternion.RotateY(math.radians(63f));var turned=plan;
            turned.Rotation=math.mul(yaw,plan.Rotation);turned.Right=math.rotate(yaw,plan.Right);
            turned.Into=math.rotate(yaw,plan.Into);turned.EdgePoint=math.rotate(yaw,plan.EdgePoint);
            foreach(bool left in new[]{false,true})
            {
                var leg=left?anatomy.LeftLeg:anatomy.RightLeg;float3 socket=left?-rightSocket:rightSocket;
                float off=left?plan.Times.TrailOff:plan.Times.LeadOff;
                float3 delta=leg.UpperReference-anatomy.HipsReference-socket*l;
                float3 expected=plan.Right*math.dot(plan.Right,math.rotate(math.mul(plan.Rotation,MantleReference.PelvisRotation(plan,off)),delta));
                var neutral=plan;neutral.ReferenceHipsReference=leg.UpperReference-socket*l;
                foreach(float time in new[]{0f,off*.5f,off})
                {
                    float length=settings.FootLengthHeightFraction*anatomy.Height;
                    float3 actual=MantleReference.FloorReferenceAnkle(plan,time,leg,settings,left,length);
                    float3 sourceAligned=MantleReference.FloorReferenceAnkle(neutral,time,leg,settings,left,length);
                    Assert.That(math.distance(actual-sourceAligned,expected),Is.LessThan(1e-6f*l));
                    Assert.That(actual.y,Is.EqualTo(sourceAligned.y).Within(1e-6f*l));
                    Assert.That(math.dot(actual-sourceAligned,plan.Into),Is.EqualTo(0f).Within(1e-6f*l));
                    float3 rotated=MantleReference.FloorReferenceAnkle(turned,time,leg,settings,left,length);
                    Assert.That(math.distance(rotated,math.rotate(yaw,actual)),Is.LessThan(1e-5f*l));
                }
            }
        }

        private static float TimeAtLowSourceFrame(in UHPAMantlePlan plan,float frame)
        {
            float lo=0f,hi=1f;
            for(int i=0;i<30;i++){float mid=(lo+hi)*.5f;if(MantleReference.SourceLowFrame(plan,mid)<frame)lo=mid;else hi=mid;}
            return hi;
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void LowerRiseAndToeCrossingStayOnTheirMeasuredSourcePhasesAcrossProfiles(float lowerWeight)
        {
            float height=math.lerp(MantleReference.SourceHeightOverLeg,.623590517f,lowerWeight)*L;
            var query=Input();var hit=Query(new[]{Ledge(height,Capsule+.05f*L)},query);
            Assert.That(MantleCycle.TryPlan(hit,body,settings,query,out var original),Is.True);
            settings.MantleLowClimbSeconds=.8f;settings.MantleHighClimbSeconds=1.8f;
            Assert.That(MantleCycle.TryPlan(hit,body,settings,query,out var custom),Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(hit,body,settings,query,out var native),Is.True);
            float rise=math.lerp(615f,570f+75f*16f/82f,lowerWeight);
            float crossing=math.lerp(630f,570f+75f*47f/82f,lowerWeight);
            foreach(var plan in new[]{original,custom,native})
            {
                Assert.That(MantleReference.SourceLowFrame(plan,plan.LeadRiseTime),Is.EqualTo(rise).Within(.001f));
                Assert.That(MantleReference.SourceLowFrame(plan,plan.LeadCrossTime),Is.EqualTo(crossing).Within(.001f));
                Assert.That(plan.LeadRiseTime,Is.LessThan(plan.LeadCrossTime));
                Assert.That(plan.LeadCrossTime,Is.LessThan(plan.Times.LeadOn));
                Assert.That(MantleReference.FreeFootContactBlend(plan,plan.LeadRiseTime,false),Is.EqualTo(0f).Within(1e-5f));
                Assert.That(MantleReference.FreeFootContactBlend(plan,plan.LeadCrossTime,false),Is.EqualTo(1f).Within(1e-5f));
                if(lowerWeight==1f)
                {
                    Assert.That(MantleReference.SourceLowerFrame(plan,plan.LeadRiseTime),Is.EqualTo(824f).Within(.001f));
                    Assert.That(MantleReference.SourceLowerFrame(plan,plan.LeadCrossTime),Is.EqualTo(855f).Within(.001f));
                }
            }
            Assert.That(native.LeadRiseTime,Is.EqualTo(custom.LeadRiseTime).Within(1e-6f));
            Assert.That(native.LeadCrossTime,Is.EqualTo(custom.LeadCrossTime).Within(1e-6f));
        }

        private static float3 IndependentNeutralSourceWrist(in UHPAMantlePlan plan,float time,
            in UHPABodyData anatomy,bool left)
        {
            var arm=left?anatomy.LeftArm:anatomy.RightArm;
            var source=SourceSample(plan,time);
            var arms=typeof(MantleReference).GetMethod("ArmSource",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
                .Invoke(null,new object[]{plan,time});
            quaternion pelvis=SourceField<quaternion>(source,"PelvisRotation");
            quaternion spine=SourceField<quaternion>(source,"SpineRotation");
            quaternion chest=SourceField<quaternion>(source,"ChestRotation");
            float3 shoulder=math.rotate(pelvis,anatomy.SpineReference-anatomy.HipsReference)
                +math.rotate(spine,anatomy.ChestReference-anatomy.SpineReference);
            if(left?anatomy.HasLeftClavicle:anatomy.HasRightClavicle)
            {
                float3 pivot=left?anatomy.LeftClavicleReference:anatomy.RightClavicleReference;
                shoulder+=math.rotate(chest,pivot-anatomy.ChestReference)
                    +math.rotate(math.mul(chest,SourceField<quaternion>(arms,left?"LeftClavicleMotion":"RightClavicleMotion")),arm.UpperReference-pivot);
            }
            else shoulder+=math.rotate(chest,arm.UpperReference-anatomy.ChestReference);
            float3 upper=SourceField<float3>(arms,left?"LeftElbow":"RightElbow");
            float3 reach=SourceField<float3>(arms,left?"LeftArmReach":"RightArmReach");
            return math.rotate(plan.Rotation,shoulder+math.normalizesafe(upper)*arm.UpperLength
                +math.normalizesafe(reach-upper)*arm.LowerLength);
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void GripWidthMatchesTheActualSourceProportionsAndPreservesTheCapturedMidpoint(float blend)
        {
            var plan=PlanAtReferenceBlend(blend);float time=plan.Times.HandPlant;
            float3 left=IndependentNeutralSourceWrist(plan,time,body,true),right=IndependentNeutralSourceWrist(plan,time,body,false);
            float depth=math.dot(plan.TopNormal,plan.Right)*(CrawlContact.PalmDepth(body.RightArm,body,settings)-CrawlContact.PalmDepth(body.LeftArm,body,settings));
            Assert.That(math.dot(plan.RightPalm-plan.LeftPalm,plan.Right),Is.EqualTo(math.dot(right-left,plan.Right)-depth).Within(1e-5f*L));
            Assert.That(plan.ReferenceGripWidthDelta.x+plan.ReferenceGripWidthDelta.y,Is.EqualTo(0f).Within(1e-6f*L));
            float rawMid=math.lerp((.065849711f-.301359383f)*.5f,(.501027869f-.278765422f)*.5f,blend)*L;
            Assert.That(math.dot((plan.LeftPalm+plan.RightPalm)*.5f-plan.EdgePoint,plan.Right),Is.EqualTo(rawMid).Within(1e-5f*L));
            Assert.That(plan.LeftPalm.y,Is.EqualTo(plan.EdgePoint.y).Within(1e-5f*L));
            Assert.That(plan.RightPalm.y,Is.EqualTo(plan.EdgePoint.y).Within(1e-5f*L));
        }

        private static float SourcePhase(in UHPAMantlePlan plan,float time)
            => math.lerp((MantleReference.SourceLowFrame(plan,time)-540f)/420f,
                (MantleReference.SourceHighFrame(plan,time)-676f)/464f,MantleReference.ReferenceBlend(plan));
        private static float TimeAtSourcePhase(in UHPAMantlePlan plan,float phase)
        {
            float lo=0f,hi=1f;
            for(int i=0;i<30;i++){float mid=(lo+hi)*.5f;if(SourcePhase(plan,mid)<phase)lo=mid;else hi=mid;}
            return hi;
        }
        private static float GripRetargetWeight(in UHPAMantlePlan plan,float time,bool left)
        {
            var raw=plan;raw.LeftPalm-=plan.Right*plan.ReferenceGripWidthDelta.x;
            raw.RightPalm-=plan.Right*plan.ReferenceGripWidthDelta.y;raw.ReferenceGripWidthDelta=float2.zero;
            float delta=left?plan.ReferenceGripWidthDelta.x:plan.ReferenceGripWidthDelta.y;
            return math.dot(MantleReference.Palm(plan,time,left)-MantleReference.Palm(raw,time,left),plan.Right)/delta;
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void GripWidthUnloadsContinuouslyOnTheMeasuredSourceRecoveryAcrossProfiles(float blend)
        {
            var original=PlanAtReferenceBlend(blend);
            settings.MantleLowClimbSeconds=.8f;settings.MantleHighClimbSeconds=1.8f;
            var custom=PlanAtReferenceBlend(blend);
            foreach(bool left in new[]{false,true})
            {
                float delta=left?original.ReferenceGripWidthDelta.x:original.ReferenceGripWidthDelta.y;
                Assert.That(math.abs(delta),Is.GreaterThan(1e-5f*L),"the fixture must actually adapt grip width");
                float release=left?original.Times.LeftRelease:original.Times.RightRelease;
                float start=SourcePhase(original,release);
                float end=math.lerp(left?240f/420f:165f/420f,left?299f/464f:209f/464f,blend);
                float previous=1f;
                for(int k=0;k<=20;k++)
                {
                    float phase=math.lerp(start,end,k/20f);
                    float before=TimeAtSourcePhase(original,phase),after=TimeAtSourcePhase(custom,phase);
                    float weight=GripRetargetWeight(original,before,left);
                    Assert.That(weight,Is.InRange(-1e-4f,1.0001f));
                    Assert.That(weight,Is.LessThanOrEqualTo(previous+1e-4f));
                    Assert.That(GripRetargetWeight(custom,after,left),Is.EqualTo(weight).Within(1e-4f));
                    previous=weight;
                }
                Assert.That(GripRetargetWeight(original,release,left),Is.EqualTo(1f).Within(1e-4f));
                Assert.That(GripRetargetWeight(original,TimeAtSourcePhase(original,end),left),Is.EqualTo(0f).Within(1e-4f));
                float phaseStep=(end-start)*.001f;
                float nearStart=1f-GripRetargetWeight(original,TimeAtSourcePhase(original,start+phaseStep),left);
                float fartherStart=1f-GripRetargetWeight(original,TimeAtSourcePhase(original,start+2f*phaseStep),left);
                Assert.That(math.abs(nearStart),Is.LessThanOrEqualTo(.4f*math.abs(fartherStart)+1e-4f),"recovery starts with zero source-phase velocity");
            }
        }

        [TestCase(0f)]
        [TestCase(.25f)]
        [TestCase(.5f)]
        [TestCase(.75f)]
        [TestCase(1f)]
        public void CompositeSwingUsesItsOwnActualDepartureAndLandingAcrossProfiles(float blend)
        {
            foreach(bool customProfile in new[]{false,true})
            {
                settings.MantleLowClimbSeconds=customProfile?.8f:1f;
                settings.MantleHighClimbSeconds=customProfile?1.8f:1.5f;
                var managed=PlanAtReferenceBlend(blend);var query=Input();
                var hit=Query(new[]{Ledge(managed.Height,Capsule+.05f*L)},query);
                Assert.That(UHPATraversalPlanner.TryPlanMantle(hit,body,settings,query,out var native),Is.True);
                foreach(var plan in new[]{managed,native})
                foreach(bool left in new[]{false,true})
                {
                    float off=left?plan.Times.TrailOff:plan.Times.LeadOff;
                    float on=left?plan.Times.TrailOn:plan.Times.LeadOn;
                    Assert.That(MantleReference.SourceSwingProgress(plan,off,left),Is.EqualTo(0f));
                    Assert.That(MantleReference.SourceSwingProgress(plan,on,left),Is.EqualTo(1f));
                    Assert.That(MantleReference.SourceSwingProgress(plan,math.max(0f,off-.001f),left),Is.EqualTo(0f));
                    Assert.That(MantleReference.SourceSwingProgress(plan,math.min(1f,on+.001f),left),Is.EqualTo(1f));
                    float previous=0f;
                    for(int sample=0;sample<=100;sample++)
                    {
                        float progress=MantleReference.SourceSwingProgress(plan,math.lerp(off,on,sample/100f),left);
                        Assert.That(math.isfinite(progress),Is.True);
                        Assert.That(progress,Is.InRange(0f,1f));
                        Assert.That(progress,Is.GreaterThanOrEqualTo(previous-1e-6f));previous=progress;
                    }
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HandReleaseProxiesUseTheMeasuredQuietAnchorsAndRetainSupportThroughRightLanding(bool high)
        {
            var plan=PlanAtReferenceBlend(high?1f:0f);
            float right=high?MantleReference.SourceHighFrame(plan,plan.Times.RightRelease):MantleReference.SourceLowFrame(plan,plan.Times.RightRelease);
            float left=high?MantleReference.SourceHighFrame(plan,plan.Times.LeftRelease):MantleReference.SourceLowFrame(plan,plan.Times.LeftRelease);
            Assert.That(right,Is.EqualTo(high?835f:660f).Within(.001f));
            Assert.That(left,Is.EqualTo(high?900f:680f).Within(.001f)); // low: lead decision 2026-11-10, hands release as the rise begins
            Assert.That(plan.Times.RightRelease,Is.GreaterThan(plan.Times.HandPlant));
            Assert.That(plan.Times.LeftRelease,Is.GreaterThan(plan.Times.LeadOn),"the left hand must support until the right foot reaches the box");
            Assert.That(math.distance(MantleReference.Palm(plan,plan.Times.HandPlant,true),plan.LeftPalm),Is.LessThan(1e-5f*L));
            Assert.That(math.distance(MantleReference.Palm(plan,plan.Times.HandPlant,false),plan.RightPalm),Is.LessThan(1e-5f*L));
        }

        private static string DescribeReferenceInterval(in UHPAMantlePlan plan, float time)
        {
            int index = 0;
            while (index < plan.ReferencePoses.Length - 2 && time > plan.ReferencePoses[index + 1].Time) index++;
            string description = "";
            for (int i = math.max(0, index - 1); i <= math.min(plan.ReferencePoses.Length - 1, index + 2); i++)
            {
                var key = plan.ReferencePoses[i];
                description += $"[{i}] {key.Time:R}/{key.Time * plan.Duration:R}s hips {key.Hips} hinge {key.TorsoHinge:R} source {MantleReference.SourceLowFrame(plan, key.Time):R}/{MantleReference.SourceHighFrame(plan, key.Time):R}; ";
            }
            return description;
        }

        private bool IsPlannedStanding(in UHPAMantlePlan plan, float time)
        {
            var pose = MantleReference.Sample(plan, time);
            return time >= MantleReference.RecenterOn(plan)
                && time > math.max(plan.Times.LeftRelease, plan.Times.RightRelease)
                && math.distance(pose.LeftSole, plan.TrailLanding) < 1e-5f * L
                && math.distance(pose.RightSole, plan.LeadLanding) < 1e-5f * L
                && math.abs(pose.Hips.y - plan.HipStandHeight) <= .01f * L;
        }

        [Test]
        public void OldProfilesUseTheNewClimbDefaults()
        {
            settings.MantleLowClimbSeconds = settings.MantleHighClimbSeconds = 0f;
            UHPAGaitValidation.Validate(ref settings);
            Assert.That(settings.MantleLowClimbSeconds, Is.EqualTo(1f));
            Assert.That(settings.MantleHighClimbSeconds, Is.EqualTo(1.5f));
            var low = PlanAtReferenceBlend(0f);
            var high = PlanAtReferenceBlend(1f);
            Assert.That((low.StandingTime - low.FirstHandContactTime) * low.Duration, Is.EqualTo(1f).Within(1e-5f));
            Assert.That((high.StandingTime - high.FirstHandContactTime) * high.Duration, Is.EqualTo(1.5f).Within(1e-5f));
        }

        [TestCase(0f)]
        [TestCase(63f)]
        public void HipPoleLimitKeepsTheAnkleAndBothBoneLengths(float yaw)
        {
            // Independent sphere intersection: equal .5 m bones and a .6 m forward ankle
            // put the knee on a .4 m circle at z=.3. The 120 degree sagittal limit
            // intersects it at y=.3/sqrt(3), leaving the remaining radius sideways.
            using var analyticRig = new HumanoidTestRig();
            analyticRig.Binding[BoneRole.LeftUpperLeg].position = new Vector3(-.15f, 1f, 0f);
            analyticRig.Binding[BoneRole.LeftLowerLeg].position = new Vector3(-.15f, .5f, 0f);
            analyticRig.Binding[BoneRole.LeftFoot].position = new Vector3(-.15f, 0f, 0f);
            using var analyticBaked = UHPARigData.Bake(HumanoidMeasurements.Capture(analyticRig.Binding));
            var leg = analyticBaked.Body.LeftLeg;
            quaternion pelvis = quaternion.RotateY(math.radians(yaw));
            float3 ankle = math.rotate(pelvis, new float3(0, 0, .6f));
            float3 pole = math.rotate(pelvis, new float3(0, 1, 0));
            float3 originalKnee = MantleCycle.KneePoint(leg, float3.zero, ankle, pole);
            Assert.That(MantleCycle.HipFlexion(leg, originalKnee, pelvis), Is.GreaterThan(120f));
            float3 limited = MantleCycle.LimitHipPole(leg, ankle, pole, pelvis, 120f);
            float3 knee = MantleCycle.KneePoint(leg, float3.zero, ankle, limited);
            float3 local = math.rotate(math.inverse(pelvis), knee);
            Assert.That(math.length(limited), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(math.dot(limited, math.normalize(ankle)), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(math.length(knee), Is.EqualTo(.5f).Within(1e-5f));
            Assert.That(math.distance(knee, ankle), Is.EqualTo(.5f).Within(1e-5f));
            Assert.That(local.y, Is.EqualTo(.3f / math.sqrt(3f)).Within(1e-5f));
            Assert.That(local.z, Is.EqualTo(.3f).Within(1e-5f));
            Assert.That(math.abs(local.x), Is.EqualTo(math.sqrt(.16f - .03f)).Within(1e-5f));
            Assert.That(MantleCycle.HipFlexion(leg, knee, pelvis), Is.EqualTo(120f).Within(.001f));

            float3 feasible = math.rotate(pelvis, new float3(0, -1, 0));
            float3 unchanged = MantleCycle.LimitHipPole(leg, ankle, feasible, pelvis, 120f);
            Assert.That(math.distance(unchanged, feasible), Is.LessThan(1e-6f),
                "a feasible knee must retain its existing plane");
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
                float crossing = left ? plan.TrailCrossTime : plan.LeadCrossTime;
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

        [TestCase(false, .8f)]
        [TestCase(false, 1.7f)]
        [TestCase(true, .8f)]
        [TestCase(true, 1.7f)]
        public void RetimingKeepsFootAdaptationBetweenTheRecordedRiseAndCrossing(bool high, float seconds)
        {
            settings.MantleLowClimbSeconds = settings.MantleHighClimbSeconds = seconds;
            var plan = PlanAtReferenceBlend(high ? 1f : 0f);
            foreach (bool left in new[] { false, true })
            {
                // Extracted rise frames and the accepted source-space 80% floor-to-touchdown crossing.
                float riseFrame = high ? (left ? 915f : 855f) : (left ? 735f : 615f);
                float crossFrame = high ? (left ? 941.2f : 869.6f) : (left ? 783f : 630f);
                float rise = TimeAtSourceFrame(plan, riseFrame, high);
                float crossing = TimeAtSourceFrame(plan, crossFrame, high);
                Assert.That(MantleReference.FreeFootContactBlend(plan, rise, left),
                    Is.EqualTo(0f).Within(1e-5f), "retiming advanced contact adaptation before the recorded rise");
                Assert.That(MantleReference.FreeFootContactBlend(plan, crossing, left),
                    Is.EqualTo(1f).Within(1e-5f), "retiming moved full contact adaptation away from the source crossing");
                Assert.That(left ? plan.TrailRiseTime : plan.LeadRiseTime,
                    Is.EqualTo(rise).Within(1e-5f));
                Assert.That(left ? plan.TrailCrossTime : plan.LeadCrossTime,
                    Is.EqualTo(crossing).Within(1e-5f));
            }
        }

        private static float TimeAtSourceFrame(in UHPAMantlePlan plan, float frame, bool high)
        {
            float lower = 0f, upper = 1f;
            for (int i = 0; i < 25; i++)
            {
                float middle = (lower + upper) * .5f;
                float source = high ? MantleReference.SourceHighFrame(plan, middle)
                    : MantleReference.SourceLowFrame(plan, middle);
                if (source < frame) lower = middle; else upper = middle;
            }
            return (lower + upper) * .5f;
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
            Assert.That((MantleReference.RecenterOff(plan) - plan.Times.LeadOn) * plan.Duration,
                Is.GreaterThanOrEqualTo(1f / 60f), "initial right forefoot support must survive a rendered frame");
            Assert.That((math.max(plan.Times.LeftRelease, plan.Times.RightRelease) - plan.Times.HandPlant) * plan.Duration,
                Is.GreaterThanOrEqualTo(1f / 60f), "compression must retain an observable supporting palm interval");
            Assert.That(MantleReference.SourceLowFrame(plan, 0f), Is.EqualTo(500f).Within(1e-3f));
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
            float previousLow = 500f, previousHigh = 676f;
            int samples = (int)math.ceil(plan.Duration / .008342f);
            for (int i = 0; i <= samples; i++)
            {
                float time = i / (float)samples;
                float low = MantleReference.SourceLowFrame(plan, time);
                float high = MantleReference.SourceHighFrame(plan, time);
                Assert.That(math.isfinite(low) && math.isfinite(high), Is.True);
                Assert.That(low, Is.InRange(500f, 960f));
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

        [TestCase(500f, -.014268080f, 1.099712813f, -1.121839808f, -.088366688f, .114428066f, -1.211131070f)]
        [TestCase(520f, -.003414108f, 1.078683242f, -.964279282f, -.099517801f, .164358322f, -1.174059100f)]
        [TestCase(540f, 0f, 1.083999020f, -.835243796f, -.109382422f, .245367422f, -.888452281f)]
        public void WalkingPrefixRetainsMeasuredSourcePositionsAndTheExisting540Join(float frame,
            float hx, float hy, float hz, float ax, float ay, float az)
        {
            var plan = PlanAtReferenceBlend(0f);
            float join = MantleReference.ReferenceKeyTime(plan, 0, false);
            float lo = 0f, hi = join;
            for (int i = 0; i < 30; i++)
            {
                float mid = (lo + hi) * .5f;
                if (MantleReference.SourceLowFrame(plan, mid) < frame) lo = mid;
                else hi = mid;
            }
            float time = hi;
            Assert.That(MantleReference.SourceLowFrame(plan, time), Is.EqualTo(frame).Within(.001f));
            var source = SourceSample(plan, time);
            Assert.That(math.distance(SourceField<float3>(source, "Hips"), new float3(hx, hy, hz)), Is.LessThan(1e-6f));
            Assert.That(math.distance(SourceField<float3>(source, "LeftAnkle"), new float3(ax, ay, az)), Is.LessThan(1e-6f));
            Assert.That(join, Is.GreaterThan(0f).And.LessThan(plan.Times.HandPlant));
            Assert.That(MantleReference.SourceLowFrame(plan, plan.Times.LeadOn), Is.EqualTo(645f).Within(.001f));
            Assert.That(MantleReference.SourceLowFrame(plan, 1f), Is.EqualTo(960f).Within(.001f));
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void WalkingStartAndFaceQueryUseTheMeasuredHeightAwareStandoff(float blend)
        {
            float height = math.lerp(MantleReference.SourceHeightOverLeg, MantleReference.HighHeightOverLeg, blend) * L;
            // Independent captured hip depths: I7 frame500 and I15 frame676, in leg lengths.
            float expected = math.max(Capsule, math.lerp(1.121839808f, 1.618875629f, blend) * L + body.HipsReference.z);
            float distance = MantleReference.ApproachStandoff(body, Capsule, height);
            Assert.That(distance, Is.EqualTo(expected).Within(1e-5f * L));
            Assert.That(MantleReference.ApproachQueryDistance(body, Capsule), Is.GreaterThanOrEqualTo(distance));
            var input = Input();
            var result = Query(new[] { Ledge(height, distance) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), "the face query must reach the measured walking start");
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var plan), Is.True);
            Assert.That(plan.ReferencePoses.Length, Is.LessThanOrEqualTo(32), "the fixed native pose cache must not truncate event keys");
            Assert.That(MantleReference.SourceLowFrame(plan, 0f), Is.EqualTo(500f).Within(.001f));
            Assert.That(MantleReference.SourceHighFrame(plan, 0f), Is.EqualTo(676f).Within(.001f));
            Assert.That((plan.StandingTime - plan.FirstHandContactTime) * plan.Duration,
                Is.EqualTo(math.lerp(1f, 1.5f, blend)).Within(1e-5f));
        }

        private static object SourceSample(in UHPAMantlePlan plan, float time)
            => typeof(MantleReference).GetMethod("Source", System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { plan, time });

        private static T SourceField<T>(object sample, string field)
            => (T)sample.GetType().GetField(field).GetValue(sample);

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void SourceInterpolationRetainsEveryPopulatedChannel(float weight)
        {
            var type = typeof(MantleReference).GetNestedType("SourceKey", System.Reflection.BindingFlags.NonPublic);
            var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            object a = System.Activator.CreateInstance(type), b = System.Activator.CreateInstance(type);
            int index = 0;
            foreach (var field in fields)
            {
                index++;
                if (field.FieldType == typeof(float))
                { field.SetValue(a, .1f * index); field.SetValue(b, .3f + .2f * index); }
                else if (field.FieldType == typeof(float3))
                { field.SetValue(a, new float3(index, -index * .2f, .3f)); field.SetValue(b, new float3(-index * .4f, .6f, index)); }
                else if (field.FieldType == typeof(quaternion))
                { field.SetValue(a, quaternion.EulerXYZ(.01f * index, -.02f * index, .03f)); field.SetValue(b, quaternion.EulerXYZ(-.03f * index, .01f, .02f * index)); }
                else Assert.Fail($"Uncovered source channel type: {field.Name}");
            }
            const float requestedTime = .417f;
            object actual = typeof(MantleReference).GetMethod("Interpolate", System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { a, b, weight, requestedTime });
            foreach (var field in fields)
            {
                object value = field.GetValue(actual), first = field.GetValue(a), last = field.GetValue(b);
                if (field.Name == "T") Assert.That((float)value, Is.EqualTo(requestedTime));
                else if (weight == 0f || weight == 1f)
                    Assert.That(value, Is.EqualTo(weight == 0f ? first : last), $"endpoint channel {field.Name}");
                else if (field.FieldType == typeof(float))
                    Assert.That((float)value, Is.EqualTo(((float)first + (float)last) * .5f).Within(1e-6f), field.Name);
                else if (field.FieldType == typeof(float3))
                    Assert.That(math.distance((float3)value, ((float3)first + (float3)last) * .5f), Is.LessThan(1e-5f), field.Name);
                else
                {
                    var qa = (quaternion)first; var qb = (quaternion)last;
                    float4 second = math.dot(qa.value, qb.value) < 0f ? -qb.value : qb.value;
                    float4 midpoint = math.normalize(qa.value + second);
                    Assert.That(math.abs(math.dot(((quaternion)value).value, midpoint)), Is.GreaterThan(1f - 1e-6f), field.Name);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CapturedFootClavicleAndAnkleChannelsMatchIndependentSourceKeys(bool high)
        {
            var plan = PlanAtReferenceBlend(high ? 1f : 0f);
            float time = MantleReference.ReferenceKeyTime(plan, 2, high);
            // Independent canonical f615 / f825 extraction, global FootD and chest-relative collar motion.
            quaternion foot = high ? new quaternion(.244886412f, .209755443f, -.199585473f, .925310185f)
                : new quaternion(-.038984121f, .417522716f, .127309999f, .898858823f);
            quaternion collar = high ? new quaternion(-.021769317f, -.140585253f, .048549107f, .988637885f)
                : new quaternion(-.008347865f, -.347905072f, -.009813974f, .937441230f);
            float3 ankle = high ? new float3(.168426209f, .582554748f, -.474331932f)
                : new float3(.393269261f, .878827880f, -.356145694f);
            quaternion captured = math.mul(math.inverse(plan.Rotation),
                math.mul(MantleReference.CapturedFootRotation(plan, time, body.RightLeg, false), math.inverse(body.RightLeg.EndRotationInRoot)));
            Assert.That(math.abs(math.dot(captured.value, foot.value)), Is.GreaterThan(1f - 1e-6f));
            Assert.That(math.abs(math.dot(MantleReference.ClavicleMotion(plan, time, false).value, collar.value)),
                Is.GreaterThan(1f - 1e-6f));
            Assert.That(math.distance(SourceField<float3>(SourceSample(plan, time), "RightAnkle"), ankle), Is.LessThan(1e-6f));
            Assert.That(math.distance(MantleReference.ReferenceLegReach(plan, time, body.RightLeg, false),
                math.normalize(SourceField<float3>(SourceSample(plan, time), "RightKnee")) * body.RightLeg.UpperLength
                + math.normalize(SourceField<float3>(SourceSample(plan, time), "RightReach")
                    - SourceField<float3>(SourceSample(plan, time), "RightKnee")) * body.RightLeg.LowerLength), Is.LessThan(1e-6f));
        }

        [Test]
        public void DenseHighArmPreludeRetainsPalmChannelsBetweenMeasuredKeys()
        {
            var plan = PlanAtReferenceBlend(1f);
            float sourceTime = TimeAtSourceFrame(plan, 678f, true);
            // Palm() traverses the recorded approach hand path with a quadratic ease on plan time up to the reach apex.
            float easeEnd = math.lerp(plan.Times.HandPlant, plan.HandApexTime, MantleReference.ReferenceBlend(plan));
            float time = sourceTime < easeEnd ? easeEnd * math.sqrt(sourceTime / easeEnd) : sourceTime;
            // Independent dense-arm JSON, halfway between captured raw676 and raw680.
            var first = new[] { new float3(-.355183492f, .973586446f, -1.603672360f),
                new float3(.311064227f, 1.023985625f, -1.432958955f) };
            var next = new[] { new float3(-.357238939f, .973575906f, -1.553471016f),
                new float3(.299587510f, 1.024572163f, -1.400844112f) };
            var plant = new[] { new float3(-.278765422f, 1.489459654f, -.024114090f),
                new float3(.501027869f, 1.482565230f, .017472762f) };
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                float3 delta = ((first[side] + next[side]) * .5f - plant[side]) * L;
                float3 expected = (left ? plan.LeftPalm : plan.RightPalm)
                    + plan.Right * delta.x + new float3(0, delta.y, 0) + plan.Into * delta.z;
                Assert.That(math.distance(MantleReference.Palm(plan, time, left), expected),
                    Is.LessThan(1e-5f * L), "dense arm interpolation must not drop the measured palm channel");
            }
        }

        private static void ConfigureMeasuredZombieLegs(HumanoidTestRig target)
        {
            target.Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (bool left in new[] { false, true })
            {
                var upper = target.Binding[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg];
                var lower = target.Binding[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
                var foot = target.Binding[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                upper.SetPositionAndRotation(new Vector3(left ? -.15f : .15f, 1, 0), Quaternion.identity);
                lower.SetPositionAndRotation(upper.position + Vector3.down * .324180573f, Quaternion.identity);
                foot.SetPositionAndRotation(lower.position + Vector3.down * .139101475f, Quaternion.identity);
            }
            target.Definition.Configure(target.Definition.Bones.Select(bone =>
            {
                var copy = bone.WithAxes(bone.PrimaryAxis, target.Binding[bone.Role].InverseTransformDirection(Vector3.forward));
                if (bone.Role != BoneRole.LeftFoot && bone.Role != BoneRole.RightFoot) return copy;
                return copy.WithSupportOffset(Vector3.down * .0604657f).WithSolePoints(new[]
                {
                    new Vector3(.04187404f, -.06046551f, -.09932467f),
                    new Vector3(-.01020393f, -.06046547f, .1853543f),
                    new Vector3(.1021966f, -.0604655f, .1853543f),
                    new Vector3(-.1250666f, -.0604655f, .1853543f)
                });
            }), "measured-zombie-annulus-floor-regression");
        }

        [TestCase(0f)]
        [TestCase(63f)]
        [TestCase(137f)]
        public void MeasuredShortShinProjectionKeepsJointBoundsFloorAndLedgeDepthTogether(float yaw)
        {
            using var measuredRig = new HumanoidTestRig();
            ConfigureMeasuredZombieLegs(measuredRig);
            using var measured = UHPARigData.Bake(HumanoidMeasurements.Capture(measuredRig.Binding));
            var leg = measured.Body.RightLeg;
            float l = measured.Body.MinimumLegReach;
            var original = PlanAtReferenceBlend(0f);
            original.ReferenceLegLength = l;
            original.Height = MantleReference.SourceHeightOverLeg * l;
            original.EdgePoint = new float3(0, original.Height, 0);
            float time = original.LeadRiseTime;
            float length = settings.FootLengthHeightFraction * measured.Body.Height;
            quaternion foot = MantleReference.CapturedFootRotation(original, time, leg, false);
            quaternion sole = math.mul(foot, math.inverse(leg.EndRotationInRoot));
            float bottom = float.MaxValue;
            for (int i = 0; i < 4; i++) bottom = math.min(bottom,
                math.rotate(sole, FootClearance.SoleOffset(leg, length, i)).y);
            float near = math.sqrt(leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y));
            float far = math.sqrt(leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.x));
            float3 joint = new float3(0, -bottom + .06f, -2f * l);
            float3[] goals =
            {
                joint + new float3(0, -.06f, .08f),
                joint + new float3(.02f * l, 1.4f * far, .08f)
            };
            quaternion turn = quaternion.RotateY(math.radians(yaw));
            var rotated = original;
            rotated.Rotation = math.mul(turn, original.Rotation);
            rotated.Right = math.rotate(turn, original.Right);
            rotated.Into = math.rotate(turn, original.Into);
            rotated.EdgePoint = math.rotate(turn, original.EdgePoint);
            foreach (var goal in goals)
            {
                Assert.That(MantleReference.TryProjectFreeAnkle(original, time, leg, false, joint, goal, foot, length,
                    out var baseline), Is.True);
                float3 rotatedJoint = math.rotate(turn, joint), rotatedGoal = math.rotate(turn, goal);
                Assert.That(MantleReference.TryProjectFreeAnkle(rotated, time, leg, false, rotatedJoint, rotatedGoal,
                    math.mul(turn, foot), length, out var projected), Is.True);
                float span = math.distance(rotatedJoint, projected);
                Assert.That(span, Is.GreaterThanOrEqualTo(near));
                Assert.That(span, Is.LessThanOrEqualTo(far));
                Assert.That(FootClearance.MinimumHeight(projected, math.mul(turn, foot), leg, length,
                    float3.zero, new float3(0, 1, 0)), Is.GreaterThanOrEqualTo(-1e-6f * l));
                Assert.That(math.dot(projected - rotated.EdgePoint, rotated.Into),
                    Is.EqualTo(math.dot(rotatedGoal - rotated.EdgePoint, rotated.Into)).Within(1e-6f * l));
                Assert.That(math.distance(projected, math.rotate(turn, baseline)), Is.LessThan(1e-5f * l),
                    "the projection must use ledge depth and retain its physical result under yaw");
            }
            float3 impossible = math.rotate(turn, joint) + rotated.Into * (1.1f * far);
            Assert.That(MantleReference.TryProjectFreeAnkle(rotated, time, leg, false, math.rotate(turn, joint),
                impossible, math.mul(turn, foot), length, out var infeasible), Is.False,
                "a fixed ledge depth beyond maximum reach has no physical solution");
            Assert.That(math.all(math.asuint(infeasible) == math.asuint(impossible)), Is.True);
            // A valid goal shorter than the captured FK radius is already admissible. Re-expanding
            // it to the full source radius adds motion that is not required by the actual joint limits.
            float reference = math.length(MantleReference.ReferenceLegReach(original, time, leg, false));
            float legalSpan = (near + MantleReference.ContactMargin * l + reference) * .5f;
            Assert.That(legalSpan, Is.GreaterThan(near).And.LessThan(reference));
            float3 highJoint = new float3(0, -bottom + .5f, -2f * l);
            float3 legal = highJoint - new float3(0, legalSpan, 0);
            Assert.That(MantleReference.TryProjectFreeAnkle(rotated, time, leg, false, math.rotate(turn, highJoint),
                math.rotate(turn, legal), math.mul(turn, foot), length, out var unchanged), Is.True);
            Assert.That(math.distance(unchanged, math.rotate(turn, legal)), Is.LessThan(1e-6f * l));
        }

        private static string DescribeDepartureAnchors(in UHPAMantlePlan plan, float off,
            in UHPABodyData body, in UHPAGaitSettings settings, bool left)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            float length = settings.FootLengthHeightFraction*body.Height;
            var pose = MantleReference.Sample(plan,off);
            var foot = MantleReference.ReferenceFootRotation(plan,off,leg,settings,left,length);
            var rotation = math.mul(foot,math.inverse(leg.EndRotationInRoot));
            float3 ankle = (left ? pose.LeftSole : pose.RightSole)+math.rotate(rotation,leg.EndReference-leg.ContactReference);
            float3 floor = MantleReference.FloorReferenceAnkle(plan,off,leg,settings,left,length);
            return $"cachedOff sole/ankle/floor={ (left ? pose.LeftSole : pose.RightSole)}/{ankle}/{floor}; keys {DescribeReferenceInterval(plan,off)}";
        }

        private struct DepartureSample
        {
            public float3 Ankle, Hip;
            public byte Planted;
            public string Where;
        }

        private static DepartureSample AdvanceDeparture(ref UHPAGaitState state, ref UHPAGaitInput input,
            in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings settings,
            bool left, float time, float dt, bool diagnose = false)
        {
            Assert.That(dt, Is.GreaterThan(0f));
            input.DeltaTime = dt;
            MantleCycle.SampleRoot(plan, time, out input.RootPosition, out input.RootRotation);
            input.Mantle = new UHPAMantleCommand { Active = 1, Time = time, Plan = plan };
            GaitCycle.Step(ref state, body, settings, input, out var output);
            string where = null;
            if (diagnose)
            {
                var method = typeof(GaitCycle).GetMethod("ReferenceMantleFootRaw",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var raw = (UHPAFootGaitOutput)method.Invoke(null,new object[] { state.Mantle,plan,body,settings,time,left });
                var leg = left ? body.LeftLeg : body.RightLeg;
                float3 hip = input.RootPosition+math.rotate(input.RootRotation,body.HipsReference+output.PelvisOffsetInRoot);
                float3 joint = hip+math.rotate(math.mul(input.RootRotation,output.PelvisRotation),leg.UpperReference-body.HipsReference);
                bool feasible = MantleReference.TryProjectFreeAnkle(plan,time,leg,left,joint,raw.Position,raw.Rotation,
                    settings.FootLengthHeightFraction*body.Height,out var projected);
                where = $"t={time:R}, rawGoal={raw.Position}, projected={projected}, feasible={feasible}, rawContact={raw.ContactPosition}, rawQ={raw.Rotation.value}, joint={joint}, hip={hip}, pelvisQ={output.PelvisRotation.value}; {DescribeDepartureAnchors(plan,time,body,settings,left)}";
            }
            return new DepartureSample
            {
                Ankle = left ? output.LeftFoot.Position : output.RightFoot.Position,
                Planted = left ? output.LeftFoot.Planted : output.RightFoot.Planted,
                Where = where,
                Hip = input.RootPosition + math.rotate(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot)
            };
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void ActualPreparationAndFlightConvergeToTheSameDepartureFromBothSides(float blend)
        {
            Assert.That(typeof(GaitCycle).GetMethod("ReferenceMantleFootRaw",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static), Is.Not.Null,
                "departure diagnostic belongs to the partial GaitCycle class");
            var plan = PlanAtReferenceBlend(blend);
            foreach (bool left in new[] { false, true })
            {
                var state = new UHPAGaitState();
                var input = new UHPAGaitInput
                {
                    RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                    SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                    DeltaTime = 1f / 240f
                };
                GaitCycle.Initialize(ref state, body, settings, input);
                // Match the existing runner's half-second warmup rather than its frame count.
                for (int i = 0; i < 120; i++) GaitCycle.Step(ref state, body, settings, input, out _);
                float off = left ? plan.Times.TrailOff : plan.Times.LeadOff;
                const float epsilonSeconds = .0001f;
                float epsilon = epsilonSeconds / plan.Duration;
                float destination = off - 2f * epsilon;
                float duration = plan.Duration;
                Assert.That(math.isfinite(duration) && duration > 0f, Is.True);
                float targetSeconds = destination * duration;
                int ticks = (int)math.ceil(targetSeconds * 240f);
                Assert.That(ticks, Is.GreaterThan(0).And.LessThan(10000));
                float elapsed = 0f;
                DepartureSample first = default;
                for (int tick = 1; tick <= ticks; tick++)
                {
                    float next = tick == ticks ? targetSeconds : math.min(targetSeconds, tick / 240f);
                    Assert.That(next, Is.GreaterThan(elapsed), $"replay tick {tick}/{ticks}, duration {duration:R}");
                    first = AdvanceDeparture(ref state, ref input, plan, body, settings, left,
                        tick == ticks ? destination : next / duration, next - elapsed, tick == ticks);
                    Assert.That(plan.Duration, Is.EqualTo(duration));
                    elapsed = next;
                }
                var samples = new DepartureSample[5]; samples[0] = first;
                for (int i = 1; i < 5; i++)
                {
                    samples[i] = AdvanceDeparture(ref state, ref input, plan, body, settings, left,
                        off + (i - 2) * epsilon, epsilonSeconds, true);
                    Assert.That(plan.Duration, Is.EqualTo(duration));
                }
                Assert.That(samples[2].Planted, Is.EqualTo(0),
                    $"{(left ? "left" : "right")} must be free at its departure event");
                foreach (int side in new[] { -1, 1 })
                {
                    int fine = 2 + side, coarse = 2 + 2 * side;
                    float ankleFine = math.distance(samples[fine].Ankle, samples[2].Ankle);
                    float ankleCoarse = math.distance(samples[coarse].Ankle, samples[2].Ankle);
                    float hipFine = math.distance(samples[fine].Hip, samples[2].Hip);
                    float hipCoarse = math.distance(samples[coarse].Hip, samples[2].Hip);
                    // Smooth paths halve their error; circle/floor tangencies reduce it by sqrt(2).
                    // A fixed handoff discontinuity remains unchanged as the sample interval shrinks.
                    Assert.That(ankleFine, Is.LessThanOrEqualTo(.8f * ankleCoarse + 1e-5f * L),
                        $"{(left ? "left" : "right")} ankle handoff side {side}: fine/coarse={ankleFine:R}/{ankleCoarse:R}; planted fine/off/coarse={samples[fine].Planted}/{samples[2].Planted}/{samples[coarse].Planted}; hips={samples[fine].Hip}/{samples[2].Hip}/{samples[coarse].Hip}; ankles={samples[fine].Ankle}/{samples[2].Ankle}/{samples[coarse].Ankle}; off={off:R}, duration={duration:R}; source low fine/off/coarse={MantleReference.SourceLowFrame(plan, off + side * epsilon):R}/{MantleReference.SourceLowFrame(plan, off):R}/{MantleReference.SourceLowFrame(plan, off + side * 2f * epsilon):R}; source high={MantleReference.SourceHighFrame(plan, off + side * epsilon):R}/{MantleReference.SourceHighFrame(plan, off):R}/{MantleReference.SourceHighFrame(plan, off + side * 2f * epsilon):R}; fine[{samples[fine].Where}] off[{samples[2].Where}] coarse[{samples[coarse].Where}]");
                    Assert.That(hipFine, Is.LessThanOrEqualTo(.8f * hipCoarse + 1e-5f * L),
                        $"{(left ? "left" : "right")} hip handoff side {side}: fine/coarse={hipFine:R}/{hipCoarse:R}");
                }
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void FreeFootSafetyWarpsDoNotTranslateTheCapturedBodyCorrespondence(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            float cross = MantleReference.FreeFootCrossingTime(plan, false);
            float off = plan.Times.LeadOff, on = plan.Times.LeadOn;
            var fit = typeof(MantleReference).GetMethod("RetargetBodyCorrespondence",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            foreach (float time in new[] { cross - .01f * (on - off), cross, (cross + on) * .5f })
            {
                Assert.That(time, Is.GreaterThan(off).And.LessThan(on));
                Assert.That(time, Is.LessThan(plan.WeightTransferTime));
                var original = MantleReference.Sample(plan, time);
                var collisionWarp = original;
                collisionWarp.RightSole += (plan.TopNormal * .2f + plan.Into * .1f) * L;
                object[] first = { original, plan, body, settings };
                object[] second = { collisionWarp, plan, body, settings };
                fit.Invoke(null, first); fit.Invoke(null, second);
                var a = (UHPAMantleReferencePose)first[0];
                var b = (UHPAMantleReferencePose)second[0];
                Assert.That(math.distance(a.Hips, b.Hips), Is.LessThan(1e-6f * L),
                    "a free-foot collision correction must not become a captured body/FK target");
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void SourceCrossingStartsAtExistingSoleClearanceAndClearsTheFiniteBox(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            var box = Ledge(plan.Height, plan.EdgePoint.z);
            foreach (bool left in new[] { false, true })
            {
                var leg = left ? body.LeftLeg : body.RightLeg;
                float cross = MantleReference.FreeFootCrossingTime(plan, left);
                float on = left ? plan.Times.TrailOn : plan.Times.LeadOn;
                for (int i = 0; i <= 200; i++)
                {
                    float time = math.lerp(cross, on, i / 200f);
                    var pose = MantleReference.Sample(plan, time);
                    quaternion rotation = MantleReference.ReferenceFootRotation(plan, time, leg, settings, left,
                        settings.FootLengthHeightFraction * H);
                    quaternion relative = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
                    float3 ankle = (left ? pose.LeftSole : pose.RightSole)
                        + math.rotate(relative, leg.EndReference - leg.ContactReference);
                    float minimum = FootClearance.MinimumHeight(ankle, rotation, leg,
                        settings.FootLengthHeightFraction * H, plan.EdgePoint, plan.TopNormal);
                    if (i == 0)
                        Assert.That(minimum, Is.GreaterThanOrEqualTo((MantleReference.FlatSoleClearance - 1e-5f) * L),
                            $"{(left ? "left" : "right")} exact crossing {cross:R}, minimum {minimum / L:R}L, source {MantleReference.SourceLowFrame(plan, time):R}/{MantleReference.SourceHighFrame(plan, time):R}");
                    for (int point = 0; point < 4; point++)
                    {
                        float3 p = ankle + math.rotate(relative, FootClearance.SoleOffset(leg,
                            settings.FootLengthHeightFraction * H, point));
                        if (!box.Contains(p)) continue;
                        float penetration = math.cmin(math.min(p - box.Min, box.Max - p));
                        Assert.That(penetration, Is.LessThanOrEqualTo(.003f * L),
                            $"{(left ? "left" : "right")} post-cross point {point} entered the finite box at t={time:R}, minHeight={minimum / L:R}L");
                    }
                }
            }
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void SampledSupportingShouldersStayInTheMeasuredArmAnnulusAtFixedHips(float blend)
        {
            var managed = PlanAtReferenceBlend(blend);
            var input = Input();
            var result = Query(new[] { Ledge(managed.Height, Capsule + .05f * L) }, input);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            var curve = typeof(MantleReference).GetMethod("SampleCurve", System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Static);
            foreach (var plan in new[] { managed, native })
            {
                float last = math.max(plan.Times.LeftRelease, plan.Times.RightRelease);
                var times = new System.Collections.Generic.List<float>();
                for (int i = 0; i <= 240; i++) times.Add(math.lerp(plan.Times.HandPlant, last, i / 240f));
                times.Add(TimeAtSourceFrame(plan, 801.6187f, true));
                foreach (float time in times)
                {
                    var pose = MantleReference.Sample(plan, time);
                    var unprojected = (UHPAMantleReferencePose)curve.Invoke(null, new object[] { plan, time });
                    Assert.That(math.all(math.asuint(pose.Hips) == math.asuint(unprojected.Hips)), Is.True,
                        "support projection must preserve the existing hip curve");
                    foreach (bool left in new[] { false, true })
                    {
                        if (time < plan.Times.HandPlant || time > (left ? plan.Times.LeftRelease : plan.Times.RightRelease)) continue;
                        var arm = left ? body.LeftArm : body.RightArm;
                        float3 shoulder = pose.Hips + math.rotate(plan.Rotation,
                            MantleReference.ShoulderInRoot(plan, time, body, arm, float3.zero));
                        float3 wrist = MantleReference.Palm(plan, time, left)
                            + plan.TopNormal * CrawlContact.PalmDepth(arm, body, settings);
                        float span = math.distance(shoulder, wrist);
                        float near = math.sqrt(arm.UpperLength * arm.UpperLength + arm.LowerLength * arm.LowerLength
                            + 2f * arm.UpperLength * arm.LowerLength * math.cos(arm.FlexionLimitsRadians.y));
                        float far = CrawlBodySolver.MaximumArmDistance(arm);
                        string where = $"{(left ? "left" : "right")} support t={time:R} source={MantleReference.SourceLowFrame(plan,time):R}/{MantleReference.SourceHighFrame(plan,time):R}, hinge={pose.TorsoHinge:R}, span={span:R}, measured near/far={near:R}/{far:R}";
                        Assert.That(span, Is.GreaterThanOrEqualTo(near), where);
                        Assert.That(span, Is.LessThanOrEqualTo(far), where);
                        float margin = MantleReference.ContactMargin * L;
                        // The measured joint limits remain strict; only this additional engineering
                        // margin comparison allows the established source-channel arithmetic tolerance.
                        Assert.That(span, Is.GreaterThanOrEqualTo(near + margin - 1e-5f * L), where);
                        Assert.That(span, Is.LessThanOrEqualTo(far - margin + 1e-5f * L), where);
                    }
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AValidBodyArmBranchIsNotReflectedAcrossTheWrist(bool left)
        {
            var plan = PlanAtReferenceBlend(0f);
            plan.LeftPalmUsed = (byte)(left ? 1 : 0);
            plan.RightPalmUsed = (byte)(left ? 0 : 1);
            float time = plan.Times.HandPlant;
            var arm = left ? body.LeftArm : body.RightArm;
            Assert.That(MantleReference.ArmReferenceReach(plan, time, arm, left).y, Is.LessThan(0f));
            float3 shoulder = math.rotate(plan.Rotation,
                MantleReference.ShoulderInRoot(plan, time, body, arm, float3.zero));
            float3 wrist = (left ? plan.LeftPalm : plan.RightPalm)
                + plan.TopNormal * CrawlContact.PalmDepth(arm, body, settings);
            float near = math.sqrt(arm.UpperLength * arm.UpperLength + arm.LowerLength * arm.LowerLength
                + 2f * arm.UpperLength * arm.LowerLength * math.cos(arm.FlexionLimitsRadians.y));
            float far = CrawlBodySolver.MaximumArmDistance(arm);
            float span = (near + far) * .5f;
            float3 hips = wrist - shoulder - new float3(0, span, 0);
            float height = MantleReference.FitContactHeight(plan, time, body, settings, hips,
                MantleReference.PelvisRotation(plan, time), default, default);
            Assert.That(height, Is.EqualTo(hips.y).Within(1e-6f * L),
                "a valid below-wrist body shoulder must not be reflected to the source's opposite branch");
            float3 actualShoulder = new float3(hips.x, height, hips.z) + shoulder;
            Assert.That(actualShoulder.y, Is.LessThan(wrist.y));
            Assert.That(math.distance(actualShoulder, wrist), Is.GreaterThanOrEqualTo(near));
            Assert.That(math.distance(actualShoulder, wrist), Is.LessThanOrEqualTo(far));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AValidBodyLegBranchIsNotReflectedToTheUnhingedSource(bool left)
        {
            using var asymmetricRig = new HumanoidTestRig();
            foreach (bool side in new[] { false, true })
            {
                float x = side ? -.15f : .15f;
                asymmetricRig.Binding[side ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg].position = new Vector3(x, 1, 0);
                asymmetricRig.Binding[side ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position = new Vector3(x, .45f, 0);
                asymmetricRig.Binding[side ? BoneRole.LeftFoot : BoneRole.RightFoot].position = new Vector3(x, .35f, 0);
            }
            using var asymmetric = UHPARigData.Bake(HumanoidMeasurements.Capture(asymmetricRig.Binding));
            var anatomy = asymmetric.Body; var leg = left ? anatomy.LeftLeg : anatomy.RightLeg;
            var plan = PlanAtReferenceBlend(0f);
            plan.LeftPalmUsed = plan.RightPalmUsed = 0;
            float time = MantleReference.ReferenceKeyTime(plan, 2);
            float referenceY = MantleReference.ReferenceLegReach(plan, time, leg, left).y;
            Assert.That(math.abs(referenceY), Is.GreaterThan(.01f));
            quaternion pelvis = MantleReference.PelvisRotation(plan, time);
            float3 socket = math.rotate(math.mul(plan.Rotation, pelvis), leg.UpperReference - anatomy.HipsReference);
            float near = math.sqrt(leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y));
            float span = (near + leg.Reach) * .5f;
            float3 ankle = new float3(0, 2, 0);
            float3 hips = ankle - socket + new float3(0, math.sign(referenceY) * span, 0);
            var foot = new UHPAFootGaitOutput { Planted = 1, Position = ankle };
            float height = MantleReference.FitContactHeight(plan, time, anatomy, settings, hips, pelvis,
                left ? foot : default, left ? default : foot);
            Assert.That(height, Is.EqualTo(hips.y).Within(1e-6f * anatomy.MinimumLegReach),
                "an already valid body span must retain its vertical branch despite the unhinged source sign");
            float3 joint = new float3(hips.x, height, hips.z) + socket;
            Assert.That(math.distance(joint, ankle), Is.GreaterThanOrEqualTo(near));
            Assert.That(math.distance(joint, ankle), Is.LessThanOrEqualTo(leg.Reach));
        }

        [Test]
        public void HighFloorDepartureKeepsSupportingLimbsReachableAcrossRelease()
        {
            var plan = PlanAtReferenceBlend(1f);
            foreach (bool departingLeft in new[] { false, true })
            foreach (float direction in new[] { -1f, 0f, 1f })
            {
                float off = departingLeft ? plan.Times.TrailOff : plan.Times.LeadOff;
                float time = off + direction * .0001f / plan.Duration;
                var pose = MantleReference.Sample(plan, time);
                quaternion pelvis = math.mul(plan.Rotation, MantleReference.PelvisRotation(plan, time));
                foreach (bool left in new[] { false, true })
                {
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    quaternion rotation = MantleReference.ReferenceFootRotation(plan, time, leg, settings, left,
                        settings.FootLengthHeightFraction * H);
                    float3 ankle = (left ? pose.LeftSole : pose.RightSole)
                        + math.rotate(math.mul(rotation, math.inverse(leg.EndRotationInRoot)), leg.EndReference - leg.ContactReference);
                    float3 joint = pose.Hips + math.rotate(pelvis, leg.UpperReference - body.HipsReference);
                    Assert.That(math.distance(joint, ankle) / leg.Reach, Is.LessThanOrEqualTo(1f),
                        $"{(left ? "left" : "right")} leg across {(departingLeft ? "left" : "right")} departure {direction}, t={time:R}");
                    if (time <= (left ? plan.Times.TrailOff : plan.Times.LeadOff))
                    {
                        float floor = FootClearance.MinimumHeight(ankle, rotation, leg,
                            settings.FootLengthHeightFraction * H, plan.EdgePoint - plan.TopNormal * plan.Height, plan.TopNormal);
                        Assert.That(math.abs(floor), Is.LessThan(.01f * L), "the pre-release floor support must remain anchored");
                    }
                    var arm = left ? body.LeftArm : body.RightArm;
                    float3 shoulder = pose.Hips + math.rotate(plan.Rotation,
                        MantleReference.ShoulderInRoot(plan, time, body, arm, float3.zero));
                    float3 wrist = MantleReference.Palm(plan, time, left)
                        + plan.TopNormal * CrawlContact.PalmDepth(arm, body, settings);
                    Assert.That(math.distance(shoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm),
                        Is.LessThanOrEqualTo(1f), "the hand fit must keep its planted arm reachable too");
                }
            }
        }

        [Test]
        public void PositiveReferenceAnkleHeightKeepsTheHipBelowTheInnerAnnulus()
        {
            using var shortShinRig = new HumanoidTestRig();
            shortShinRig.Binding[BoneRole.RightUpperLeg].position = new Vector3(.15f, 1f, 0f);
            shortShinRig.Binding[BoneRole.RightLowerLeg].position = new Vector3(.15f, .45f, 0f);
            shortShinRig.Binding[BoneRole.RightFoot].position = new Vector3(.15f, .35f, 0f);
            using var shortShin = UHPARigData.Bake(HumanoidMeasurements.Capture(shortShinRig.Binding));
            var anatomy = shortShin.Body; var leg = anatomy.RightLeg;
            var plan = PlanAtReferenceBlend(0f);
            plan.LeftPalmUsed = plan.RightPalmUsed = 0;
            float time = MantleReference.ReferenceKeyTime(plan, 2);
            Assert.That(MantleReference.ReferenceLegReach(plan, time, leg, false).y, Is.GreaterThan(0f),
                "fixture must put the proportioned captured ankle above its hip socket");
            quaternion pelvis = MantleReference.PelvisRotation(plan, time);
            float3 socket = math.rotate(math.mul(plan.Rotation, pelvis), leg.UpperReference - anatomy.HipsReference);
            float3 ankle = new float3(0, 2, 0);
            float3 hips = ankle - socket + new float3(0, .01f, 0);
            float height = MantleReference.FitContactHeight(plan, time, anatomy, settings, hips, pelvis,
                default, new UHPAFootGaitOutput { Planted = 1, Position = ankle });
            float3 joint = new float3(hips.x, height, hips.z) + socket;
            Assert.That(joint.y, Is.LessThan(ankle.y), "the inner reach annulus must retain the source-selected branch");
            float near = math.sqrt(leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y));
            Assert.That(math.distance(joint, ankle), Is.GreaterThanOrEqualTo(near));
            Assert.That(math.distance(joint, ankle), Is.LessThanOrEqualTo(leg.Reach));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void TrunkPitchUsesTheEvaluatedNeckToHipVector(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            foreach (float time in new[] { plan.Times.HandPlant, plan.Times.LeadOn, plan.Times.TrailOn })
            {
                var pose = MantleReference.Sample(plan, time);
                quaternion pelvis = MantleReference.PelvisRotation(plan, time);
                MantleReference.TorsoOffsets(plan, time, baked.Bones[(int)BoneRole.Chest].Present != 0, out var spineOffset, out var chestOffset);
                quaternion spine = math.mul(spineOffset, pelvis), chest = math.mul(chestOffset, spine);
                float3 neck = math.rotate(pelvis, body.SpineReference - body.HipsReference)
                    + math.rotate(spine, body.ChestReference - body.SpineReference)
                    + math.rotate(chest, body.NeckReference - body.ChestReference);
                float actual = math.atan2(neck.z, neck.y);
                Assert.That(MantleReference.ActualTrunkPitch(plan, time, body, pose.TorsoHinge),
                    Is.EqualTo(actual).Within(1e-5f));
                Assert.That(math.abs(actual), Is.LessThanOrEqualTo(plan.PeakPitch + 1e-5f),
                    $"t {time:R}, source {MantleReference.SourceLowFrame(plan, time):R}/{MantleReference.SourceHighFrame(plan, time):R}, hinge {pose.TorsoHinge:R}, base {MantleReference.ActualTrunkPitch(plan, time, body, 0f):R}, actual {actual:R}, cap {plan.PeakPitch:R}; keys {DescribeReferenceInterval(plan, time)}");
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
            Assert.That((math.dot(plan.RightPalm - plan.EdgePoint, plan.Right)-plan.ReferenceGripWidthDelta.y) / L, Is.EqualTo(right).Within(1e-5f));
            Assert.That((math.dot(plan.LeftPalm - plan.EdgePoint, plan.Right)-plan.ReferenceGripWidthDelta.x) / L, Is.EqualTo(left).Within(1e-5f));
            Assert.That(math.dot(plan.RightPalm - plan.EdgePoint, plan.Into) / L, Is.EqualTo(rightDepth).Within(1e-5f));
            Assert.That(math.dot(plan.LeftPalm - plan.EdgePoint, plan.Into) / L, Is.EqualTo(leftDepth).Within(1e-5f));
            Assert.That(plan.RightPalm.y, Is.EqualTo(plan.EdgePoint.y).Within(1e-5f * L));
            Assert.That(plan.LeftPalm.y, Is.EqualTo(plan.EdgePoint.y).Within(1e-5f * L));
            Assert.That(math.distance(MantleReference.Palm(plan, plan.Times.HandPlant, false), plan.RightPalm), Is.LessThan(1e-5f * L));
            Assert.That(math.distance(MantleReference.Palm(plan, plan.Times.HandPlant, true), plan.LeftPalm), Is.LessThan(1e-5f * L));

            var sample = MantleReference.Sample(plan, plan.Times.HandPlant);
            var sourcePlant = SourceSample(plan, plan.Times.HandPlant);
            float3 sourceHips = SourceField<float3>(sourcePlant, "Hips");
            Assert.That(sourceHips.x, Is.EqualTo(math.lerp(-.049176499f, .016136386f, blend)).Within(1e-5f));
            Assert.That(sourceHips.z, Is.EqualTo(math.lerp(-.461727042f, -.558322477f, blend)).Within(1e-5f));
            Assert.That(SourceField<float>(sourcePlant, "Pitch"),
                Is.EqualTo(math.radians(math.lerp(22.902116934f, 22.284688738f, blend))).Within(1e-5f));
            Assert.That(sample.Pitch, Is.EqualTo(MantleReference.ActualTrunkPitch(plan, plan.Times.HandPlant,
                body, sample.TorsoHinge)).Within(1e-5f));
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

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void InitialRightLandingPreservesTheCanonicalAnkleWithActualForefootSupport(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            var leg = body.RightLeg;
            quaternion footRotation = MantleReference.ReferenceFootRotation(plan, plan.Times.LeadOn, leg,
                settings, false, settings.FootLengthHeightFraction * H);
            quaternion soleRotation = math.mul(footRotation, math.inverse(leg.EndRotationInRoot));
            float3 ankle = plan.ReferenceLeadPlant
                + math.rotate(soleRotation, leg.EndReference - leg.ContactReference);
            // Independent actual foot-joint origins from canonical source-ankle-coordinates JSON,
            // I7 f645 / I15 f885. Estimated heel/toe marker coverage is not shoe coverage.
            float expected = math.lerp(-.048721762550425f, -.091604780216633f, blend);
            Assert.That(math.dot(ankle - plan.EdgePoint, plan.Into) / L,
                Is.EqualTo(expected).Within(1e-5f));
            float minimumDepth = float.MaxValue, maximumDepth = float.MinValue;
            float outsidePalm = float.MaxValue;
            float3 palm = MantleReference.Palm(plan, plan.Times.LeadOn, false);
            for (int i = 0; i < 4; i++)
            {
                float3 point = ankle + math.rotate(soleRotation,
                    FootClearance.SoleOffset(leg, settings.FootLengthHeightFraction * H, i));
                float depth = math.dot(point - plan.EdgePoint, plan.Into);
                minimumDepth = math.min(minimumDepth, depth);
                maximumDepth = math.max(maximumDepth, depth);
                outsidePalm = math.min(outsidePalm, math.dot(point - palm, plan.Right));
                Assert.That(math.abs(math.dot(point - plan.EdgePoint, plan.TopNormal)), Is.LessThan(1e-5f * L));
            }
            Assert.That(maximumDepth, Is.GreaterThan(0f), "the actual calibrated forefoot needs positive top overlap");
            Assert.That(outsidePalm, Is.GreaterThan(0f), "the actual initial shoe must stay outside the current right palm");
            float measuredFraction = math.saturate(maximumDepth / (maximumDepth - minimumDepth));
            Assert.That(MantleReference.InitialLeadSupportFraction(plan),
                Is.EqualTo(measuredFraction).Within(1e-5f), "support coverage comes from this target shoe");

            foreach (bool left in new[] { true, false })
            {
                var finalLeg = left ? body.LeftLeg : body.RightLeg;
                float3 contact = left ? plan.TrailLanding : plan.LeadLanding;
                quaternion rotation = GaitMath.FootRotation(plan.Rotation, finalLeg, plan.TopNormal, settings);
                quaternion relative = math.mul(rotation, math.inverse(finalLeg.EndRotationInRoot));
                float3 finalAnkle = contact + math.rotate(relative, finalLeg.EndReference - finalLeg.ContactReference);
                for (int i = 0; i < 4; i++)
                {
                    float3 point = finalAnkle + math.rotate(relative,
                        FootClearance.SoleOffset(finalLeg, settings.FootLengthHeightFraction * H, i));
                    Assert.That(math.dot(point - plan.EdgePoint, plan.Into), Is.GreaterThanOrEqualTo(0f),
                        "the left landing and recentered right landing retain full shoe containment");
                    Assert.That(math.abs(math.dot(point - plan.EdgePoint, plan.TopNormal)), Is.LessThan(1e-5f * L));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FreeAnkleCorrectionVanishesForTheCompleteContactBlend(bool left)
        {
            var plan = PlanAtReferenceBlend(0f);
            var leg = left ? body.LeftLeg : body.RightLeg;
            float time = MantleReference.FreeFootCrossingTime(plan, left);
            Assert.That(MantleReference.FreeFootContactBlend(plan, time, left), Is.EqualTo(1f).Within(1e-6f));
            float3 joint = new float3(0, 5f * L, 0);
            // The raw above-hip endpoint is deliberately opposite the usual below-hip source reach.
            float3 raw = joint + new float3(.1f, .3f, .1f) * L;
            float3 corrected = MantleReference.ReferenceFreeAnkle(plan, time, leg, left, joint, raw,
                leg.EndRotationInRoot, settings.FootLengthHeightFraction * H);
            Assert.That(math.distance(corrected, raw), Is.LessThan(1e-6f * L),
                "blending only the radius can reflect the final target onto the wrong vertical branch");
        }

        [Test]
        public void FreeAnkleProjectionIsContinuousAcrossTheDepthTangentAndHipPlane()
        {
            var plan = PlanAtReferenceBlend(0f);
            var leg = body.RightLeg;
            float time = MantleReference.ReferenceKeyTime(plan, 2);
            Assert.That(MantleReference.FreeFootContactBlend(plan, time, false), Is.EqualTo(0f).Within(1e-5f));
            // Independently extracted f615 directions give the unshortened, proportioned FK radius.
            float3 thigh = new float3(.445064154f, .118719886f, .231703939f);
            float3 reach = new float3(.359154199f, -.332674971f, .078449710f);
            float radius = math.length(math.normalize(thigh) * leg.UpperLength
                + math.normalize(reach - thigh) * leg.LowerLength);
            float3 joint = new float3(0, 5f * L, 0);
            foreach (float depthSign in new[] { -1f, 1f })
            foreach (float depthStep in new[] { -1f, 0f, 1f })
            foreach (float verticalSign in new[] { -1f, 0f, 1f })
            {
                // The lateral component keeps this raw target outside the FK sphere on both sides
                // of its depth tangent. Crossing y=0 must not choose a different square-root branch.
                float3 raw = joint + new float3(.02f * L, verticalSign * .00001f * L,
                    depthSign * (radius + depthStep * .00001f * L));
                float3 corrected = MantleReference.ReferenceFreeAnkle(plan, time, leg, false, joint, raw,
                    leg.EndRotationInRoot, settings.FootLengthHeightFraction * H);
                Assert.That(math.all(math.isfinite(corrected)), Is.True);
                Assert.That(math.distance(corrected, raw), Is.LessThan(1e-6f * L),
                    $"an unshortened target moved at depth tangent {depthSign}/{depthStep}, y branch {verticalSign}");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RecordedKneePlaneUsesTheSameSourceFrameAsTheTorso(bool high)
        {
            var plan = PlanAtReferenceBlend(high ? 1f : 0f);
            float time = MantleReference.ReferenceKeyTime(plan, 2, high);
            // Independent extracted I7 f615 / I15 f825 directions, before contact retargeting.
            float3 upper = high ? new float3(.106048759f, -.502381250f, .047222530f)
                : new float3(.445064154f, .118719886f, .231703939f);
            float3 recordedReach = high ? new float3(.042627948f, -.954950921f, -.113348916f)
                : new float3(.359154199f, -.332674971f, .078449710f);
            var leg = body.RightLeg;
            float3 upperWorld = plan.Right * upper.x + new float3(0, upper.y, 0) + plan.Into * upper.z;
            float3 lower = recordedReach - upper;
            float3 lowerWorld = plan.Right * lower.x + new float3(0, lower.y, 0) + plan.Into * lower.z;
            float3 thigh = math.normalize(upperWorld) * leg.UpperLength;
            float3 target = thigh + math.normalize(lowerWorld) * leg.LowerLength;
            float3 direction = math.normalize(target);
            float3 expected = math.normalize(thigh - direction * math.dot(thigh, direction));
            float3 actual = MantleReference.KneeBend(plan, time, leg, false, target);
            Assert.That(high ? MantleReference.SourceHighFrame(plan, time) : MantleReference.SourceLowFrame(plan, time),
                Is.EqualTo(high ? 825f : 615f).Within(.001f));
            Assert.That(math.distance(actual, expected), Is.LessThan(1e-5f),
                "a separately warped leg clock combines the knee with a different torso frame");
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void ReferenceFootDepartureKeepsTheExistingAnkleContinuityBound(float blend)
        {
            var plan = PlanAtReferenceBlend(blend);
            float halfFrame = .5f / (60f * plan.Duration);
            foreach (bool left in new[] { false, true })
            {
                float off = left ? plan.Times.TrailOff : plan.Times.LeadOff;
                var before = MantleReference.Sample(plan, math.max(0f, off - halfFrame));
                var after = MantleReference.Sample(plan, off + halfFrame);
                float3 a = left ? before.LeftSole : before.RightSole;
                float3 b = left ? after.LeftSole : after.RightSole;
                Assert.That(math.distance(a, b) / L, Is.LessThan(.3f),
                    $"{(left ? "left" : "right")} departure jumps across the floor-to-flight boundary");
            }
        }

        [Test]
        public void ReleasedHighHandFollowsItsMeasuredInboardRecovery()
        {
            var plan = PlanAtReferenceBlend(1f);
            Assert.That(plan.Times.RightRelease, Is.LessThan(plan.Times.LeadOn), "I15 releases the leading hand before the foot lands");
            Assert.That(plan.Times.LeftRelease, Is.GreaterThan(plan.Times.LeadOn), "the opposite palm continues to support");
            Assert.That(MantleReference.SourceHighFrame(plan, plan.Times.RightRelease), Is.EqualTo(835f).Within(1e-3f));
            float touchdown = MantleReference.ReferenceKeyTime(plan, 4, true); // Measured raw I15 frame885.
            Assert.That(MantleReference.SourceHighFrame(plan, touchdown), Is.EqualTo(885f).Within(1e-3f));
            // The raw source curve retains the measured825→850 boundary interpolation. The
            // earlier835 release proxy changes its anchor; the independent885 key stays exact.
            var atRelease = math.lerp(new float3(.506464639f,1.484238642f,.030391398f),
                new float3(.446302542f,1.511446545f,.031702420f),10f/25f);
            var atTouchdown = new float3(.141037508f, 1.511758527f, .300695662f);
            float3 delta = atTouchdown - atRelease;
            float3 expected = plan.RightPalm - plan.Right*plan.ReferenceGripWidthDelta.y + plan.Right * (delta.x * L)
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
                bool leftRelease = time == managed.Times.LeftRelease;
                float ownRelease = leftRelease ? native.Times.LeftRelease : native.Times.RightRelease;
                var own = MantleReference.Sample(native, ownRelease);
                float managedBlend = MantleReference.ReferenceBlend(managed);
                float nativeBlend = MantleReference.ReferenceBlend(native);
                Assert.That(math.distance(a.Hips, b.Hips), Is.LessThan(1e-5f * L));
                Assert.That(math.abs(a.TorsoHinge - b.TorsoHinge), Is.LessThan(1e-5f),
                    $"release {time:R}, managed/native left {managed.Times.LeftRelease:R}/{native.Times.LeftRelease:R}, right {managed.Times.RightRelease:R}/{native.Times.RightRelease:R}, hinge {a.TorsoHinge:R}/{b.TorsoHinge:R}, duration {managed.Duration:R}/{native.Duration:R}, standing {managed.StandingTime:R}/{native.StandingTime:R}; native ownrelease {ownRelease:R} hinge {own.TorsoHinge:R} hips {own.Hips} commonhips {b.Hips} managedhips {a.Hips}; highframes managed/commonNative/ownNative {MantleReference.SourceHighFrame(managed, time):R}/{MantleReference.SourceHighFrame(native, time):R}/{MantleReference.SourceHighFrame(native, ownRelease):R}; blend managed/native {managedBlend:R}/{nativeBlend:R} bits {math.asuint(managedBlend):X8}/{math.asuint(nativeBlend):X8}; managed keys {DescribeReferenceInterval(managed, time)}; native keys {DescribeReferenceInterval(native, time)}");
                Assert.That(math.distance(a.LeftSole, b.LeftSole), Is.LessThan(1e-5f * L));
                Assert.That(math.distance(a.RightSole, b.RightSole), Is.LessThan(1e-5f * L));
            }
        }

        [TestCase(.75f)]
        [TestCase(.9f)]
        public void LowerBoxesPreserveRecordedArmChannelsAndReachableHandPlants(float heightOverLeg)
        {
            var recorded = PlanAtReferenceBlend(0f);
            var input = Input();
            var result = Query(new[] { Ledge(heightOverLeg * L, Capsule + .05f * L) }, input);
            Assert.That(result.Allowed, Is.EqualTo(1), result.Reason.ToString());
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var managed), Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            var recordedSource = SourceSample(recorded, recorded.Times.HandPlant);
            foreach (var lower in new[] { managed, native })
            {
                // Coherent leg FK adapts the hip height. Keep the captured source channels exact,
                // while evaluating hand reach from the actual adapted shoulder rather than a translated pose.
                var lowerPlant = MantleReference.Sample(lower, lower.Times.HandPlant);
                var lowerSource = SourceSample(lower, lower.Times.HandPlant);
                foreach (string field in new[] {"SpineRotation","ChestRotation","LeftClavicleMotion","RightClavicleMotion"})
                    Assert.That(math.distance(SourceField<quaternion>(lowerSource,field).value,
                        SourceField<quaternion>(recordedSource,field).value), Is.LessThan(1e-5f));
                foreach (bool left in new[] { true, false })
                {
                    var arm = left ? body.LeftArm : body.RightArm;
                    Assert.That(math.distance(MantleReference.ArmReferenceReach(lower, lower.Times.HandPlant, arm, left),
                        MantleReference.ArmReferenceReach(recorded, recorded.Times.HandPlant, arm, left)), Is.LessThan(1e-5f * L));
                    float3 shoulder = lowerPlant.Hips + math.rotate(lower.Rotation,
                        MantleReference.ShoulderInRoot(lower, lower.Times.HandPlant, body, arm, float3.zero));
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
                    quaternion foot = MantleReference.ReferenceFootRotation(plan, time, limb, settings, left,
                        settings.FootLengthHeightFraction * H);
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
            settings.MantleLowClimbSeconds = .9f;
            settings.MantleHighClimbSeconds = 1.7f;
            float height = kind == UHPAMantleClass.StepUp ? StepUpHeight : kind == UHPAMantleClass.Press ? PressHeight : PullHeight;
            var input = Input();
            var result = Query(new[] { Ledge(height, Capsule + .05f * L) }, input);
            Assert.That(Unity.Collections.LowLevel.Unsafe.UnsafeUtility.IsBlittable<UHPAMantlePlan>(), Is.True);
            Assert.That(MantleCycle.TryPlan(result, body, settings, input, out var managed), Is.True);
            Assert.That(UHPATraversalPlanner.TryPlanMantle(result, body, settings, input, out var native), Is.True);
            Assert.That(native.ReferenceDriven, Is.EqualTo(1));
            Assert.That(native.ReferenceLeadSupportFraction,
                Is.EqualTo(managed.ReferenceLeadSupportFraction).Within(1e-6f));
            Assert.That(native.LeadLeft, Is.Zero);
            Assert.That(native.KneeFirst, Is.Zero);
            Assert.That(native.Times.HandPlant, Is.LessThan(native.Times.LeadOn));
            Assert.That(native.Times.LeadOn, Is.LessThan(native.Times.TrailOn));
            Assert.That(native.Duration, Is.EqualTo(managed.Duration).Within(1e-5f));
            Assert.That(native.StandingTime, Is.EqualTo(managed.StandingTime).Within(1e-6f));
            Assert.That(native.FirstHandContactTime, Is.EqualTo(managed.FirstHandContactTime).Within(1e-6f));
            Assert.That(native.FootCaptureTime, Is.EqualTo(managed.FootCaptureTime).Within(1e-6f));
            Assert.That(math.distance(native.ReferenceHipsReference,managed.ReferenceHipsReference),Is.LessThan(1e-6f));
            Assert.That(math.distance(native.ReferenceGripWidthDelta,managed.ReferenceGripWidthDelta),Is.LessThan(1e-6f));
            Assert.That(native.PoleAnticipationStartTime, Is.EqualTo(managed.PoleAnticipationStartTime).Within(1e-6f));
            Assert.That(native.PoleAnticipationPeakTime, Is.EqualTo(managed.PoleAnticipationPeakTime).Within(1e-6f));
            Assert.That(native.PoleAnticipationEndTime, Is.EqualTo(managed.PoleAnticipationEndTime).Within(1e-6f));
            // Diagnosed 2026-11-10: every plan key agrees to <3e-6 m between Mono and Burst, but the knee pole at the
            // PullPress peak is nearly collinear (hip-ankle almost straight), so a ~1e-6 m hips difference
            // becomes ~2.3e-5 rad (measured). Bound: 5e-5 rad = 2x the measured difference; it is conditioning, not a
            // logic difference (computing the trig in double precision did not change the value).
            Assert.That(native.RightPoleAnticipation, Is.EqualTo(managed.RightPoleAnticipation).Within(5e-5f));
            Assert.That(native.SourceClockDuration, Is.EqualTo(managed.SourceClockDuration).Within(1e-6f));
            Assert.That(native.SourceClockFirstSeconds, Is.EqualTo(managed.SourceClockFirstSeconds).Within(1e-6f));
            Assert.That(native.SourceClockJoinSeconds, Is.EqualTo(managed.SourceClockJoinSeconds).Within(1e-6f));
            // Scale = climb seconds / bisected standing time; the bisection sits on a flat hip-height band, so Mono/Burst
            // 1e-7 differences move it by up to ~1.1e-6 (measured). Bound 3e-6.
            Assert.That(native.SourceClockScale, Is.EqualTo(managed.SourceClockScale).Within(3e-6f));
            Assert.That(native.Times.HandPlant, Is.EqualTo(managed.Times.HandPlant).Within(1e-6f));
            Assert.That(native.Times.LeadOff, Is.EqualTo(managed.Times.LeadOff).Within(1e-6f));
            Assert.That(native.Times.TrailOff, Is.EqualTo(managed.Times.TrailOff).Within(1e-6f));
            Assert.That(native.Times.LeadOn, Is.EqualTo(managed.Times.LeadOn).Within(1e-6f));
            Assert.That(native.Times.TrailOn, Is.EqualTo(managed.Times.TrailOn).Within(1e-6f));
            Assert.That(native.Times.LeftRelease, Is.EqualTo(managed.Times.LeftRelease).Within(1e-6f));
            Assert.That(native.Times.RightRelease, Is.EqualTo(managed.Times.RightRelease).Within(1e-6f));
            Assert.That(native.HandApexTime, Is.EqualTo(managed.HandApexTime).Within(1e-6f));
            Assert.That(native.LeadRiseTime, Is.EqualTo(managed.LeadRiseTime).Within(1e-6f));
            Assert.That(native.TrailRiseTime, Is.EqualTo(managed.TrailRiseTime).Within(1e-6f));
            Assert.That(native.LeadCrossTime, Is.EqualTo(managed.LeadCrossTime).Within(1e-6f));
            Assert.That(native.TrailCrossTime, Is.EqualTo(managed.TrailCrossTime).Within(1e-6f));
            Assert.That(native.WeightTransferTime, Is.EqualTo(managed.WeightTransferTime).Within(1e-6f));
            Assert.That(native.RecenterOffTime, Is.EqualTo(managed.RecenterOffTime).Within(1e-6f));
            Assert.That(native.RecenterOnTime, Is.EqualTo(managed.RecenterOnTime).Within(1e-6f));
            Assert.That((native.StandingTime - native.FirstHandContactTime) * native.Duration,
                Is.EqualTo(math.lerp(.9f, 1.7f, MantleReference.HeightBlend(height / L))).Within(1e-5f));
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
            public string ArmWhere, LegWhere, LeadFlexionWhere, HipsPeakWhere, SoleWhere;
        }

        // Reconstruct the final motion-source foot target without stepping the gait a second time.
        // Its root-space order matters during the blend, and the final hip limiter follows the reference pole.
        private float3 EvaluatedKnee(in UHPALimbData leg, in UHPAGaitInput input,
            in UHPAGaitOutput output, in UHPAGaitSettings profile, bool left, float3 ankle)
        {
            quaternion inverseRoot = math.inverse(input.RootRotation);
            float3 position = math.rotate(inverseRoot, ankle - input.RootPosition);
            float3 joint = body.HipsReference + output.PelvisOffsetInRoot
                + math.rotate(output.PelvisRotation, leg.UpperReference - body.HipsReference);
            float3 bend = new float3(0, 0, 1);
            if (output.Mantle.KneeHingeWeight > 0f)
                bend = math.normalizesafe(math.lerp(bend,
                    MantleCycle.KneeBend(leg, position - joint, output.PelvisRotation),
                    math.saturate(output.Mantle.KneeHingeWeight)), bend);
            if (output.Mantle.ReferenceBendWeight > 0f)
            {
                float3 reference = math.rotate(inverseRoot,
                    left ? output.Mantle.LeftKneeHint : output.Mantle.RightKneeHint);
                bend = math.normalizesafe(math.lerp(bend, reference, output.Mantle.ReferenceBendWeight), bend);
                bend = MantleCycle.LimitHipPole(leg, position - joint, bend,
                    output.PelvisRotation, profile.MantleHipFlexionDegrees);
            }
            return input.RootPosition + math.rotate(input.RootRotation,
                MantleCycle.KneePoint(leg, joint, position, bend));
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
            var hold = default(UHPAMantlePlan);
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
                GaitCycle.Step(ref state, body, settings, input, ref hold, out var output, false);
                var phase = MantleCycle.PhaseAt(t);
                float3 hips = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
                if (frame > 0 && active)
                {
                    float3 velocity = (hips - previousHips) / input.DeltaTime;
                    float acceleration = math.length(velocity - hipsVelocity) / input.DeltaTime / settings.Gravity;
                    if (frame > 1 && acceleration > metrics.HipsPeak)
                    {
                        metrics.HipsPeak = acceleration;
                        float step = input.DeltaTime / plan.Duration;
                        float3 reference = MantleReference.Sample(plan, t).Hips;
                        float3 referencePrevious = MantleReference.Sample(plan, math.max(0f, t - step)).Hips;
                        float3 referenceBefore = MantleReference.Sample(plan, math.max(0f, t - 2f * step)).Hips;
                        float referenceAcceleration = math.length(reference - 2f * referencePrevious + referenceBefore)
                            / (input.DeltaTime * input.DeltaTime * settings.Gravity);
                        metrics.HipsPeakWhere = $"frame {frame}, elapsed {t * plan.Duration:F5}s, t {t:F7}, source I7 {MantleReference.SourceLowFrame(plan, t):F3}/I15 {MantleReference.SourceHighFrame(plan, t):F3}, hips {hips}, previous {previousHips}, velocity {velocity}, previous velocity {hipsVelocity}, reference hips {reference}, reference acceleration {referenceAcceleration:F5}g";
                    }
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
                        {
                            float penetration = math.cmin(math.min(p - box.Min, box.Max - p));
                            if (penetration > metrics.SoleInside)
                            {
                                metrics.SoleInside = penetration;
                                float3 faceDistances = math.min(p - box.Min, box.Max - p);
                                quaternion referenceFoot = MantleReference.ReferenceFootRotation(plan, t, leg, settings, left, footLength);
                                var referencePose = MantleReference.Sample(plan, t);
                                float3 referenceSole = left ? referencePose.LeftSole : referencePose.RightSole;
                                quaternion referenceSoleRotation = math.mul(referenceFoot, math.inverse(leg.EndRotationInRoot));
                                float3 referenceAnkle = referenceSole + math.rotate(referenceSoleRotation, leg.EndReference - leg.ContactReference);
                                float3 referencePoint = referenceAnkle + math.rotate(referenceSoleRotation, FootClearance.SoleOffset(leg, footLength, point));
                                metrics.SoleWhere = $"frame {frame}, {(left ? "left" : "right")} sole point {point}, t {t:R}, seconds {t * plan.Duration:R}, active {active}, planted {foot.Planted}, world {p}, top-height/depth {(p.y - plan.EdgePoint.y) / L:R}/{math.dot(p - plan.EdgePoint, plan.Into) / L:R}L, finite-box-face distances {faceDistances}, ankle {foot.Position}, contact {foot.ContactPosition}, reference sole/ankle/point {referenceSole}/{referenceAnkle}/{referencePoint}, reference point inside finite box {box.Contains(referencePoint)}, ankle output-minus-reference {foot.Position - referenceAnkle}, output rotation {foot.Rotation.value}, reference rotation {referenceFoot.value}, source I7/I15 {MantleReference.SourceLowFrame(plan, t):R}/{MantleReference.SourceHighFrame(plan, t):R}, off/on {(left ? plan.Times.TrailOff : plan.Times.LeadOff):R}/{(left ? plan.Times.TrailOn : plan.Times.LeadOn):R}, cross {MantleReference.FreeFootCrossingTime(plan, left):R}, recenter {MantleReference.RecenterOff(plan):R}/{MantleReference.RecenterOn(plan):R}, blend {MantleReference.FreeFootContactBlend(plan, t, left):R}, top-plane minimum {FootClearance.MinimumHeight(foot.Position, foot.Rotation, leg, footLength, plan.EdgePoint, plan.TopNormal) / L:R}L";
                            }
                        }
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
                        float3 kneeIk = EvaluatedKnee(leg, input, output, settings, left, foot.Position);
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
                        float3 knee = EvaluatedKnee(leg, input, output, settings, left, foot.Position);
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
            Debug.Log($"[Mantle] {result.Class} h {height / L:F2} L: T {plan.Duration:F2} s, hand err {metrics.HandError / L:F4} L, arm {metrics.ArmRatio:F3}, leg {metrics.LegRatio:F3}, sole inside {metrics.SoleInside / L:F4} L, root step {metrics.RootStep / L:F3} L, final foot {metrics.FinalFootError / L:F4} L, slowest hips {metrics.SlowestHips:F2} L/s, hips peak {metrics.HipsPeak:F1} g, trail knee >= {metrics.TrailKnee:F0} deg, lead hip flexion {metrics.LeadFlexion:F0} deg, lead knee-trunk {metrics.LeadKneeClearance:F2} thigh, knee first {plan.KneeFirst}, knee step {metrics.KneeStep:F3} L, ankle step {metrics.AnkleStep:F3} L, knee turn {metrics.KneeTurn:F0} deg, feet crossing {metrics.FeetCrossing:F2} L\n  arm@ {metrics.ArmWhere}\n  leg@ {metrics.LegWhere}\n  lead hip@ {metrics.LeadFlexionWhere}\n  hips peak@ {metrics.HipsPeakWhere}\n  sole@ {metrics.SoleWhere}");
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
            Assert.That(m.SoleInside, Is.LessThanOrEqualTo(.003f * L), $"sole inside the ledge: {m.SoleWhere}");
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
            Assert.That(m.HipsPeak, Is.LessThan(21f), $"hips acceleration peak: {m.HipsPeakWhere}");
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
            var hold = default(UHPAMantlePlan);
            float t = 0f;
            for (int i = 0; i < 12; i++)
            {
                t += input.DeltaTime / plan.Duration;
                MantleCycle.SampleRoot(plan, t, out input.RootPosition, out input.RootRotation);
                input.Mantle = new UHPAMantleCommand { Active = 1, Time = t, Plan = plan };
                GaitCycle.Step(ref state, body, settings, input, ref hold, out _, false);
            }
            // Support lost: the controller drops back to the floor and stops mantling.
            input.Mantle = default;
            input.RootPosition.y = 0f;
            UHPAGaitOutput output = default;
            for (int i = 0; i < 30; i++) GaitCycle.Step(ref state, body, settings, input, ref hold, out output, false);
            Assert.That(state.ResetCount, Is.Zero);
            Assert.That(output.Mantle.Blend, Is.Zero, "blended back to the gait");
            Assert.That(state.NonFiniteInputCount, Is.Zero);
        }
    }
}
