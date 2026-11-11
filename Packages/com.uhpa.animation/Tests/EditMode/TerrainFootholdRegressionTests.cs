using System.Reflection;
using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    /// <summary>Regression cases for measured-footprint ownership and terrain/clearance separation.</summary>
    public sealed class TerrainFootholdRegressionTests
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

        private static UHPAGroundHit FlatHit(float3 point)
            => new UHPAGroundHit { Point = new float3(point.x, 0f, point.z), Normal = new float3(0, 1, 0), Valid = 1 };

        private void MovingBeforeLeftTouchdown(float dt, out UHPAGaitState state, out UHPAGaitInput input)
        {
            float speed = .4f * math.sqrt(settings.Gravity * body.MinimumLegReach);
            input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity,
                GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity,
                HasTerrainProbeSample = 1,
                HasGroundedSample = 1,
                Grounded = 1,
                ActualVelocity = new float3(0, 0, speed),
                DeltaTime = dt
            };
            state = default;
            GaitCycle.Initialize(ref state, body, settings, input);
            state.Mode = UHPAGaitMode.Walk;
            state.Transition = UHPAGaitTransition.Moving;
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = input.ActualVelocity;
            state.Phase = .999f;
            state.LeftFoot.Planted = 0;
            state.LeftFoot.SwingProgress = .999f;
            state.LeftFoot.TargetFrozen = 0;
            state.LeftFoot.LandingTarget = state.LeftFoot.LiftoffPoint + new float3(0, 0, .25f * body.MinimumLegReach);
            input.LeftGroundHit = FlatHit(state.LeftFoot.LandingTarget);
            input.RightGroundHit = FlatHit(state.RightFoot.ContactPosition);
        }

        private void Advance(ref UHPAGaitState state, ref UHPAGaitInput input)
        {
            input.RootPosition += input.ActualVelocity * input.DeltaTime;
            input.GroundPoint = input.RootPosition;
            GaitCycle.Step(ref state, body, settings, input, out var output);
            Assert.That(output.NonFiniteInputCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero, "The terrain fallback must not reset the gait.");
            Assert.That(math.all(math.isfinite(output.LeftFoot.Position)), Is.True);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void RejectedFootprintSurvivesRetargetAndPhaseWrapUntilFreshSupport(int hz)
        {
            MovingBeforeLeftTouchdown(1f / hz, out var state, out var input);
            int plants = state.LeftFoot.StepCount;
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, SampleTarget = state.LeftFoot.LandingTarget, Blocked = 1
            };
            Advance(ref state, ref input);
            Assert.That(state.Phase, Is.LessThan(state.DutyFactor), "This case must cross touchdown inside the host frame.");
            Assert.That(state.LeftFoot.TerrainRejected, Is.EqualTo(1));
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1),
                "The ordinary centre hit cannot authorize a footprint whose sole was rejected.");
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(plants));

            // No fresh footprint on the next host frame: repeated retargets still cannot invent support.
            input.LeftFoothold = default;
            input.LeftGroundHit = FlatHit(state.LeftFoot.LandingTarget);
            Advance(ref state, ref input);
            Assert.That(state.LeftFoot.TerrainRejected, Is.EqualTo(1));
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(plants));

            // A supported sample from a different footprint must not clear the rejection either.
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 1,
                SampleTarget = state.LeftFoot.LandingTarget + new float3(.05f * body.MinimumLegReach, 0, 0),
                Point = state.LeftFoot.LandingTarget,
                Normal = new float3(0, 1, 0)
            };
            Advance(ref state, ref input);
            Assert.That(state.LeftFoot.TerrainRejected, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(plants));

            // Exact fresh evidence permits the same open swing to finish; no restart or missing step.
            input.LeftGroundHit = FlatHit(state.LeftFoot.LandingTarget);
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 1,
                SampleTarget = state.LeftFoot.LandingTarget,
                Point = input.LeftGroundHit.Point,
                Normal = new float3(0, 1, 0)
            };
            Advance(ref state, ref input);
            Assert.That(state.LeftFoot.TerrainRejected, Is.Zero);
            Assert.That(state.LeftFoot.LandingUnsupported, Is.Zero);
            Assert.That(state.LeftFoot.RecoveringSupport, Is.EqualTo(1), "A late support recovery must gather smoothly instead of snapping to touchdown.");
            for (int frame = 0; frame < hz && state.LeftFoot.StepCount == plants; frame++)
            {
                input.LeftFoothold = default;
                input.LeftGroundHit = FlatHit(state.LeftFoot.LandingTarget);
                Advance(ref state, ref input);
            }
            Assert.That(state.LeftFoot.RecoveringSupport, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(plants + 1));
            Assert.That(state.TerrainFeedback.Blocked, Is.Zero);
        }

        [Test]
        public void ClearanceEnvelopeCannotChangeTheDetectedStairGrid()
        {
            MovingBeforeLeftTouchdown(1f / 240f, out var initial, out _);
            float leg = body.MinimumLegReach;
            initial.StairCycleAge = .5f;
            var foot = initial.LeftFoot;
            foot.LiftoffPoint = new float3(foot.LiftoffPoint.x, 0, 0);
            foot.LandingTarget = new float3(foot.LiftoffPoint.x, .3f * leg, 1.8f * leg);
            var raw = new UHPASwingProfile { Valid = 1 };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float h = (k / 2) * .1f * leg;
                if (k < 4) raw.HeightsA[k] = h; else raw.HeightsB[k - 4] = h;
            }
            var widened = raw;
            widened.HasCentreHeights = 1;
            widened.CentreHeightsA = raw.HeightsA;
            widened.CentreHeightsB = raw.HeightsB;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                // An obstacle beside the chord expands clearance but does not move any stair nosing.
                float h = raw.Height(k) + (k % 2 == 0 ? .15f * leg : 0f);
                if (k < 4) widened.HeightsA[k] = h; else widened.HeightsB[k - 4] = h;
                Assert.That(widened.PerceptionHeight(k), Is.EqualTo(raw.Height(k)));
            }
            Assert.That(widened.Height(0), Is.GreaterThan(raw.Height(0)));
            Assert.That(TerrainFoothold.MixedHeights(widened, 0f, .3f * leg, .005f * leg), Is.False,
                "A lateral clearance peak cannot turn a monotonic stair flight into rough-ground evidence.");
            var rawState = Detect(initial, raw, foot);
            var wideState = Detect(initial, widened, foot);
            Assert.That(rawState.StairEdgeValid, Is.EqualTo(1), "The baseline profile must actually establish a flight.");
            Assert.That(rawState.StairTread, Is.GreaterThan(0f));
            Assert.That(rawState.StairCycleAge, Is.Zero, "A newly observed flight refreshes its cycle age.");
            Assert.That(wideState.StairCycleAge, Is.Zero);
            Assert.That(wideState.StairEdgeValid, Is.EqualTo(rawState.StairEdgeValid));
            Assert.That(wideState.StairTread, Is.EqualTo(rawState.StairTread).Within(1e-6f));
            Assert.That(wideState.StairRise, Is.EqualTo(rawState.StairRise).Within(1e-6f));
            Assert.That(math.distance(wideState.StairEdge, rawState.StairEdge), Is.LessThan(1e-6f));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void StairEvidenceExpiresAfterAnActualCycleRatherThanTheNewInstantaneousPeriod(int frameRate)
        {
            MovingBeforeLeftTouchdown(1f / frameRate, out var state, out _);
            float dt = 1f / frameRate;
            state.StairTread = .4f * body.MinimumLegReach;
            state.StairEdgeValid = state.StairLastRiserValid = 1;
            state.StairSeconds = state.StairCycleAge = 0f;
            state.Frequency = 2.5f;
            // Half a cycle at the slower cadence, with no new riser evidence.
            for (int i = 0; i < frameRate / 5; i++)
                state = Detect(state, default, state.LeftFoot, dt);
            Assert.That(state.StairCycleAge, Is.EqualTo(.5f).Within(1e-5f));
            state.Frequency = 8f;
            state = Detect(state, default, state.LeftFoot, dt);
            Assert.That(state.StairSeconds, Is.GreaterThan(1f / state.Frequency),
                "The previous wall-clock/current-frequency rule would already erase this flight.");
            Assert.That(state.StairCycleAge, Is.LessThan(1f));
            Assert.That(state.StairEdgeValid, Is.EqualTo(1));
            Assert.That(state.StairTread, Is.GreaterThan(0f));
            while (state.StairCycleAge + dt * state.Frequency <= .99f)
                state = Detect(state, default, state.LeftFoot, dt);
            Assert.That(state.StairEdgeValid, Is.EqualTo(1));
            state = Detect(state, default, state.LeftFoot, dt);
            Assert.That(state.StairTread, Is.Zero);
            Assert.That(state.StairEdgeValid, Is.Zero);
            Assert.That(state.StairLastRiserValid, Is.Zero);
            Assert.That(state.StairCycleAge, Is.Zero);
        }

        [Test]
        public void LogicalClearanceOffsetsDoNotBecomeAPhysicalDownThenUpProfile()
        {
            float leg = body.MinimumLegReach;
            var rawFloor = new UHPASwingProfile { Valid = 1 };
            float logicalHeight = .045f * leg;
            Assert.That(TerrainFoothold.MixedHeights(rawFloor, logicalHeight, logicalHeight, .005f * leg), Is.True,
                "Using the logical landing height invents a rise after the sampled floor.");
            Assert.That(TerrainFoothold.MixedHeights(rawFloor, logicalHeight, 0f, .005f * leg), Is.False,
                "The fresh physical endpoint remains on the same floor as every raw centre sample.");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LevelLandingForgetsThePreviousFlightButAnOrdinaryTreadDoesNot(bool longLanding)
        {
            MovingBeforeLeftTouchdown(1f / 240f, out var state, out _);
            float leg = body.MinimumLegReach;
            state.StairTread = .5f * leg;
            state.StairTreadMin = .45f * leg;
            state.StairTreadMax = .55f * leg;
            state.StairRise = .2f * leg;
            state.StairEdgeValid = state.StairLastRiserValid = 1;
            state.StairSeconds = 0f;
            state.StairFlightEntered = 1;
            state.StairFlightStartHeight = 0f;
            var foot = state.LeftFoot;
            foot.Planted = 0;
            foot.LiftoffPoint = new float3(foot.LiftoffPoint.x, .4f * leg, 0);
            foot.LandingTarget = foot.LiftoffPoint + new float3(0, 0, (longLanding ? 2f : .1f) * leg);
            state.LeftFoot = foot;
            state.RightFoot.Planted = 1;
            state.RightFoot.ContactPosition.y = foot.LiftoffPoint.y;
            var flat = new UHPASwingProfile
            {
                Valid = 1,
                HeightsA = new float4(foot.LiftoffPoint.y),
                HeightsB = new float4(foot.LiftoffPoint.y)
            };
            var detected = Detect(state, flat, foot);
            if (longLanding)
            {
                Assert.That(detected.StairTread, Is.Zero);
                Assert.That(detected.StairTreadMin, Is.Zero);
                Assert.That(detected.StairTreadMax, Is.Zero);
                Assert.That(detected.StairRise, Is.Zero);
                Assert.That(detected.StairEdgeValid, Is.Zero);
                Assert.That(detected.StairLastRiserValid, Is.Zero,
                    "The next flight must not pair a fresh riser with one before the landing.");
            }
            else
            {
                Assert.That(detected.StairTread, Is.EqualTo(state.StairTread));
                Assert.That(detected.StairRise, Is.EqualTo(state.StairRise));
                Assert.That(detected.StairEdgeValid, Is.EqualTo(1));
                Assert.That(detected.StairLastRiserValid, Is.EqualTo(1));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void NonFiniteNewTerrainInputPreservesTheAcceptedPose(int corruptField)
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            var accepted = state.LastOutput;
            float phase = state.Phase;
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 1,
                SampleTarget = state.LeftFoot.LandingTarget,
                Point = state.LeftFoot.LandingTarget,
                Normal = new float3(0, 1, 0)
            };
            switch (corruptField)
            {
                case 0: input.LeftFoothold.SampleTarget.x = float.NaN; break;
                case 1: input.LeftFoothold.Point.y = float.NaN; break;
                case 2: input.LeftFoothold.Normal = float3.zero; break;
                case 3: input.LeftFoothold.ClearanceHeight = float.NaN; break;
                default:
                    input.LeftSwingProfile = new UHPASwingProfile { Valid = 1, HasCentreHeights = 1 };
                    input.LeftSwingProfile.CentreHeightsB.w = float.NaN;
                    break;
            }
            GaitCycle.Step(ref state, body, settings, input, out var output);
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(1));
            Assert.That(state.Phase, Is.EqualTo(phase), "Invalid perception must be rejected before the gait advances.");
            Assert.That(output, Is.EqualTo(accepted), "The entire last accepted pose remains available.");
            Assert.That(state.LastOutput, Is.EqualTo(accepted));
            Assert.That(state.ResetCount, Is.Zero);
        }

        [Test]
        public void FittingATiltedConcavityKeepsTheQueriedHorizontalFootprint()
        {
            float leg = body.MinimumLegReach;
            float3 normal = math.normalize(new float3(.25f, 1f, -.2f));
            var centre = new UHPAGroundHit
            {
                Valid = 1, Point = new float3(.12f, .2f, -.3f) * leg, Normal = normal
            };
            UHPAGroundHit Surface(float x, float z, float rise = 0f)
            {
                var offset = new float3(x, -(normal.x * x + normal.z * z) / normal.y + rise, z);
                return new UHPAGroundHit { Valid = 1, Point = centre.Point + offset, Normal = normal };
            }
            float lift = .008f * leg;
            var heel = Surface(0f, -.15f * leg);
            var toe = Surface(0f, .15f * leg, lift);
            var inner = Surface(-.05f * leg, 0f);
            var outer = Surface(.05f * leg, 0f);
            var fitted = TerrainFoothold.FitPlane(centre, heel, toe, inner, outer, leg, settings);
            Assert.That(fitted.Point.x, Is.EqualTo(centre.Point.x));
            Assert.That(fitted.Point.z, Is.EqualTo(centre.Point.z));
            Assert.That(fitted.Point.y, Is.EqualTo(centre.Point.y + lift).Within(1e-6f));
            Assert.That(fitted.Normal, Is.EqualTo(normal));
            Assert.That(math.abs(math.dot(toe.Point - fitted.Point, normal)), Is.LessThan(1e-6f));
            Assert.That(TerrainFoothold.Accept(fitted, heel, toe, inner, outer, leg, settings), Is.True,
                "The lifted plane should bridge this shallow concavity without shifting toward an unqueried edge.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void KnownFlightReleasesACommittedRoughFootprint(bool rejected)
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            state.FreshProbes = 1;
            state.StairEdgeValid = 1; state.StairTread = .5f * body.MinimumLegReach;
            state.StairRise = .2f * body.MinimumLegReach;
            var foot = state.LeftFoot;
            foot.MeasuredLanding = foot.TargetFrozen = 1;
            foot.TerrainRejected = foot.LandingUnsupported = (byte)(rejected ? 1 : 0);
            state.LeftFoot = foot;
            var method = typeof(GaitCycle).GetMethod("ApplyMeasuredFoothold", BindingFlags.Static | BindingFlags.NonPublic);
            object[] args = { foot, true, state, body, settings, input };
            method.Invoke(null, args);
            foot = (UHPAFootGaitState)args[0];
            Assert.That(foot.MeasuredLanding, Is.Zero, "Stair sole correction must regain authority over a previously committed rough-ground target.");
            Assert.That(foot.TerrainRejected, Is.Zero);
            Assert.That(foot.RecoveringSupport, Is.EqualTo(1));
            Assert.That(foot.LandingUnsupported, Is.Zero);
        }

        [Test]
        public void StairHandoffRefreshesHeightAndMovesOffARaisedToeBeforeRecovery()
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            state.FreshProbes = state.StairEdgeValid = 1;
            state.StairTread = .5f * body.MinimumLegReach;
            state.StairRise = .2f * body.MinimumLegReach;
            var foot = state.LeftFoot;
            foot.TerrainRejected = foot.LandingUnsupported = 1;
            input.LeftGroundHit = FlatHit(foot.LandingTarget);
            input.LeftGroundHit.Point.y = .2f * body.MinimumLegReach;
            input.LeftToeHit = input.LeftGroundHit;
            input.LeftToeHit.Point += new float3(0, .2f * body.MinimumLegReach, .15f * body.MinimumLegReach);
            state.LeftFoot = foot;
            var method = typeof(GaitCycle).GetMethod("ApplyMeasuredFoothold", BindingFlags.Static | BindingFlags.NonPublic);
            object[] args = { foot, true, state, body, settings, input };
            method.Invoke(null, args);
            foot = (UHPAFootGaitState)args[0];
            Assert.That(foot.LandingTarget.y, Is.EqualTo(input.LeftGroundHit.Point.y).Within(1e-6f));
            Assert.That(foot.LandingShift, Is.LessThan(0f), "Refresh of the centre must not authorize a toe inside the next tread.");
            Assert.That(foot.Planted, Is.Zero);
            Assert.That(foot.RecoveringSupport, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RejectedLateSwingDoesNotDriftPastItsQueriedFootprint(bool searchComplete)
        {
            MovingBeforeLeftTouchdown(1f / 30f, out var state, out var input);
            float3 sampled = state.LeftFoot.LandingTarget;
            input.LeftFoothold = new UHPATerrainFoothold { HasSample = 1, SampleTarget = sampled, Blocked = (byte)(searchComplete ? 1 : 0) };
            Advance(ref state, ref input);
            Assert.That(state.LeftFoot.TerrainRejected, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero, "Pending alternate search cannot authorize an unsupported plant.");
            float2 chord = sampled.xz - state.LeftFoot.LiftoffPoint.xz;
            Assert.That(math.dot(state.LeftFoot.ContactPosition.xz - sampled.xz, chord), Is.LessThanOrEqualTo(1e-6f),
                "Plans may advance, but the rejected rendered toe cannot enter unmeasured terrain.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RecoveryRejectsMissingOrDeepSupportBeforeChangingTheLanding(bool deepDrop)
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            state.FreshProbes = 1;
            var foot = state.LeftFoot;
            foot.RecoveringSupport = 1;
            foot.SwingProgress = .8f;
            foot.TargetFrozen = 1;
            foot.ContactPosition.y = .1f * body.MinimumLegReach;
            float3 landing = foot.LandingTarget;
            float3 contact = foot.ContactPosition;
            input.LeftGroundHit = deepDrop ? FlatHit(landing) : default;
            if (deepDrop) input.LeftGroundHit.Point.y = -(settings.StepOverFraction + .2f) * body.MinimumLegReach;
            var refined = Refine(foot, state, input);
            Assert.That(refined.TerrainRejected, Is.EqualTo(1));
            Assert.That(refined.LandingUnsupported, Is.EqualTo(1));
            Assert.That(refined.TargetFrozen, Is.Zero);
            Assert.That(refined.LandingTarget, Is.EqualTo(landing), "Missing/deep support cannot replace the known landing plane.");
            Assert.That(refined.ContactPosition, Is.EqualTo(contact));
            Assert.That(refined.Planted, Is.Zero);
        }

        [Test]
        public void RecoveryCannotClearAMeasuredFootprintRejectionUsingOnlyItsCentre()
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            state.FreshProbes = 1;
            var foot = state.LeftFoot;
            foot.RecoveringSupport = 1;
            foot.TerrainRejected = foot.LandingUnsupported = 1;
            foot.SwingProgress = .8f;
            input.LeftGroundHit = FlatHit(foot.LandingTarget);
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 0, Blocked = 1,
                SampleTarget = foot.LandingTarget,
                ClearanceHeight = .2f * body.MinimumLegReach
            };
            var refined = Refine(foot, state, input);
            Assert.That(refined.TerrainRejected, Is.EqualTo(1));
            Assert.That(refined.LandingUnsupported, Is.EqualTo(1));
            Assert.That(refined.SwingProgress, Is.EqualTo(foot.SwingProgress));
            Assert.That(refined.LandingTarget, Is.EqualTo(foot.LandingTarget));
            Assert.That(refined.Planted, Is.Zero);
        }

        [Test]
        public void RevalidatedLegacyRecoveryStartsANewTransferFromTheHeldPose()
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            state.FreshProbes = 1;
            var foot = state.LeftFoot;
            foot.RecoveringSupport = 1;
            foot.TerrainRejected = foot.LandingUnsupported = 1;
            foot.SwingProgress = 1f;
            foot.ContactPosition = foot.LandingTarget + new float3(0, .3f * body.MinimumLegReach, 0);
            float3 held = foot.ContactPosition;
            input.LeftGroundHit = FlatHit(foot.LandingTarget);
            var refined = Refine(foot, state, input);
            Assert.That(refined.TerrainRejected, Is.Zero);
            Assert.That(refined.LandingUnsupported, Is.Zero);
            Assert.That(refined.RecoveringSupport, Is.EqualTo(1));
            Assert.That(refined.SwingProgress, Is.Zero, "A completed rejected transfer cannot plant immediately when support returns.");
            Assert.That(refined.LiftoffPoint, Is.EqualTo(held));
            Assert.That(refined.ContactPosition, Is.EqualTo(held));
            Assert.That(refined.LandingTarget.y, Is.EqualTo(input.LeftGroundHit.Point.y));
            Assert.That(refined.Planted, Is.Zero);
            Assert.That(refined.SwingSeconds, Is.GreaterThan(0f));
        }

        [TestCase(30)]
        [TestCase(120)]
        public void RecoveryProgressWaitsWhileItsSupportIsRejected(int hz)
        {
            MovingBeforeLeftTouchdown(1f / hz, out var state, out var input);
            state.LeftFoot.RecoveringSupport = 1;
            state.LeftFoot.TerrainRejected = state.LeftFoot.LandingUnsupported = 1;
            state.LeftFoot.SwingProgress = .8f;
            input.LeftGroundHit = default;
            int steps = state.LeftFoot.StepCount;
            Advance(ref state, ref input);
            Assert.That(state.LeftFoot.SwingProgress, Is.EqualTo(.8f));
            Assert.That(state.LeftFoot.TerrainRejected, Is.EqualTo(1));
            Assert.That(state.LeftFoot.LandingUnsupported, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.LeftFoot.StepCount, Is.EqualTo(steps));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void MeasuredTerrainSmoothsAReleasedRunningReachCeilingAndFadesOut(int hz)
        {
            MovingBeforeLeftTouchdown(1f / hz, out var initial, out var input);
            initial.Mode = UHPAGaitMode.Run;
            initial.DutyFactor = settings.RunDutyFast;
            initial.Frequency = 2f;
            initial.Stride = 2f * body.MinimumLegReach;
            initial.Phase = .1f;
            initial.LeftFoot.Planted = 1;
            initial.LeftFoot.ContactPosition.z -= .7f * body.MinimumLegReach;
            initial.LeftFoot.LiftoffPoint = initial.LeftFoot.LandingTarget = initial.LeftFoot.ContactPosition;
            initial.RightFoot.Planted = 0;
            initial.RightFoot.LandingTarget = initial.RightFoot.LiftoffPoint;
            initial = BodyStep(initial, input);
            initial.PelvisVelocity = float3.zero;
            float constrained = initial.PelvisOffsetInRoot.y;

            // Isolate the ceiling release from phase/root movement: the last support takes off.
            initial.LeftFoot.Planted = 0;
            var flat = BodyStep(initial, input);
            float released = flat.PelvisOffsetInRoot.y;
            Assert.That(released - constrained, Is.GreaterThan(.02f * body.MinimumLegReach),
                "The fixture must contain a meaningful planted-leg reach ceiling.");
            Assert.That(flat.TerrainPelvisBlend, Is.Zero,
                "Ordinary running retains the original analytic spring-mass path.");

            var rough = initial;
            rough.RightFoot.MeasuredLanding = 1;
            rough = BodyStep(rough, input);
            Assert.That(rough.TerrainPelvisBlend, Is.EqualTo(1f));
            Assert.That(rough.PelvisOffsetInRoot.y, Is.GreaterThanOrEqualTo(constrained - 1e-6f));
            Assert.That(rough.PelvisOffsetInRoot.y - constrained,
                Is.LessThan(.5f * (released - constrained)),
                "A terrain reach ceiling cannot release as an instantaneous full pelvis rise.");
            Assert.That(math.all(math.isfinite(rough.PelvisVelocity)), Is.True);

            // The last measured flag can clear at liftoff; smoothing must survive that boundary.
            float previous = rough.PelvisOffsetInRoot.y;
            rough.RightFoot.MeasuredLanding = 0;
            rough = BodyStep(rough, input);
            float expectedFade = math.exp(-math.LN2 * input.DeltaTime / settings.PelvisSmoothingHalfLife);
            Assert.That(rough.TerrainPelvisBlend, Is.EqualTo(expectedFade).Within(1e-6f));
            Assert.That(rough.TerrainPelvisBlend, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(rough.PelvisOffsetInRoot.y, Is.GreaterThanOrEqualTo(previous - 1e-6f));
            Assert.That(rough.PelvisOffsetInRoot.y, Is.LessThan(released),
                "Removing terrain evidence cannot bypass the still-active release spring.");
        }

        [Test]
        public void MeasuredRunningTouchdownAnticipatesTheActualPlantedReachBound()
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            // Isolate anticipation from the pelvis spring: only the actual touchdown bound may differ.
            settings.PelvisSmoothingHalfLife = 0f;
            state.Mode = UHPAGaitMode.Run;
            state.DutyFactor = settings.RunDutyFast;
            state.Frequency = 2f;
            state.Stride = 2f * body.MinimumLegReach;
            state.Phase = .1f;
            state.LeftFoot.Planted = state.RightFoot.Planted = 0;
            state.LeftFoot.SwingProgress = 0f;
            state.LeftFoot.LandingTarget = state.LeftFoot.LiftoffPoint;
            state.RightFoot.SwingProgress = 1f;
            state.RightFoot.LandingTarget = state.RightFoot.LiftoffPoint + new float3(0, 0, .7f * body.MinimumLegReach);
            state.RightFoot.LandingNormal = new float3(0, 1, 0);
            state.RightFoot.LandingRotation = state.RightFoot.ContactRotation;
            var flat = BodyStep(state, input);
            state.RightFoot.MeasuredLanding = 1;
            var anticipated = BodyStep(state, input);
            Assert.That(flat.TerrainPelvisBlend, Is.Zero);
            Assert.That(anticipated.PelvisOffsetInRoot.y,
                Is.LessThan(flat.PelvisOffsetInRoot.y - .01f * body.MinimumLegReach),
                "Measured rough running must prepare for the actual landing, beyond the ordinary analytic run baseline.");

            var planted = anticipated;
            planted.RightFoot.Planted = 1;
            planted.RightFoot.ContactPosition = planted.RightFoot.LandingTarget;
            planted.RightFoot.Normal = planted.RightFoot.LandingNormal;
            planted.RightFoot.ContactRotation = planted.RightFoot.LandingRotation;
            planted.RightFoot.Pivot = UHPAFootPivot.Heel;
            planted.RightFoot.RollRadians = math.radians(settings.RunHeelDegrees);
            planted = BodyStep(planted, input);
            Assert.That(planted.PelvisOffsetInRoot.y,
                Is.EqualTo(anticipated.PelvisOffsetInRoot.y).Within(1e-5f),
                "At completed swing, the anticipated ceiling must already equal the planted-foot reach ceiling.");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RaisedSoleDefersToStairsOnlyWithCompleteWalkableSupport(int invalidSupport)
        {
            MovingBeforeLeftTouchdown(1f / 60f, out var state, out var input);
            var foot = state.LeftFoot;
            foot.LiftoffPoint.y = .002f * body.MinimumLegReach;
            input.LeftGroundHit = input.LeftHeelHit = input.LeftToeHit = input.LeftInnerHit
                = input.LeftOuterHit = FlatHit(foot.LandingTarget);
            input.LeftToeHit.Point.y = .25f * body.MinimumLegReach;
            if (invalidSupport == 1) input.LeftOuterHit.Valid = 0;
            if (invalidSupport == 2) input.LeftOuterHit.Point.y = foot.LiftoffPoint.y
                - (settings.StepOverFraction + .01f) * body.MinimumLegReach;
            if (invalidSupport == 3) input.LeftOuterHit.Normal = new float3(1, 0, 0);
            Assert.That(GaitCycle.IsBeyondRoughSoleRise(foot, true, body, settings, input),
                Is.EqualTo(invalidSupport == 0));
            input.LeftToeHit.Point.y = foot.LiftoffPoint.y + .19f * body.MinimumLegReach;
            Assert.That(GaitCycle.IsBeyondRoughSoleRise(foot, true, body, settings, input), Is.False,
                "Ordinary rocks remain owned by the measured-footprint planner.");
        }

        [Test]
        public void PredictedFirstRiserDoesNotTurnItsApproachFloorIntoALanding()
        {
            MovingBeforeLeftTouchdown(1f / 240f, out var state, out _);
            float leg = body.MinimumLegReach;
            state.StairTread = .5f * leg;
            state.StairTreadMin = .45f * leg;
            state.StairTreadMax = .55f * leg;
            state.StairRise = .2f * leg;
            state.StairEdgeValid = state.StairLastRiserValid = 1;
            state.StairFlightEntered = 0;
            var foot = state.LeftFoot;
            state.StairFlightStartHeight = foot.LiftoffPoint.y;
            foot.LandingTarget = foot.LiftoffPoint + new float3(0, 0, 2f * leg);
            state.LeftFoot = foot;
            state.RightFoot.Planted = 1;
            state.RightFoot.ContactPosition.y = foot.LiftoffPoint.y;
            var flat = new UHPASwingProfile { Valid = 1,
                HeightsA = new float4(foot.LiftoffPoint.y), HeightsB = new float4(foot.LiftoffPoint.y) };
            var detected = Detect(state, flat, foot);
            Assert.That(detected.StairTread, Is.EqualTo(state.StairTread));
            Assert.That(detected.StairEdgeValid, Is.EqualTo(1));
            Assert.That(detected.StairFlightEntered, Is.Zero);
            // A genuinely planted height change proves entry even without a new riser observation.
            state.RightFoot.ContactPosition.y += state.StairRise;
            detected = Detect(state, flat, foot);
            Assert.That(detected.StairFlightEntered, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void GroundedPlaneProofToleratesLogicalLiftoffClearanceButRequiresFreshPhysicalSupport(int invalidSupport)
        {
            ContinuousDescendingSlope(out _, out var foot, out var input);
            input.HasGroundedSample = input.Grounded = 1;
            float3 physicalStart = foot.LiftoffPoint;
            float3 normal = math.normalize(new float3(-math.tan(math.radians(20f)), 1, 0));
            UHPAGroundHit CrossPlane(UHPAGroundHit hit)
            {
                hit.Point.y = physicalStart.y - normal.x * (hit.Point.x - physicalStart.x) / normal.y;
                hit.Normal = normal;
                return hit;
            }
            input.LeftGroundHit = CrossPlane(input.LeftGroundHit);
            input.LeftHeelHit = CrossPlane(input.LeftHeelHit);
            input.LeftToeHit = CrossPlane(input.LeftToeHit);
            input.LeftInnerHit = CrossPlane(input.LeftInnerHit);
            input.LeftOuterHit = CrossPlane(input.LeftOuterHit);
            input.GroundNormal = foot.LiftoffNormal = normal;
            input.LeftSwingProfile.HeightsA = input.LeftSwingProfile.HeightsB = new float4(physicalStart.y);
            foot.LandingTarget = input.LeftSwingProfile.SampleEnd = input.LeftGroundHit.Point;
            foot.LiftoffPoint.y += .045f * body.MinimumLegReach;
            // The sampled chord has the same current XZ; its start Y may be the logical target.
            input.LeftSwingProfile.SampleStart = foot.LiftoffPoint;
            if (invalidSupport == 1) input.Grounded = 0;
            if (invalidSupport == 2) input.LeftOuterHit.Valid = 0;
            if (invalidSupport == 3) input.LeftSwingProfile.HeightsA.x += .05f * body.MinimumLegReach;
            if (invalidSupport == 4) input.LeftSwingProfile.SampleEnd.x += .02f * body.MinimumLegReach;
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, input),
                Is.EqualTo(invalidSupport == 0));
        }

        [Test]
        public void AContinuousThirtyDegreeSlopeMayDescendMoreThanTheStepOverHeight()
        {
            ContinuousDescendingSlope(out _, out var foot, out var input);
            Assert.That(foot.LiftoffPoint.y - input.LeftGroundHit.Point.y,
                Is.GreaterThan(settings.StepOverFraction * body.MinimumLegReach));
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, input), Is.True);
            var withoutCurrentProfile = input;
            withoutCurrentProfile.LeftSwingProfile = default;
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, withoutCurrentProfile), Is.False,
                "The first queried swing needs the current completed profile, not an absent prior-frame profile.");
        }

        [Test]
        public void ContinuousSlopeProofDoesNotAuthorizeAFlatDisconnectedGap()
        {
            ContinuousDescendingSlope(out _, out var foot, out var input);
            foot.LiftoffNormal = new float3(0, 1, 0);
            input.LeftGroundHit.Normal = new float3(0, 1, 0);
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, input), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AContinuousCentrelineCannotHideALateralRockOrDifferentSupportNormal(bool changeNormalOnly)
        {
            ContinuousDescendingSlope(out _, out var foot, out var input);
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, input), Is.True);
            if (changeNormalOnly) input.LeftOuterHit.Normal = new float3(0, 1, 0);
            else input.LeftOuterHit.Point.y += .05f * body.MinimumLegReach;
            Assert.That(GaitCycle.IsContinuousSlopeSupport(foot, true, body, input), Is.False,
                "All four sole samples must belong to the proven support planes before bypassing foothold selection.");
        }

        [Test]
        public void ProvenContinuousSlopeReleasesAnEarlierRoughGroundLatch()
        {
            ContinuousDescendingSlope(out var state, out var foot, out var input);
            state.FreshProbes = 1;
            foot.TerrainRejected = foot.LandingUnsupported = 1;
            foot.SwingProgress = .1f;
            state.LeftFoot = foot;
            var method = typeof(GaitCycle).GetMethod("ApplyMeasuredFoothold", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            object[] args = { foot, true, state, body, settings, input };
            method.Invoke(null, args);
            var released = (UHPAFootGaitState)args[0];
            Assert.That(released.TerrainRejected, Is.Zero);
            Assert.That(released.MeasuredLanding, Is.Zero);
            Assert.That(released.LandingUnsupported, Is.Zero);
            Assert.That(released.Planted, Is.Zero);
        }

        private void ContinuousDescendingSlope(out UHPAGaitState state, out UHPAFootGaitState foot, out UHPAGaitInput input)
        {
            MovingBeforeLeftTouchdown(1f / 60f, out state, out input);
            float leg = body.MinimumLegReach;
            float3 normal = math.normalize(new float3(0, 1, -math.tan(math.radians(30f))));
            foot = state.LeftFoot;
            foot.LiftoffPoint = new float3(foot.LiftoffPoint.x, .8f * leg, 0f);
            foot.LiftoffNormal = foot.Normal = foot.LandingNormal = normal;
            foot.ContactPosition = foot.LiftoffPoint;
            float3 start = foot.LiftoffPoint;
            UHPAGroundHit Surface(float x, float z)
            {
                float y = start.y - math.dot(normal.xz, new float2(x - start.x, z - start.z)) / normal.y;
                return new UHPAGroundHit { Point = new float3(x, y, z), Normal = normal, Valid = 1 };
            }
            var end = Surface(start.x, -1.2f * leg);
            foot.LandingTarget = end.Point;
            input.LeftGroundHit = end;
            input.LeftHeelHit = Surface(end.Point.x, end.Point.z + .12f * leg);
            input.LeftToeHit = Surface(end.Point.x, end.Point.z - .12f * leg);
            input.LeftInnerHit = Surface(end.Point.x + .05f * leg, end.Point.z);
            input.LeftOuterHit = Surface(end.Point.x - .05f * leg, end.Point.z);
            var profile = new UHPASwingProfile
            {
                Valid = 1, HasSampleChord = 1,
                SampleStart = start, SampleEnd = end.Point
            };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float h = math.lerp(start.y, end.Point.y, UHPASwingProfile.Parameter(k));
                if (k < 4) profile.HeightsA[k] = h; else profile.HeightsB[k - 4] = h;
            }
            input.LeftSwingProfile = profile;
            input.GroundNormal = normal;
            input.GroundPoint = start;
            input.LeftFoothold = default;
            state.SmoothedVelocity.z = -math.abs(state.SmoothedVelocity.z);
            state.PreviousSmoothedVelocity = state.SmoothedVelocity;
            state.LeftFoot = foot;
        }

        private UHPAGaitState BodyStep(in UHPAGaitState state, in UHPAGaitInput input)
        {
            var method = typeof(GaitCycle).GetMethod("UpdateBody", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            object[] args = { state, body, settings, input };
            method.Invoke(null, args);
            return (UHPAGaitState)args[0];
        }

        private UHPAFootGaitState Refine(UHPAFootGaitState foot, in UHPAGaitState state, in UHPAGaitInput input)
        {
            var method = typeof(GaitCycle).GetMethod("RefineRecoveryLanding", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            object[] args = { foot, true, state, body, settings, input };
            method.Invoke(null, args);
            return (UHPAFootGaitState)args[0];
        }

        private UHPAGaitState Detect(in UHPAGaitState source, UHPASwingProfile profile, UHPAFootGaitState foot, float dt = 1f / 240f)
        {
            // Isolate the classification consumer: later retarget and pelvis constraints must not mask
            // a corrupted edge grid by changing the synthetic chord during the same frame.
            var method = typeof(GaitCycle).GetMethod("DetectStairs", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var state = source; // local copy: the helper must not mutate the caller's state
            state.FreshProbes = 1;
            var hit = new UHPAGroundHit { Point = foot.LandingTarget, Normal = new float3(0, 1, 0), Valid = 1 };
            object[] args = { state, profile, hit, foot, settings, body, dt };
            method.Invoke(null, args);
            return (UHPAGaitState)args[0];
        }
    }
}
