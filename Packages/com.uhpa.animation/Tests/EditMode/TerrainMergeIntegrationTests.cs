using System;
using System.Reflection;
using Unity.Collections;
using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class TerrainMergeIntegrationTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPAGaitSettings settings;

        [SetUp] public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            settings = UHPAGaitSettings.Default;
        }

        [TearDown] public void TearDown() { baked?.Dispose(); rig?.Dispose(); }

        [Test]
        public void PhysicalObstacleBlockKeepsItsReasonPointAndActionOverMissingSupport()
        {
            var obstacle = new UHPATerrainFeedback
            {
                Blocked = 1, Reason = UHPATerrainBlockedReason.ObstacleTooHigh,
                Point = new float3(1, 2, 3), Normal = new float3(0, 0, -1),
                SuggestedAction = UHPATerrainAction.Mantle
            };
            var input = new UHPAGaitInput { LeftFoothold = new UHPATerrainFoothold
                { HasSample = 1, Blocked = 1, SampleTarget = new float3(4, 5, 6) } };
            Assert.That(TerrainFoothold.Feedback(obstacle, input), Is.EqualTo(obstacle));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void UnsupportedFootReportsItsQueriedTargetWithoutSuggestingTraversal(bool left)
        {
            var sample = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 1, Blocked = 1,
                SampleTarget = new float3(1, 0, 2), Point = new float3(3, 0, 4),
                Normal = new float3(0, 1, 0)
            };
            var input = new UHPAGaitInput();
            if (left) input.LeftFoothold = sample; else input.RightFoothold = sample;
            var result = TerrainFoothold.Feedback(new UHPATerrainFeedback
                { SuggestedAction = UHPATerrainAction.StepOver }, input);
            Assert.That(result.Blocked, Is.EqualTo(1));
            Assert.That(result.Reason, Is.EqualTo(UHPATerrainBlockedReason.NoSupport));
            Assert.That(result.Point, Is.EqualTo(sample.SampleTarget),
                "The stopping bank point must not replace the unsupported requested footprint.");
            Assert.That(result.Normal, Is.EqualTo(sample.Normal));
            Assert.That(result.SuggestedAction, Is.EqualTo(UHPATerrainAction.None));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void PendingOrSupportedFootprintPreservesStepOverAdvice(int supported)
        {
            var obstacle = new UHPATerrainFeedback
            {
                SuggestedAction = UHPATerrainAction.StepOver,
                Point = new float3(0, 0, 1), Normal = new float3(0, 0, -1)
            };
            var input = new UHPAGaitInput { LeftFoothold = new UHPATerrainFoothold
                { HasSample = 1, Supported = (byte)supported } };
            Assert.That(TerrainFoothold.Feedback(obstacle, input), Is.EqualTo(obstacle));
        }

        [Test]
        public void GaitStateExposesOnlyTheUnifiedFeedbackContract()
        {
            Assert.That(typeof(UHPAGaitState).GetField("TerrainFeedback")?.FieldType,
                Is.EqualTo(typeof(UHPATerrainFeedback)));
            Assert.That(typeof(UHPAGaitState).GetField("TerrainBlocked"), Is.Null);
            Assert.That(typeof(UHPAGaitState).GetField("TerrainBlockedReason"), Is.Null);
            Assert.That(Array.FindAll(typeof(UHPAGaitState).Assembly.GetTypes(),
                type => type.Name == nameof(UHPATerrainBlockedReason)).Length, Is.EqualTo(1));
        }

        [Test]
        public void MeasuredHalfLegDescentUsesTheExistingWorldHeightRoundoffBudget()
        {
            const float leg = .904920936f, upper = 3.61968374f, lower = 3.167223f;
            Assert.That(upper - lower, Is.GreaterThan(settings.StepOverFraction * leg),
                "The recorded mannequin case must reproduce the old strict-comparison rejection.");
            Assert.That(TerrainFoothold.WithinStepHeight(upper, lower, leg, settings), Is.True);
            Assert.That(TerrainFoothold.WithinStepHeight(lower, upper, leg, settings), Is.True,
                "The same physical riser must have the same boundary policy on descent.");
        }

        [TestCase(.4f)]
        [TestCase(1f)]
        [TestCase(2f)]
        public void InclusiveRiserBoundarySurvivesRigScaleAndWorldHeightTranslation(float scale)
        {
            float leg = .904920936f * scale;
            float upper = 3.61968374f * scale + 7f * scale;
            float lower = 3.167223f * scale + 7f * scale;
            Assert.That(TerrainFoothold.WithinStepHeight(upper, lower, leg, settings), Is.True);
            Assert.That(TerrainFoothold.WithinStepHeight(lower, upper, leg, settings), Is.True);
            float actuallyTooHigh = lower + .5001f * leg;
            Assert.That(TerrainFoothold.WithinStepHeight(actuallyTooHigh, lower, leg, settings), Is.False,
                "Arithmetic tolerance must not become extra physical step clearance.");
            Assert.That(TerrainFoothold.WithinStepHeight(lower, actuallyTooHigh, leg, settings), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RecordedHalfLegRiserRetainsStairOwnershipBetweenFlatPlateaus(bool descending)
        {
            const float leg = .904920936f, upper = 3.61968374f, lower = 3.167223f;
            float start = descending ? upper : lower;
            float end = descending ? lower : upper;
            var profile = new UHPASwingProfile
            {
                Valid = 1, HeightsA = new float4(start, start, end, end), HeightsB = new float4(end)
            };
            Assert.That(math.abs(end - start), Is.GreaterThan(settings.StepOverFraction * leg));
            Assert.That(TerrainFoothold.MixedHeights(profile, start, end, .005f * leg), Is.False);
            Assert.That(TerrainFoothold.IsStairProfile(profile, start, end, leg, settings), Is.True,
                "A nominal half-leg riser with measured flat plateaus must keep the established stair planner.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepeatedRaisedOrMissingFarSupportDoesNotBecomeAnIsolatedObstacle(bool gap)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 8; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _), Is.True);
            var next = samples[6];
            if (gap) next.Valid = 0; else next.Point.y = .1f;
            samples[6] = next;
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _), Is.False,
                "A far-side plane cannot be inferred through another raised patch or missing support.");
        }

        [Test]
        public void IsolatedSpanRequiresMeasuredLandingRunBeforeItCanBeCached()
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 8; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, .5f), Is.False);
            for (int i = 8; i < 12; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, 0, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, .5f), Is.True);
        }

        [Test]
        public void TwoLandingOnlySamplesProveTheSoleRunWithoutMovingTheOriginalEdges()
        {
            const float spacing = .1f, requiredRun = .4f;
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < UHPAObstaclePerception.Samples; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 14 ? .2f : 0f, (i + 1) * spacing), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), spacing,
                float3.zero, new float3(0, 1, 0), .005f, out var foundation), Is.True);
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), spacing,
                float3.zero, new float3(0, 1, 0), .005f, out _, requiredRun), Is.False);
            float horizon = UHPAObstaclePerception.Samples * spacing;
            samples.Add(new UHPAGroundHit { Valid = 1, Point = new float3(0, 0, horizon + requiredRun * .5f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), spacing,
                float3.zero, new float3(0, 1, 0), .005f, out _, requiredRun), Is.False,
                "The first tail sample alone does not prove the complete landing run.");
            samples.Add(new UHPAGroundHit { Valid = 1, Point = new float3(0, 0, horizon + requiredRun + spacing), Normal = new float3(0, 1, 0) });
            Assert.That(samples.Length, Is.EqualTo(18), "The real ground-hit layout must fit all eighteen samples in FixedList512Bytes.");
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), spacing,
                float3.zero, new float3(0, 1, 0), .005f, out var extended, requiredRun), Is.True);
            Assert.That(extended, Is.EqualTo(foundation),
                "Landing evidence must preserve the foundation's Near/Far, peak height and edge resolution exactly.");
        }

        [Test]
        public void LandingOnlySamplesCannotCloseAnObstacleThatHasNoReturnInsideTheOriginalScan()
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 18; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 15 ? .2f : 0f, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(samples.Length, Is.EqualTo(18));
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _), Is.False,
                "Tail probes prove landing support; they must never discover or move an obstacle edge.");
        }

        [Test]
        public void ASecondObstacleBeyondTheProvenSoleRunDoesNotInvalidateTheCurrentLanding()
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 16; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out var original, .25f), Is.True);
            var laterObstacle = samples[12]; laterObstacle.Point.y = .3f; samples[12] = laterObstacle;
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out var bounded, .25f), Is.True);
            Assert.That(bounded, Is.EqualTo(original));
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _), Is.False,
                "The legacy zero-length contract still conservatively checks the whole remaining horizon.");
        }

        [TestCase(-6f)]
        [TestCase(6f)]
        public void PitchedReturnSampleCannotProveAFlatWholeSoleLanding(float degrees)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 16; i++) samples.Add(new UHPAGroundHit
            {
                Valid = 1, Point = new float3(0, i == 2 ? .04f : 0f, (i + 1) * .1f),
                Normal = i == 3 ? math.normalize(new float3(0, 1, math.tan(math.radians(degrees)))) : new float3(0, 1, 0)
            });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, .3f, .05f, .002f), Is.True,
                "Height and width alone cannot prove support across a pitched return sample.");
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, .3f, .05f, .002f, .15f), Is.False,
                "The measured longitudinal extent must fit the reserved support plane.");
        }

        [TestCase(0f)]
        [TestCase(.25f)]
        [TestCase(-.25f)]
        public void ObstacleHeightBoundsTheTiltedTopAcrossMeasuredSoleWidth(float lateralSlope)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 8; i++) samples.Add(new UHPAGroundHit
            {
                Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f),
                Normal = i == 2 ? math.normalize(new float3(-lateralSlope, 1, 0)) : new float3(0, 1, 0)
            });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out var centre), Is.True);
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out var wide, soleHalfWidth: .1f), Is.True);
            Assert.That(centre.Height, Is.EqualTo(.2f).Within(1e-6f));
            Assert.That(wide.Height, Is.EqualTo(centre.Height + .1f * math.abs(lateralSlope)).Within(1e-6f));
            Assert.That(wide.Near, Is.EqualTo(centre.Near));
            Assert.That(wide.Far, Is.EqualTo(centre.Far));
        }

        [TestCase(0f)]
        [TestCase(.25f)]
        [TestCase(-.25f)]
        public void EdgeRefinementRetainsTheLateralTopHeightBound(float lateralSlope)
        {
            var initial = new UHPAObstacleSpan { Valid = 1, Near = new float3(0, 0, .2f),
                Far = new float3(0, 0, .6f), Height = .2f, EdgeResolution = .1f, Normal = new float3(0, 0, -1) };
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 16; i++)
            {
                int local = i % 8;
                bool raised = i < 8 ? local >= 4 : local < 4;
                samples.Add(new UHPAGroundHit
                {
                    Valid = 1, Point = new float3(0, raised ? .2f : 0f,
                        (i < 8 ? .2f : .5f) + .1f * local / 7f),
                    Normal = raised ? math.normalize(new float3(-lateralSlope, 1, 0)) : new float3(0, 1, 0)
                });
            }
            var centre = UHPAObstaclePerception.RefineSpan(samples, initial, float3.zero, new float3(0, 1, 0), .005f);
            var wide = UHPAObstaclePerception.RefineSpan(samples, initial, float3.zero, new float3(0, 1, 0), .005f, .1f);
            Assert.That(wide.EdgeResolution, Is.LessThan(initial.EdgeResolution), "This must exercise a successful refinement.");
            Assert.That(centre.Height, Is.EqualTo(.2f).Within(1e-6f));
            Assert.That(wide.Height, Is.EqualTo(centre.Height + .1f * math.abs(lateralSlope)).Within(1e-6f));
            Assert.That(wide.Near, Is.EqualTo(centre.Near));
            Assert.That(wide.Far, Is.EqualTo(centre.Far));
        }

        [TestCase(0f, .1f, true)]
        [TestCase(.25f, .1f, false)]
        [TestCase(-.25f, .1f, false)]
        [TestCase(.25f, .004f, true)]
        public void ConstantHeightSpanRequiresLateralVariationWithinTheSoleBudget(float slope, float halfWidth, bool accepted)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 8; i++) samples.Add(new UHPAGroundHit
            {
                Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f),
                Normal = i == 2 ? math.normalize(new float3(-slope, 1, 0)) : new float3(0, 1, 0)
            });
            bool found = UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out var span,
                soleHalfWidth: halfWidth, maximumSurfaceDeviation: .002f);
            Assert.That(found, Is.EqualTo(accepted),
                "A constant-height obstacle model must not absorb a top whose lateral variation exceeds its clearance budget.");
            if (found) Assert.That(span.Height, Is.EqualTo(.2f + math.abs(slope) * halfWidth).Within(1e-6f));
        }

        [Test]
        public void FarFloorMustMeetTheSoleBudgetEvenWhenDetectionToleranceIsLooser()
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            for (int i = 0; i < 8; i++) samples.Add(new UHPAGroundHit
                { Valid = 1, Point = new float3(0, i == 2 ? .2f : 0f, (i + 1) * .1f), Normal = new float3(0, 1, 0) });
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, maximumSurfaceDeviation: .002f), Is.True);
            var floor = samples[6]; floor.Point.y = .004f; samples[6] = floor;
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _), Is.True,
                "The old detection tolerance alone admits this deliberately shallow floor variation.");
            Assert.That(UHPAObstaclePerception.TryFindSpan(samples, float3.zero, new float3(0, 0, 1), .1f,
                float3.zero, new float3(0, 1, 0), .005f, out _, maximumSurfaceDeviation: .002f), Is.False,
                "Landing support must meet the existing penetration budget, not merely obstacle detection tolerance.");
        }

        private void MeasuredSwing(out UHPAGaitState state, out UHPAGaitInput input)
        {
            var body = baked.Body;
            input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                DeltaTime = 1f / 60f, HasGroundedSample = 1, Grounded = 1
            };
            state = default;
            GaitCycle.Initialize(ref state, body, settings, input);
            state.FreshProbes = 1;
            state.Stride = .5f * body.MinimumLegReach;
            state.DutyFactor = settings.WalkDutySlow;
            state.Mode = UHPAGaitMode.Walk;
            state.LeftFoot.Planted = 0;
            state.LeftFoot.SwingProgress = .5f;
            input.LeftFoothold = new UHPATerrainFoothold
            {
                HasSample = 1, Supported = 1, Adjusted = 1,
                SampleTarget = state.LeftFoot.LandingTarget,
                Point = state.LeftFoot.LandingTarget + new float3(0, .005f, .02f) * body.MinimumLegReach,
                Normal = new float3(0, 1, 0)
            };
            Assert.That(GaitCycle.CanReachFoothold(input.LeftFoothold.Point, input.LeftFoothold.Normal,
                true, input.RootPosition, state, body, settings, input), Is.True,
                "The fixture's measured candidate must be reachable before applying any wall constraint.");
        }

        private UHPAFootGaitState Apply(in UHPAGaitState state, in UHPAGaitInput input)
        {
            var method = typeof(GaitCycle).GetMethod("ApplyMeasuredFoothold", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            object[] args = { state.LeftFoot, true, state, baked.Body, settings, input };
            method.Invoke(null, args);
            return (UHPAFootGaitState)args[0];
        }

        [Test]
        public void NewObstacleLandingRejectsThePreviousFootprintsMeasurement()
        {
            MeasuredSwing(out var state, out var input);
            state.LeftFoot.Obstacle = new UHPAObstacleSpan { Valid = 1,
                Near = new float3(0, 0, .1f), Far = new float3(0, 0, .2f), Height = .1f };
            input.LeftFoothold.SampleTarget.z -= .1f * baked.Body.MinimumLegReach;
            var before = state.LeftFoot;
            var after = Apply(state, input);
            Assert.That(after.LandingTarget, Is.EqualTo(before.LandingTarget));
            Assert.That(after.Obstacle, Is.EqualTo(before.Obstacle));
            Assert.That(after.MeasuredLanding, Is.Zero);
            Assert.That(after.TerrainRejected, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MeasuredCandidateMustClearTheWallWithoutMovingItsFootprint(bool blocked)
        {
            MeasuredSwing(out var state, out var input);
            float3 point = input.LeftFoothold.Point;
            input.Walls = new UHPAWallSample
            {
                Valid = 1, Feet = new UHPAWallPlanes { Front = new UHPAGroundHit
                {
                    Valid = 1, Point = point + new float3(0, 0, blocked ? -.1f : 2f) * baked.Body.MinimumLegReach,
                    Normal = new float3(0, 0, -1)
                } }
            };
            var after = Apply(state, input);
            if (blocked)
            {
                Assert.That(after.TerrainRejected, Is.EqualTo(1));
                Assert.That(after.LandingUnsupported, Is.EqualTo(1));
                Assert.That(after.TargetFrozen, Is.Zero);
                Assert.That(after.MeasuredLanding, Is.Zero);
                Assert.That(after.LandingTarget, Is.EqualTo(state.LeftFoot.LandingTarget),
                    "Wall correction cannot move a measured candidate onto unqueried support.");
            }
            else
            {
                Assert.That(after.TerrainRejected, Is.Zero);
                Assert.That(after.LandingUnsupported, Is.Zero);
                Assert.That(after.MeasuredLanding, Is.EqualTo(1));
                Assert.That(after.TargetFrozen, Is.EqualTo(1));
                Assert.That(after.LandingTarget, Is.EqualTo(point));
            }
        }
    }
}
