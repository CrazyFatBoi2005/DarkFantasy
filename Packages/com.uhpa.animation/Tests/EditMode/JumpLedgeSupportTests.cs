using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    /// <summary>Grounded edge recovery must not create support from a missing or stale ground query.</summary>
    public sealed class JumpLedgeSupportTests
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
        public void TearDown() { baked?.Dispose(); rig?.Dispose(); }

        private UHPAGaitInput Input(float height) => new UHPAGaitInput
        {
            RootPosition = new float3(0, height, 0), RootRotation = quaternion.identity,
            GroundPoint = new float3(0, height, 0), GroundNormal = new float3(0, 1, 0),
            SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
            HasGroundedSample = 1, Grounded = 1, DeltaTime = 1f / 120f
        };

        private static UHPAGroundHit Hit(float3 point, float height)
            => new UHPAGroundHit { Point = new float3(point.x, height, point.z), Normal = new float3(0, 1, 0), Valid = 1 };

        private UHPAGaitState ReachingPastEdge(UHPAGaitInput input, bool knownUnsupported)
        {
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            state.Transition = UHPAGaitTransition.Stopping;
            state.DutyFactor = .6f;
            state.Frequency = settings.WalkFrequencyMin;
            state.LeftFoot.Planted = 0;
            state.LeftFoot.LandingUnsupported = (byte)(knownUnsupported ? 1 : 0);
            state.LeftFoot.StepOverBase = input.RootPosition.y;
            state.LeftFoot.LandingTarget += new float3(0, 0, .6f * body.MinimumLegReach);
            state.LeftFoot.ContactPosition = state.LeftFoot.LandingTarget;
            state.LeftFoot.SwingProgress = 1f;
            state.LeftFoot.SwingSeconds = (1f - state.DutyFactor) / state.Frequency;
            return state;
        }

        [TestCase(.5f, false)] [TestCase(1f, false)]
        [TestCase(.5f, true)] [TestCase(1f, true)]
        public void CompletedSwingCannotPlantOverADeepDropWhenTheHostStops(float height, bool sampled)
        {
            var input = Input(height * body.MinimumLegReach);
            var state = ReachingPastEdge(input, false);
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, 0f);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, height * body.MinimumLegReach);
            if (sampled)
                input.LeftSwingProfile = new UHPASwingProfile { Valid = 1, HasSampleChord = 1,
                    SampleStart = state.LeftFoot.LiftoffPoint, SampleEnd = state.LeftFoot.LandingTarget,
                    HeightsA = new float4(height * body.MinimumLegReach), HeightsB = float4.zero };
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero, "StopStep must obey the same missing-support rule as CycleFoot");
            Assert.That(state.LeftFoot.StepCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
        }

        [Test]
        public void AFootLeavingTheFlatCrestCanLandOnTheHostsCurrentSlope()
        {
            float length = body.MinimumLegReach, rise = .6f * length;
            float halfRun = .5f * rise / math.tan(math.radians(30f));
            var input = Input(.5f * rise);
            input.GroundNormal = math.normalize(new float3(0f, 1f, math.tan(math.radians(30f))));
            var state = ReachingPastEdge(input, false);
            state.LeftFoot.LiftoffPoint = new float3(state.LeftFoot.ContactPosition.x, rise, -halfRun);
            state.LeftFoot.LiftoffNormal = new float3(0f, 1f, 0f);
            state.LeftFoot.StepOverBase = rise;
            state.LeftFoot.LandingTarget = new float3(state.LeftFoot.ContactPosition.x, 0f, halfRun);
            state.LeftFoot.ContactPosition = state.LeftFoot.LandingTarget;
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, 0f);
            input.LeftGroundHit.Normal = input.GroundNormal;
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, input.RootPosition.y);
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.Zero);
            // The idle controller can immediately start gathering after this valid touchdown.
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(1));
            Assert.That(state.LeftFoot.LastPlantPosition.y, Is.EqualTo(0f).Within(1e-4f * length));
        }

        [TestCase(true)] [TestCase(false)]
        public void SlopeToFloorNeedsSamplesConfirmingTheConnectedPlanes(bool connected)
        {
            float length = body.MinimumLegReach, rise = .6f * length, tangent = math.tan(math.radians(30f));
            float halfRun = .5f * rise / tangent;
            var input = Input(.5f * rise);
            input.GroundNormal = math.normalize(new float3(0f, 1f, tangent));
            var state = ReachingPastEdge(input, false);
            state.LeftFoot.LiftoffPoint = new float3(state.LeftFoot.ContactPosition.x, rise, -halfRun);
            state.LeftFoot.LiftoffNormal = input.GroundNormal;
            state.LeftFoot.StepOverBase = rise;
            state.LeftFoot.LandingTarget = new float3(state.LeftFoot.ContactPosition.x, 0f,
                halfRun + .5f * settings.FootLengthHeightFraction * body.Height);
            state.LeftFoot.ContactPosition = state.LeftFoot.LandingTarget;
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, 0f);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, input.RootPosition.y);
            var profile = new UHPASwingProfile { Valid = 1, HasSampleChord = 1,
                SampleStart = state.LeftFoot.LiftoffPoint, SampleEnd = state.LeftFoot.LandingTarget };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float3 point = math.lerp(profile.SampleStart, profile.SampleEnd, UHPASwingProfile.Parameter(k));
                float height = math.max(0f, rise - (point.z - profile.SampleStart.z) * tangent);
                if (k < 4) profile.HeightsA[k] = height; else profile.HeightsB[k - 4] = height;
            }
            if (!connected) profile.HeightsA[2] = 0f; // A missing section cannot be inferred from endpoint planes.
            input.LeftSwingProfile = profile;
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(connected ? 0 : 1));
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(connected ? 1 : 0));
        }

        [Test]
        public void MissingSwingProfileCannotLiftTheDepartingFootOntoItsFutureTread()
        {
            float length = body.MinimumLegReach;
            var input = Input(0f);
            var state = ReachingPastEdge(input, false);
            state.LeftFoot.SwingProgress = .1f;
            state.LeftFoot.SwingSeconds = .4f;
            state.LeftFoot.LandingTarget.y = .5f * length;
            state.LeftFoot.ContactPosition = state.LeftFoot.LiftoffPoint;
            input.HasTerrainProbeSample = 1;
            // The target ray hit the upper tread, but one intermediate ray missed.
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, .5f * length);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, 0f);
            Assert.That(input.LeftSwingProfile.Valid, Is.Zero);
            GaitCycle.Step(ref state, body, settings, input, out var output);
            Assert.That(output.LeftFoot.Position.y - body.LeftLeg.EndReference.y,
                Is.LessThan(.25f * length), "the early swing must leave the lower tread continuously");
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.NonFiniteInputCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
        }

        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void ReplannedSwingKeepsRemoteObstacleAtItsSampledWorldPosition(int hz)
        {
            float length = body.MinimumLegReach;
            var input = Input(0f);
            input.DeltaTime = 1f / hz;
            input.HasTerrainProbeSample = 1;
            var state = ReachingPastEdge(input, false);
            state.LeftFoot.SwingProgress = .12f;
            state.LeftFoot.SwingSeconds = .4f;
            state.LeftFoot.LandingTarget = state.LeftFoot.LiftoffPoint + new float3(0, 0, .3f * length);
            state.LeftFoot.ContactPosition = state.LeftFoot.LiftoffPoint;
            state.LeftFoot.HeldLift = 0f;
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, 0f);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, 0f);
            var profile = new UHPASwingProfile { Valid = 1, HasSampleChord = 1,
                SampleStart = state.LeftFoot.LiftoffPoint,
                SampleEnd = state.LeftFoot.LiftoffPoint + new float3(0, 0, 1.4f * length) };
            // The new landing ends before the obstacle on the old long chord. A raw height-only
            // profile incorrectly compresses that obstacle under this early swing's toe.
            profile.HeightsB = new float4(0f, 0f, .4f * length, .4f * length);
            input.LeftSwingProfile = profile;
            var flat = state;
            var flatInput = input;
            flatInput.LeftSwingProfile.HeightsB = float4.zero;
            GaitCycle.Step(ref flat, body, settings, flatInput, out var control);
            GaitCycle.Step(ref state, body, settings, input, out var actual);
            Assert.That(math.distance(actual.LeftFoot.Position, control.LeftFoot.Position),
                Is.LessThan(.005f * length), "a distant riser must not move underneath a shortened step");
            Assert.That(state.LeftFoot.HeldLift, Is.LessThan(.005f * length));

            // A real obstacle inside the shortened chord still needs clearance.
            var near = ReachingPastEdge(flatInput, false);
            near.LeftFoot = flat.LeftFoot;
            near.LeftFoot.SwingProgress = .12f;
            near.LeftFoot.HeldLift = 0f;
            profile.SampleEnd = near.LeftFoot.LandingTarget;
            profile.HeightsA = profile.HeightsB = new float4(.25f * length);
            input.LeftSwingProfile = profile;
            GaitCycle.Step(ref near, body, settings, input, out _);
            Assert.That(near.LeftFoot.HeldLift, Is.GreaterThan(.005f * length),
                "sample ownership must not disable clearance of an actual obstacle");
        }

        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void FlatTerrainRetargetHasTheSameContinuityAsAnUnprobedFlatFloor(int hz)
        {
            float length = body.MinimumLegReach;
            var input = Input(0f);
            input.DeltaTime = 1f / hz;
            input.HasTerrainProbeSample = 1;
            var state = ReachingPastEdge(input, false);
            state.LeftFoot.SwingProgress = .8f;
            state.LeftFoot.SwingSeconds = .4f;
            state.LeftFoot.SwingTracked = 1;
            state.LeftFoot.LastLandingTarget = state.LeftFoot.LandingTarget;
            state.LeftFoot.LandingTarget.z -= .3f * length;
            var control = state;
            GaitCycle.Step(ref control, body, settings, input, out var expected);
            input.LeftSwingProfile = new UHPASwingProfile { Valid = 1 };
            GaitCycle.Step(ref state, body, settings, input, out var actual);
            Assert.That(math.distance(actual.LeftFoot.Position.xz, expected.LeftFoot.Position.xz),
                Is.LessThan(.005f * length), "flat probe data must not discard stop/replan inertialization");
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void UnknownSupportStaysFreeThenFreshSupportAllowsStoppingOrBackingAway(bool missingProbe, bool backAway)
        {
            float length = body.MinimumLegReach;
            var input = Input(length);
            var state = ReachingPastEdge(input, true);
            float edge = body.LeftLeg.ContactReference.z + .3f * length;
            for (int frame = 0; frame < 30; frame++)
            {
                input.LeftGroundHit = missingProbe ? default
                    : Hit(state.LeftFoot.LandingTarget + new float3(0, 0, length), length);
                input.RightGroundHit = Hit(state.RightFoot.ContactPosition, length);
                GaitCycle.Step(ref state, body, settings, input, out _);
                Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1), "a missing/stale result is not new support");
                Assert.That(state.LeftFoot.Planted, Is.Zero, "must wait for a fresh supported landing");
            }
            for (int frame = 0; frame < 360; frame++)
            {
                float speed = backAway && frame < 120 ? -.25f * length : 0f;
                input.RootPosition.z += speed * input.DeltaTime;
                input.ActualVelocity = new float3(0, 0, speed);
                input.GroundPoint = input.RootPosition;
                float3 left = state.LeftFoot.Planted != 0 ? state.LeftFoot.ContactPosition : state.LeftFoot.LandingTarget;
                float3 right = state.RightFoot.Planted != 0 ? state.RightFoot.ContactPosition : state.RightFoot.LandingTarget;
                input.LeftGroundHit = Hit(left, left.z < edge ? length : 0f);
                input.RightGroundHit = Hit(right, right.z < edge ? length : 0f);
                GaitCycle.Step(ref state, body, settings, input, out _);
                if (state.LeftFoot.Planted != 0)
                {
                    Assert.That(state.LeftFoot.ContactPosition.z, Is.LessThan(edge), "gather onto the supported side of the edge");
                    Assert.That(state.LeftFoot.ContactPosition.y, Is.EqualTo(length).Within(1e-4f * length));
                }
            }
            Assert.That(state.LeftFoot.Planted, Is.EqualTo(1));
            Assert.That(state.LeftFoot.LandingUnsupported, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.GreaterThan(0));
            Assert.That(state.NonFiniteInputCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DescendingTwoRisersUsesTheOtherSupportButStaleStairDataCannotAuthorizeACliff(bool cliff)
        {
            float length = body.MinimumLegReach, rise = .4f * length, tread = .45f * length;
            var input = Input(rise);
            input.RootRotation = quaternion.RotateY(math.PI);
            input.ActualVelocity = new float3(0, 0, -math.sqrt(.2f * settings.Gravity * length));
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            state.Transition = UHPAGaitTransition.Moving;
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = input.ActualVelocity;
            state.DutyFactor = .6f; state.Phase = .1f;
            state.StairEdgeValid = 1;
            state.StairTread = state.StairTreadMin = state.StairTreadMax = tread;
            state.StairRise = rise; state.StairUphill = new float3(0, 0, 1);
            state.LeftFoot.Planted = 0;
            state.LeftFoot.SwingProgress = 1f;
            state.LeftFoot.StepOverBase = 2f * rise;
            state.LeftFoot.LiftoffPoint.y = 2f * rise;
            state.LeftFoot.LandingTarget = new float3(state.LeftFoot.ContactPosition.x, cliff ? -length : 0f, -tread);
            state.RightFoot.ContactPosition.y = rise;
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, state.LeftFoot.LandingTarget.y);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, rise);
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(cliff ? 1 : 0));
            Assert.That(state.LeftFoot.Planted, Is.EqualTo(cliff ? 0 : 1),
                "a normal next tread is one rise below the other foot, although two below this liftoff");
            Assert.That(state.NonFiniteInputCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
        }

        [Test]
        public void CliffHeightCannotBecomeAWalkableRiserWhileTheOldStairGridIsStillValid()
        {
            float length = body.MinimumLegReach, height = 1.5f * length;
            var input = Input(height);
            input.ActualVelocity = new float3(0, 0, math.sqrt(.8f * settings.Gravity * length));
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            state.Transition = UHPAGaitTransition.Moving;
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = input.ActualVelocity;
            state.DutyFactor = .6f; state.Phase = .1f;
            // The real cliff trace retained a grid while its one newly observed edge replaced StairRise.
            state.StairEdgeValid = 1;
            state.StairTread = state.StairTreadMin = state.StairTreadMax = 2f * length;
            state.StairRise = height; state.StairUphill = new float3(0, 0, -1);
            state.LeftFoot.Planted = 0;
            state.LeftFoot.SwingProgress = 1f;
            state.LeftFoot.StepOverBase = height;
            state.LeftFoot.LiftoffPoint.y = height;
            state.LeftFoot.LandingTarget = new float3(state.LeftFoot.ContactPosition.x, 0, .5f * length);
            state.RightFoot.ContactPosition.y = height;
            input.LeftGroundHit = Hit(state.LeftFoot.LandingTarget, 0f);
            input.RightGroundHit = Hit(state.RightFoot.ContactPosition, height);
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero, "an old grid cannot make a whole-leg cliff walkable");
            Assert.That(state.LeftFoot.LandingTarget.y, Is.EqualTo(height).Within(.001f * length),
                "keep the swing support plane at ledge height until the host actually leaves it");
            Assert.That(state.NonFiniteInputCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
        }
    }
}
