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
            var state = new UHPACrawlState { Stride = .35f*body.MinimumLegReach };
            float rate = (math.length(input.ActualVelocity)+math.abs(yawRate)*CrawlCycle.TurningRadius(body))/state.Stride;
            foreach (bool palm in new[]{true,false})
                foreach (bool left in new[]{true,false})
                {
                    var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
                    float depth = palm ? settings.CrawlPalmOffsetFraction*body.MinimumLegReach : limb.MiddleContactDepth;
                    var landing = CrawlCycle.Landing(body,state,settings,input,left,palm,.25f);
                    for (int sample=0;sample<=32;sample++)
                    {
                        float time = (.25f+.75f*sample/32)/rate;
                        var upper = CrawlCycle.PredictUpper(body,state,input,left,palm,time);
                        float ratio = math.distance(landing+new float3(0,depth,0),upper)/(palm ? limb.Reach : limb.UpperLength);
                        Assert.That(ratio,Is.LessThanOrEqualTo(.97f),$"palm={palm}, left={left}, sample={sample}");
                    }
                }
        }

        [Test]
        public void FourSupportSwingOrderIsLeftPalmRightKneeRightPalmLeftKnee()
        {
            const float duty = .75f;
            for (int moving = 0; moving < 4; moving++)
            {
                float phase = moving * .25f + .01f;
                for (int support = 0; support < 4; support++)
                    Assert.That(CrawlCycle.PhaseForSupport(phase, support) >= duty,
                        Is.EqualTo(support == moving), $"phase {phase}, support {support}");
            }
            for (int support = 0; support < 4; support++)
            {
                int plantedSamples = 0;
                const int samples = 1000;
                for (int i = 0; i < samples; i++)
                    if (CrawlCycle.PhaseForSupport((i + .5f) / samples, support) < duty)
                        plantedSamples++;
                Assert.That((float)plantedSamples / samples, Is.EqualTo(duty).Within(.001f));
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
            Assert.That(slow.Crawl.DutyFactor, Is.EqualTo(.75f).Within(1e-5f));
            Assert.That(slow.Crawl.Stride, Is.EqualTo(.35f * body.MinimumLegReach).Within(1e-5f));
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
                    Assert.That(pitch, Is.InRange(62f, 82f));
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
