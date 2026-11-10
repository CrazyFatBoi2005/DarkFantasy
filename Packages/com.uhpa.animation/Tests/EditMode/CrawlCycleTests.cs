using NUnit.Framework;
using UHPA.Animation;
using UHPA.Locomotion;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class CrawlCycleTests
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

        private static UHPAGaitInput Input(float dt = 1f / 120f) => new UHPAGaitInput
        {
            CrawlRequested = 1,
            RootRotation = quaternion.identity,
            GroundNormal = new float3(0, 1, 0),
            SupportRotation = quaternion.identity,
            SupportDeltaRotation = quaternion.identity,
            DeltaTime = dt
        };

        [TestCase(0f)]
        [TestCase(.5f)]
        public void LandingRemainsReachableThroughoutPredictedStance(float yawRate)
        {
            var input = Input();
            input.ActualVelocity = new float3(0,0,.2f*math.sqrt(settings.Gravity*body.MinimumLegReach));
            input.YawRate = yawRate;
            var state = new UHPACrawlState { Stride = settings.CrawlStrideFraction*body.MinimumLegReach, DutyFactor = CrawlCycle.FourSupportDuty };
            state.NominalPitch = CrawlBodySolver.NominalPitch(body, settings, state.Stride);
            float rate = (math.length(input.ActualVelocity)+math.abs(yawRate)*CrawlCycle.TurningRadius(body))/state.Stride;
            foreach (bool palm in new[]{true,false})
                foreach (bool left in new[]{true,false})
                {
                    var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
                    float depth = palm ? CrawlContact.PalmDepth(limb, body, settings) : limb.MiddleContactDepth;
                    float limbDuty = CrawlCycle.Duty(false, palm);
                    var landing = CrawlCycle.Landing(body,state,settings,input,left,palm,1f-limbDuty);
                    // Knees: reach at touchdown only; the rolling shin and pelvis height cover stance.
                    for (int sample=0;sample<=(palm ? 32 : 0);sample++)
                    {
                        float time = (1f-limbDuty+limbDuty*sample/32)/rate;
                        var upper = CrawlCycle.PredictUpper(body,state,input,left,palm,time);
                        float ratio = math.distance(landing+new float3(0,depth,0),upper)/(palm ? limb.Reach : limb.UpperLength);
                        if (palm)
                            Assert.That(ratio,Is.LessThanOrEqualTo(.97f),$"palm={palm}, left={left}, sample={sample}");
                        else
                        {
                            // Knees touch down ahead of the hip; the pelvis lowers onto the planted thigh,
                            // so only the horizontal offset must stay within the thigh length.
                            float3 offset = landing-upper; offset.y = 0f;
                            Assert.That(math.length(offset)/limb.UpperLength,Is.LessThanOrEqualTo(.97f),$"knee left={left}");
                        }
                    }
                }
        }

        [Test]
        public void FourSupportSwingsInDiagonalCouplets()
        {
            const int samples = 1000;
            var planted = new int[4];
            for (int i = 0; i < samples; i++)
            {
                float phase = (i + .5f) / samples;
                var swinging = new bool[4];
                int count = 0;
                for (int support = 0; support < 4; support++)
                {
                    swinging[support] = CrawlCycle.PhaseForSupport(phase, support) >= CrawlCycle.Duty(false, (support & 1) == 0);
                    if (swinging[support]) count++; else planted[support]++;
                }
                // Indices LH, RK, RH, LK: at most a diagonal pair is airborne, never a same-side pair.
                Assert.That(count, Is.LessThanOrEqualTo(2), $"phase {phase}");
                Assert.That(!(swinging[0] && swinging[3]) && !(swinging[2] && swinging[1]), Is.True, $"phase {phase}");
            }
            for (int support = 0; support < 4; support++)
                Assert.That((float)planted[support] / samples, Is.EqualTo(CrawlCycle.Duty(false, (support & 1) == 0)).Within(.001f));
            // The hand leads its diagonal knee by the lag.
            float early = .5f * CrawlCycle.DiagonalLag;
            Assert.That(CrawlCycle.PhaseForSupport(early, 0) >= CrawlCycle.PalmDuty, Is.True);
            Assert.That(CrawlCycle.PhaseForSupport(early, 1) >= CrawlCycle.KneeDuty, Is.False);
        }

        [TestCase(0f)]
        [TestCase(.6f)]
        public void TurningAndBrakingKeepADiagonalSupportPairPlanted(float yawRate)
        {
            // Route-like input: speed surges and brakes to a near stop while the root yaws. Reach-driven
            // palm liftoffs used to fire out of schedule here, leaving one knee under the body.
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float cap = CrawlCycle.SpeedCap(body, settings, input);
            float yaw = 0f;
            int frames = 120 * 20;
            for (int frame = 1; frame <= frames; frame++)
            {
                float t = frame / 120f;
                float speed = cap * (.55f + .45f * math.sin(2f * math.PI * t / 6f));
                float turn = yawRate * math.sign(math.sin(2f * math.PI * t / 8f));
                yaw += turn * input.DeltaTime;
                input.YawRate = turn;
                input.RootRotation = quaternion.RotateY(yaw);
                input.ActualVelocity = math.rotate(input.RootRotation, new float3(0, 0, speed));
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out _);
                var c = state.Crawl;
                bool lh = c.LeftPalm.Planted != 0, rh = c.RightPalm.Planted != 0;
                bool lk = c.LeftKnee.Planted != 0, rk = c.RightKnee.Planted != 0;
                Assert.That((lh && rk) || (rh && lk), Is.True,
                    $"frame {frame}: LH={lh} RH={rh} LK={lk} RK={rk}, phase={c.Phase:F3}");
            }
            // The guard delays liftoffs; it must not freeze the gait.
            var crawl = state.Crawl;
            int fewest = math.min(math.min(crawl.LeftPalm.StepCount, crawl.RightPalm.StepCount),
                math.min(crawl.LeftKnee.StepCount, crawl.RightKnee.StepCount));
            Assert.That(fewest, Is.GreaterThan(5));
        }

        [Test]
        public void CrawlStaysSmoothThroughStopsAndTurnsOnTheSpot()
        {
            // Route with full stops and abrupt turns on the spot (yaw-rate steps, as from a stick).
            // Regressions guarded: pelvis chasing supports fore-aft/sideways, solver chatter, planted knee
            // flips between thigh-sphere roots, palm landing targets jumping near standstill or on a turn.
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float cap = CrawlCycle.SpeedCap(body, settings, input);
            float dt = input.DeltaTime, yaw = 0f;
            float stride = settings.CrawlStrideFraction * body.MinimumLegReach;
            float lift = .035f * body.MinimumLegReach;
            float tMin = CrawlCycle.MinimumSwingSeconds;
            // SmootherStep peak acceleration over the longest swing in the shortest allowed time, plus the
            // lift arc; any per-frame second difference above it is a jump, not motion.
            float swingBound = (5.77f * stride + math.PI * math.PI * lift) / (tMin * tMin) * dt * dt;
            float pelvisBound = 3f * settings.Gravity * dt * dt;
            float3 p1 = default, p2 = default, k1 = default, k2 = default, h1 = default, h2 = default;
            int pelvisN = 0, kneeN = 0, palmN = 0;
            for (int frame = 1; frame <= 120 * 20; frame++)
            {
                float t = frame / 120f;
                float speed = cap * math.max(0f, math.sin(2f * math.PI * t / 6f));
                float turn = speed < .05f * cap ? .8f : 0f;
                yaw += turn * dt;
                input.YawRate = turn;
                input.RootRotation = quaternion.RotateY(yaw);
                input.ActualVelocity = math.rotate(input.RootRotation, new float3(0, 0, speed));
                input.RootPosition += input.ActualVelocity * dt;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                if (frame < 240) continue;
                var c = state.Crawl;
                Assert.That(math.length(output.PelvisOffsetInRoot.xz), Is.LessThan(1e-5f), "pelvis follows the root horizontally");
                float3 pelvis = output.PelvisOffsetInRoot;
                if (pelvisN++ >= 2)
                    Assert.That(math.length(pelvis - 2f * p1 + p2), Is.LessThanOrEqualTo(pelvisBound), $"pelvis snap, frame {frame}");
                p2 = p1; p1 = pelvis;
                if (c.LeftKnee.Planted != 0)
                {
                    if (kneeN++ >= 2)
                        Assert.That(math.length(output.LeftKnee.Position - 2f * k1 + k2), Is.LessThanOrEqualTo(swingBound), $"planted knee target jump, frame {frame}");
                    k2 = k1; k1 = output.LeftKnee.Position;
                }
                else kneeN = 0;
                if (c.LeftPalm.Planted == 0)
                {
                    // This swing's own distance when it is longer than a stride (the body was accelerating).
                    float distance = math.max(stride, math.distance(c.LeftPalm.LiftoffPoint, c.LeftPalm.LandingTarget));
                    float palmBound = (5.77f * distance + math.PI * math.PI * lift) / (tMin * tMin) * dt * dt;
                    if (palmN++ >= 2)
                        Assert.That(math.length(output.LeftPalm.Position - 2f * h1 + h2), Is.LessThanOrEqualTo(palmBound), $"swinging palm jump, frame {frame}");
                    h2 = h1; h1 = output.LeftPalm.Position;
                }
                else palmN = 0;
            }
        }

        [Test]
        public void PalmsArePlannedWithinTheStanceArm()
        {
            // Planning at the extension limit put Watcher's arm at 95-99% reach at every touchdown and
            // tiny bobs re-planned the palm (extra hand steps). Landings stay within the stance arm.
            var input = Input();
            input.ActualVelocity = new float3(0, 0, .6f * CrawlCycle.SpeedCap(body, settings, input));
            var state = new UHPACrawlState { Stride = settings.CrawlStrideFraction * body.MinimumLegReach, DutyFactor = CrawlCycle.FourSupportDuty };
            state.NominalPitch = CrawlBodySolver.NominalPitch(body, settings, state.Stride);
            foreach (bool left in new[] { true, false })
            {
                var arm = left ? body.LeftArm : body.RightArm;
                float depth = CrawlContact.PalmDepth(arm, body, settings);
                var landing = CrawlCycle.Landing(body, state, settings, input, left, true, 1f - CrawlCycle.Duty(false, true));
                float rate = math.length(input.ActualVelocity) / state.Stride;
                var shoulder = CrawlCycle.PredictUpper(body, state, input, left, true, (1f - CrawlCycle.Duty(false, true)) / rate);
                Assert.That(math.distance(landing + new float3(0, depth, 0), shoulder),
                    Is.LessThanOrEqualTo(CrawlBodySolver.PreferredArmDistance(arm) + 1e-4f), left ? "left" : "right");
            }
        }

        [Test]
        public void CrawlPhaseTracksTravelledDistanceAtThirtySixtyAndOneTwentyHz()
        {
            var slow = Simulate(30);
            var medium = Simulate(60);
            var fast = Simulate(120);
            Assert.That(CyclicDistance(slow.Crawl.Phase, fast.Crawl.Phase), Is.LessThan(1e-4f));
            Assert.That(CyclicDistance(medium.Crawl.Phase, fast.Crawl.Phase), Is.LessThan(1e-4f));
            Assert.That(slow.Crawl.DutyFactor, Is.EqualTo(CrawlCycle.FourSupportDuty).Within(1e-5f));
            Assert.That(slow.Crawl.Stride, Is.EqualTo(settings.CrawlStrideFraction * body.MinimumLegReach).Within(1e-5f));
            Assert.That(slow.LastOutput.Mode, Is.EqualTo(UHPAGaitMode.Crawl));
        }

        private UHPAGaitState Simulate(int hz)
        {
            var state = new UHPAGaitState();
            var input = Input(1f / hz);
            float speed = CrawlCycle.SpeedCap(body, settings, input) * .6f;
            GaitCycle.Initialize(ref state, body, settings, input);
            input.ActualVelocity = new float3(0, 0, speed);
            for (int frame = 1; frame <= hz * 5; frame++)
            {
                input.RootPosition.z = speed * frame / hz;
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            return state;
        }

        private static float RotationAngle(quaternion rotation)
            => 2f * math.acos(math.clamp(math.abs(rotation.value.w), 0f, 1f));

        private static float CyclicDistance(float a, float b)
        {
            float delta = math.abs(a - b);
            return math.min(delta, 1f - delta);
        }

        [Test]
        public void RightHandItemTucksArmAndUsesThreeSupportsAtSeventyPercentSpeed()
        {
            var free = Input();
            var held = free;
            held.RightHandHeld = 1;
            float freeSpeed = CrawlCycle.SpeedCap(body, settings, free);
            Assert.That(CrawlCycle.SpeedCap(body, settings, held), Is.EqualTo(freeSpeed * .7f).Within(1e-6f));
            var state = new UHPAGaitState();
            for (int frame = 0; frame < 120; frame++)
            {
                held.RootPosition.z = frame * .002f;
                held.ActualVelocity.z = .24f;
                GaitCycle.Step(ref state, body, settings, held, out _);
            }
            Assert.That(state.LastOutput.Mode, Is.EqualTo(UHPAGaitMode.Crawl));
            Assert.That(state.LastOutput.CrawlRejected, Is.EqualTo(UHPACrawlRejectedReason.None));
            // The held arm stays IK-owned (carry pose), but it is not a support.
            Assert.That(state.LastOutput.RightHand.Weight, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(state.LastOutput.RightPalm.Weight, Is.Zero);
            Assert.That(state.LastOutput.LeftPalm.Weight, Is.GreaterThan(0));
            Assert.That(state.LastOutput.LeftFoot.Weight, Is.GreaterThan(0));
            Assert.That(state.LastOutput.RightFoot.Weight, Is.GreaterThan(0));
        }

        // Supports in the order LH, RK, RH, LK of PhaseForSupport; a lost leg removes its knee slot.
        [TestCase(true)]
        [TestCase(false)]
        public void LostLegCrawlsOnThreeSupportsAtSeventyPercentSpeed(bool left)
        {
            var healthy = Input();
            var lost = healthy;
            if (left) lost.LeftLegMissing = 1; else lost.RightLegMissing = 1;
            Assert.That(CrawlCycle.SpeedCap(body, settings, lost),
                Is.EqualTo(CrawlCycle.SpeedCap(body, settings, healthy) * settings.CrawlMissingLegSpeedFactor).Within(1e-6f));
            Assert.That(settings.CrawlMissingLegSpeedFactor, Is.EqualTo(settings.CrawlHeldSpeedFactor), "hypothesis: the three-support factor");
            var source = new UHPAGaitMotionSource(baked, settings);
            var pose = new UHPAPoseInput();
            float travel = .5f * math.sqrt(settings.Gravity * body.MinimumLegReach) * .3f;
            int swingFrames = 0;
            for (int frame = 0; frame < 120 * 12; frame++)
            {
                lost.RootPosition.z = frame * travel / 120f;
                lost.ActualVelocity.z = travel;
                source.SetInput(lost);
                source.Fill(ref pose, lost.DeltaTime);
                Assert.That(pose.IsFinite, Is.True, $"frame {frame}");
                var output = source.Output;
                var missing = left ? output.LeftKnee : output.RightKnee;
                var present = left ? output.RightKnee : output.LeftKnee;
                var missingLeg = left ? pose.LeftLeg : pose.RightLeg;
                if (frame > 120)
                {
                    Assert.That(missing.Weight, Is.Zero, "no support from the lost leg");
                    Assert.That(missingLeg.Weight, Is.Zero, "the lost leg is not driven");
                    Assert.That(present.Weight, Is.GreaterThan(0));
                    Assert.That(output.LeftPalm.Weight, Is.GreaterThan(0));
                    Assert.That(output.RightPalm.Weight, Is.GreaterThan(0));
                    Assert.That(output.CrawlSpeedCap, Is.EqualTo(CrawlCycle.SpeedCap(body, settings, lost)).Within(1e-5f));
                    var crawl = source.State.Crawl;
                    int planted = crawl.LeftPalm.Planted + crawl.RightPalm.Planted + (left ? crawl.RightKnee.Planted : crawl.LeftKnee.Planted);
                    // Three real supports: at least two on the floor at every moment.
                    Assert.That(planted, Is.GreaterThanOrEqualTo(2), $"frame {frame}");
                    if (planted == 2) swingFrames++;
                }
            }
            Assert.That(source.Output.Mode, Is.EqualTo(UHPAGaitMode.Crawl));
            Assert.That(swingFrames, Is.GreaterThan(100), "the three supports swing one at a time");
        }

        [Test]
        public void LostLegSlotsAreThreeEvenPhases()
        {
            // Left leg lost: LH 0, RK 1, RH 2; right leg lost: LH 0, RH 1, LK 3 (see CrawlCycle.Integrate).
            foreach (int[] slots in new[] { new[] { 0, 1, 2 }, new[] { 0, 1, 3 } })
            {
                const int samples = 900;
                int maxSwinging = 0;
                for (int i = 0; i < samples; i++)
                {
                    int swinging = 0;
                    foreach (int slot in slots)
                        if (CrawlCycle.PhaseForSupport(i / (float)samples, slot, true) >= CrawlCycle.ThreeSupportDuty) swinging++;
                    maxSwinging = math.max(maxSwinging, swinging);
                }
                Assert.That(maxSwinging, Is.EqualTo(1), "one support swings at a time");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ImmediateCrawlSkipsTheStandingPose(bool left)
        {
            var source = new UHPAGaitMotionSource(baked, settings);
            var pose = new UHPAPoseInput();
            var input = Input();
            if (left) input.LeftLegMissing = 1; else input.RightLegMissing = 1;
            input.CrawlImmediate = 1;
            for (int frame = 0; frame < 3; frame++)
            {
                source.SetInput(input);
                source.Fill(ref pose, input.DeltaTime);
                Assert.That(source.Output.CrawlBlend, Is.EqualTo(1f).Within(1e-4f), $"frame {frame}");
                Assert.That(pose.IsFinite, Is.True);
                Assert.That(math.degrees(RotationAngle(pose.PelvisRotation)), Is.InRange(40f, 95f), "body already prone");
            }
        }

        [Test]
        public void BothLegsLostAndMixedCasesStayFinite()
        {
            var source = new UHPAGaitMotionSource(baked, settings);
            var pose = new UHPAPoseInput();
            var input = Input();
            for (int frame = 0; frame < 120 * 6; frame++)
            {
                input.LeftLegMissing = (byte)(frame >= 60 && frame < 500 ? 1 : 0);
                input.RightLegMissing = (byte)(frame >= 240 && frame < 600 ? 1 : 0);
                input.RightHandHeld = (byte)(frame >= 300 && frame < 400 ? 1 : 0);
                input.RootPosition.z = frame * .0015f;
                input.ActualVelocity.z = .18f;
                source.SetInput(input);
                source.Fill(ref pose, input.DeltaTime);
                Assert.That(pose.IsFinite, Is.True, $"frame {frame}");
                Assert.That(math.isfinite(source.Output.CrawlSpeedCap), Is.True);
            }
        }

        [Test]
        public void TwoHandedItemRejectsCrawlAndKeepsUprightPose()
        {
            var input = Input();
            input.LeftHandHeld = input.RightHandHeld = 1;
            var state = new UHPAGaitState();
            for (int frame = 0; frame < 120; frame++)
                GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LastOutput.CrawlRejected, Is.EqualTo(UHPACrawlRejectedReason.HandsOccupied));
            Assert.That(state.LastOutput.Mode, Is.Not.EqualTo(UHPAGaitMode.Crawl));
            Assert.That(state.LastOutput.CrawlBlend, Is.Zero);
            Assert.That(RotationAngle(state.LastOutput.PelvisRotation), Is.LessThan(.01f));
            Assert.That(state.LastOutput.LeftHand.Weight, Is.Zero);
            Assert.That(state.LastOutput.RightHand.Weight, Is.Zero);
        }

        [Test]
        public void StationaryCrawlDoesNotAdvanceSupportPhase()
        {
            var state = new UHPAGaitState();
            var input = Input();
            for (int frame = 0; frame < 120; frame++)
                GaitCycle.Step(ref state, body, settings, input, out _);
            float phase = state.Crawl.Phase;
            for (int frame = 0; frame < 120; frame++)
                GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.Crawl.Phase, Is.EqualTo(phase).Within(1e-6f));
        }

        [Test]
        public void PlantedCrawlSupportContactsStayFixedAndAboveFlatFloor()
        {
            var state = new UHPAGaitState();
            var input = Input();
            UHPAGaitOutput previous = default;
            for (int frame = 0; frame < 600; frame++)
            {
                input.RootPosition.z = frame * .002f;
                input.ActualVelocity.z = .24f;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                if (frame > 120)
                {
                    CheckPlant(previous.LeftKnee, output.LeftKnee);
                    CheckPlant(previous.RightKnee, output.RightKnee);
                    CheckPlant(previous.LeftPalm, output.LeftPalm);
                    CheckPlant(previous.RightPalm, output.RightPalm);
                }
                previous = output;
            }
        }

        private void CheckPlant(UHPAFootGaitOutput previous, UHPAFootGaitOutput current)
        {
            Assert.That(current.ContactPosition.y, Is.GreaterThanOrEqualTo(-.003f * body.MinimumLegReach));
            if (previous.Planted != 0 && current.Planted != 0)
                Assert.That(math.distance(previous.ContactPosition, current.ContactPosition), Is.LessThan(1e-5f));
        }

        [Test]
        public void MotionSourceTransitionsProduceFinitePoseAndSettleToApprovedPitch()
        {
            var source = new UHPAGaitMotionSource(baked, settings);
            var input = Input();
            var pose = new UHPAPoseInput();
            for (int frame = 0; frame < 240; frame++)
            {
                input.CrawlRequested = (byte)(frame < 120 ? 1 : 0);
                source.SetInput(input);
                source.Fill(ref pose, input.DeltaTime);
                Assert.That(pose.IsFinite, Is.True, $"frame {frame}");
                if (frame == 119)
                {
                    float pitch = math.degrees(RotationAngle(pose.PelvisRotation));
                    // Pitch is solved against the supports (whole-body solve), not fixed: a broad posture band.
                    Assert.That(pitch, Is.InRange(50f, 90f));
                    Assert.That(body.HipsReference.y + pose.PelvisOffset.y,
                        Is.LessThanOrEqualTo(.6f * body.HipsReference.y));
                }
            }
            Assert.That(source.Output.CrawlBlend, Is.Zero.Within(1e-5f));
            Assert.That(RotationAngle(pose.PelvisRotation), Is.LessThan(.01f));
        }

        [Test]
        public void InvalidCrawlInputPreservesFiniteAcceptedPose()
        {
            var source = new UHPAGaitMotionSource(baked, settings);
            var input = Input();
            var pose = new UHPAPoseInput();
            for (int frame = 0; frame < 120; frame++)
            {
                source.SetInput(input);
                source.Fill(ref pose, input.DeltaTime);
            }
            float3 pelvis = pose.PelvisOffset;
            input.RootPosition.x = float.NaN;
            source.SetInput(input);
            source.Fill(ref pose, input.DeltaTime);
            Assert.That(pose.IsFinite, Is.True);
            Assert.That(math.distance(pose.PelvisOffset, pelvis), Is.LessThan(1e-6f));
            Assert.That(source.State.NonFiniteInputCount, Is.GreaterThan(0));
        }
    }
}
