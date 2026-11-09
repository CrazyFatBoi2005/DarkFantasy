using NUnit.Framework;
using UHPA.Baked;
using UHPA.Animation;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    /// <summary>Exercises obstacle inputs through the complete gait, independently of showcase geometry.</summary>
    public sealed class ObstacleGaitTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;
        private static readonly float3 Up = new float3(0, 1, 0);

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

        private static UHPAGaitInput Input(float z) => new UHPAGaitInput
        {
            RootPosition = new float3(0, 0, z), RootRotation = quaternion.identity,
            GroundNormal = Up, SupportRotation = quaternion.identity,
            SupportDeltaRotation = quaternion.identity, DeltaTime = 1f / 120f,
            HasGroundedSample = 1, Grounded = 1, HasTerrainProbeSample = 1
        };

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void InvalidObstacleSpanPreservesTheEntireEvaluatedPose(int invalidKind)
        {
            var input = Input(-body.MinimumLegReach);
            var state = new UHPAGaitState();
            GaitCycle.Step(ref state, body, settings, input, out var expected);
            var span = new UHPAObstacleSpan { Valid = 1, Near = float3.zero,
                Far = new float3(0, 0, body.MinimumLegReach), Height = .3f * body.MinimumLegReach,
                Normal = new float3(0, 0, -1) };
            if (invalidKind == 0) span.Near.x = float.NaN;
            else if (invalidKind == 1) span.Far = span.Near;
            else span.Height = -body.MinimumLegReach;
            input.LeftObstacle = span;
            GaitCycle.Step(ref state, body, settings, input, out var actual);
            Assert.That(actual, Is.EqualTo(expected), "Rejected terrain must retain every channel of the last valid pose.");
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(1));
            Assert.That(state.ResetCount, Is.Zero);
        }

        private UHPAObstacleSpan FeedbackSpan(float heightFraction, float widthFraction)
        {
            float L = body.MinimumLegReach;
            return new UHPAObstacleSpan { Valid = 1, Near = new float3(0, 0, .5f * L),
                Far = new float3(0, 0, (.5f + widthFraction) * L), Height = heightFraction * L,
                Normal = new float3(0, 0, -1) };
        }

        [TestCase(false)] [TestCase(true)]
        public void JustAboveStepOverLimitBlocksFromEitherFootSpanWithoutAFaceRay(bool right)
        {
            var input = Input(0f);
            var span = FeedbackSpan(settings.StepOverFraction + .01f, .15f);
            if (right) input.RightObstacle = span; else input.LeftObstacle = span;
            Assert.That(input.TerrainObstacleHit.Valid, Is.Zero);
            var feedback = GaitCycle.ObstacleFeedback(input, body, settings);
            Assert.That(feedback.Blocked, Is.EqualTo(1));
            Assert.That(feedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.ObstacleTooHigh));
            Assert.That(feedback.Point, Is.EqualTo(span.Near));
            Assert.That(feedback.Normal, Is.EqualTo(span.Normal));
        }

        [Test]
        public void LowObstacleWiderThanBothLegsCanSpanReportsInsufficientLandingSpace()
        {
            var input = Input(0f);
            input.LeftObstacle = FeedbackSpan(.15f, 2f);
            var feedback = GaitCycle.ObstacleFeedback(input, body, settings);
            Assert.That(feedback.Blocked, Is.EqualTo(1));
            Assert.That(feedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.InsufficientLandingSpace));
            Assert.That(feedback.Point, Is.EqualTo(input.LeftObstacle.Near));
            Assert.That(feedback.SuggestedAction, Is.EqualTo(UHPATerrainAction.None));
        }

        [Test]
        public void NarrowLowObstacleSuggestsStepOverWithoutBlocking()
        {
            var input = Input(0f);
            input.RightObstacle = FeedbackSpan(.15f, .15f);
            var feedback = GaitCycle.ObstacleFeedback(input, body, settings);
            Assert.That(feedback.Blocked, Is.Zero);
            Assert.That(feedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.None));
            Assert.That(feedback.SuggestedAction, Is.EqualTo(UHPATerrainAction.StepOver));
            Assert.That(feedback.Point, Is.EqualTo(input.RightObstacle.Near));
        }

        [Test]
        public void FeedbackForOneBodyDoesNotContaminateAnotherBodysAdvice()
        {
            var traversable = Input(0f);
            traversable.LeftObstacle = FeedbackSpan(.15f, .15f);
            var expected = GaitCycle.ObstacleFeedback(traversable, body, settings);
            var blocked = Input(0f);
            blocked.RightObstacle = FeedbackSpan(settings.StepOverFraction + .01f, .15f);
            Assert.That(GaitCycle.ObstacleFeedback(blocked, body, settings).Blocked, Is.EqualTo(1));
            Assert.That(GaitCycle.ObstacleFeedback(Input(0f), body, settings), Is.EqualTo(default(UHPATerrainFeedback)));
            Assert.That(GaitCycle.ObstacleFeedback(traversable, body, settings), Is.EqualTo(expected));
            Assert.That(traversable.LeftObstacle.Height, Is.EqualTo(.15f * body.MinimumLegReach));
            Assert.That(traversable.TerrainObstacleHit.Valid, Is.Zero);
        }

        [Test]
        public void SensedHighFaceKeepsStoppingLandingsAndWholeSolesInFrontOfIt()
        {
            float L = body.MinimumLegReach;
            float speed = math.sqrt(.2f * settings.Gravity * L);
            var input = Input(-3f * L);
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            float stop = -.7f * L;
            bool blocked = false, stopped = false;
            int framesAtRest = 0;
            for (int frame = 0; frame < 1800; frame++)
            {
                float previous = input.RootPosition.z;
                input.RootPosition.z = math.min(stop, previous + speed * input.DeltaTime);
                input.ActualVelocity = new float3(0, 0, (input.RootPosition.z - previous) / input.DeltaTime);
                input.GroundPoint = input.RootPosition;
                input.TerrainObstacleHit = input.RootPosition.z >= -settings.ObstacleLookaheadFraction * L
                    ? new UHPAGroundHit { Valid = 1, Point = new float3(0, .7f * L, 0), Normal = new float3(0, 0, -1) }
                    : default;
                FillFeet(ref input, state, 0f, 0f, 0f);
                GaitCycle.Step(ref state, body, settings, input, out var pose);
                blocked |= state.TerrainFeedback.Blocked != 0;
                Assert.That(state.ResetCount, Is.Zero);
                Assert.That(state.NonFiniteInputCount, Is.Zero);
                if (state.TerrainFeedback.Blocked != 0)
                {
                    Assert.That(state.TerrainFeedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.ObstacleTooHigh));
                    Assert.That(state.LeftFoot.LandingTarget.z, Is.LessThan(0f));
                    Assert.That(state.RightFoot.LandingTarget.z, Is.LessThan(0f));
                    AssertSoleBeforeFace(pose.LeftFoot, body.LeftLeg, L);
                    AssertSoleBeforeFace(pose.RightFoot, body.RightLeg, L);
                }
                if (input.RootPosition.z >= stop)
                {
                    stopped = true;
                    if (++framesAtRest >= 360) break;
                }
            }
            Assert.That(blocked && stopped, Is.True, "The host must encounter feedback and finish its stopping step.");
            Assert.That(state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0, Is.True);
            Assert.That(state.LeftFoot.StepCount + state.RightFoot.StepCount, Is.GreaterThan(0));
        }

        [TestCase(0f)] [TestCase(.25f)]
        public void HighFaceStopAndGatherBoundsAirborneAnklesWithoutLowObstacleSpans(float approachExtraSeconds)
        {
            // A valid reduced mobility profile makes the stopping swing exercise the anatomical
            // bound independently of the shape of this simple test rig's ordinary flat gait.
            settings.AnkleDorsiflexionDegrees = 20f;
            float L = body.MinimumLegReach;
            float speed = math.sqrt(.2f * settings.Gravity * L);
            var input = Input(-3f * L);
            int walkFrames = (int)math.ceil((2f + approachExtraSeconds) / input.DeltaTime);
            int brakeFrames = (int)math.ceil(.5f / settings.WalkFrequencyMin / input.DeltaTime);
            float brakeSeconds = brakeFrames * input.DeltaTime;
            float stopZ = input.RootPosition.z + speed * walkFrames * input.DeltaTime + .5f * speed * brakeSeconds;
            float faceZ = stopZ + .7f * L;
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            int blockedSwingSamples = 0, gatheringSwingSamples = 0;
            float maxAnkle = float.NegativeInfinity, minAnkle = float.PositiveInfinity;
            string maxWhere = "", minWhere = "";
            float previousSpeed = speed;
            for (int frame = 0; frame < walkFrames + brakeFrames + 600; frame++)
            {
                float velocity = frame < walkFrames ? speed
                    : speed * math.saturate(1f - (frame - walkFrames + 1f) / brakeFrames);
                float delta = frame < walkFrames ? velocity * input.DeltaTime
                    : .5f * (previousSpeed + velocity) * input.DeltaTime;
                input.RootPosition.z += delta;
                input.ActualVelocity = new float3(0f, 0f, delta / input.DeltaTime);
                input.GroundPoint = input.RootPosition;
                input.TerrainObstacleHit = frame >= walkFrames
                    ? new UHPAGroundHit { Valid = 1, Point = new float3(0f, .7f * L, faceZ), Normal = new float3(0f, 0f, -1f) }
                    : default;
                FillFeet(ref input, state, 0f, 0f, 0f);
                GaitCycle.Step(ref state, body, settings, input, out var output);
                previousSpeed = velocity;
                Assert.That(state.LeftFoot.Obstacle.Valid | state.RightFoot.Obstacle.Valid, Is.Zero,
                    "This regression must exercise a high-face stop without any cached step-over span.");
                Assert.That(state.ResetCount, Is.Zero);
                Assert.That(state.NonFiniteInputCount, Is.Zero);
                if (state.TerrainFeedback.Blocked == 0) continue;
                Assert.That(state.TerrainFeedback.Reason, Is.EqualTo(UHPATerrainBlockedReason.ObstacleTooHigh));
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    if (foot.Planted != 0) continue;
                    blockedSwingSamples++;
                    if (state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling)
                        gatheringSwingSamples++;
                    var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                    var target = side == 0 ? output.LeftFoot : output.RightFoot;
                    float ankle = SolvedAnkleDorsiflexion(limb, output, target, input);
                    string where = $"frame {frame}, side {side}, transition {state.Transition}, u {foot.SwingProgress}";
                    if (ankle > maxAnkle) { maxAnkle = ankle; maxWhere = where; }
                    if (ankle < minAnkle) { minAnkle = ankle; minWhere = where; }
                }
            }
            Assert.That(blockedSwingSamples, Is.GreaterThan(0), "The high face must be sensed during an open swing.");
            Assert.That(gatheringSwingSamples, Is.GreaterThan(0), "The test must include the stopping or neutral gathering swing.");
            Assert.That(maxAnkle, Is.LessThanOrEqualTo(settings.AnkleDorsiflexionDegrees + 1f),
                $"High-face stopping swing exceeded anatomical dorsiflexion: {maxAnkle:F3} degrees at {maxWhere}.");
            Assert.That(minAnkle, Is.GreaterThanOrEqualTo(-settings.AnklePlantarflexionDegrees - 1f),
                $"High-face stopping swing exceeded anatomical plantarflexion: {minAnkle:F3} degrees at {minWhere}.");
            Assert.That(state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0, Is.True,
                "The anatomically bounded high-face gathering step must finish.");
        }

        private float SolvedAnkleDorsiflexion(in UHPALimbData limb, in UHPAGaitOutput pose,
            in UHPAFootGaitOutput foot, in UHPAGaitInput input)
        {
            quaternion inverseRoot = math.inverse(input.RootRotation);
            float3 hip = body.HipsReference + pose.PelvisOffsetInRoot
                + math.mul(pose.PelvisRotation, limb.UpperReference - body.HipsReference);
            var geometry = new BurstLimbGeometry
            {
                Root = hip, UpperLength = limb.UpperLength, LowerLength = limb.LowerLength,
                UpperAxis = limb.UpperAxisLocal, LowerAxis = limb.LowerAxisLocal,
                UpperRotation = limb.UpperRotationInRoot, LowerRotation = limb.MiddleRotationInRoot,
                FlexionLimitsRadians = limb.FlexionLimitsRadians
            };
            quaternion rotation = math.mul(inverseRoot, foot.Rotation);
            var solution = BurstTwoSegmentSolver.Solve(geometry, new BurstLimbTarget
            {
                Position = math.mul(inverseRoot, foot.Position - input.RootPosition),
                Rotation = rotation, BendDirection = new float3(0f, 0f, 1f)
            });
            Assert.That(solution.Valid, Is.True);
            float3 shin = math.mul(math.inverse(rotation), math.normalizesafe(solution.Joint - solution.End));
            quaternion inverseBind = math.inverse(limb.EndRotationInRoot);
            float3 bindShin = math.mul(inverseBind, new float3(0f, 1f, 0f));
            float3 lateral = math.mul(inverseBind, new float3(1f, 0f, 0f));
            float3 from = math.normalizesafe(bindShin - lateral * math.dot(bindShin, lateral));
            float3 to = math.normalizesafe(shin - lateral * math.dot(shin, lateral));
            return math.degrees(math.atan2(math.dot(math.cross(from, to), lateral), math.dot(from, to)));
        }

        [TestCase(.15f, .15f)]
        [TestCase(.3f, .3f)]
        [TestCase(.5f, .25f)]
        [TestCase(.2f, .6f)]
        public void LeadAndTrailCrossAnIsolatedObstacleWithoutPlantingOnItsTop(float heightFraction, float widthFraction)
        {
            float L = body.MinimumLegReach, height = heightFraction * L;
            float near = -.5f * widthFraction * L, far = .5f * widthFraction * L;
            float speed = math.sqrt(.2f * settings.Gravity * L);
            var input = Input(-3f * L);
            var state = new UHPAGaitState();
            FillFeet(ref input, state, near, far, height);
            GaitCycle.Initialize(ref state, body, settings, input);
            bool leftCrossed = false, rightCrossed = false;
            float worst = 0f;
            string worstTrace = "No penetration measured.";
            for (int frame = 0; frame < 1800; frame++)
            {
                input.RootPosition.z += speed * input.DeltaTime;
                input.ActualVelocity = new float3(0, 0, speed);
                input.GroundPoint = input.RootPosition;
                FillFeet(ref input, state, near, far, height);
                input.LeftObstacle = Span(state.LeftFoot, input.RootPosition.z, near, far, height, L);
                input.RightObstacle = Span(state.RightFoot, input.RootPosition.z, near, far, height, L);
                GaitCycle.Step(ref state, body, settings, input, out var pose);
                Assert.That(state.StairEdgeValid, Is.Zero,
                    $"Frame {frame}: isolated obstacle was learned as stairs; root {input.RootPosition}, left span {input.LeftObstacle.Valid}/{state.LeftFoot.Obstacle.Valid}, right span {input.RightObstacle.Valid}/{state.RightFoot.Obstacle.Valid}.");
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    var evaluated = side == 0 ? pose.LeftFoot : pose.RightFoot;
                    var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                    float clearance = SoleClearance(evaluated, limb, near, far, height, out int solePoint, out float3 worldPoint);
                    if (clearance >= worst) continue;
                    worst = clearance;
                    worstTrace = $"Frame {frame}, side {side}, root {input.RootPosition}, clearance {clearance}: planted {foot.Planted}, u {foot.SwingProgress}, contact {foot.ContactPosition}, liftoff {foot.LiftoffPoint}, target {foot.LandingTarget}, obstacle {foot.Obstacle.Valid} near {foot.Obstacle.Near} far {foot.Obstacle.Far} height {foot.Obstacle.Height}, heldLift {foot.HeldLift}, swingOffset {foot.SwingOffset}, offsetBlend {foot.SwingOffsetBlend}, sole point {solePoint} at {worldPoint}, ankle {evaluated.Position}, rotation {evaluated.Rotation}.";
                }
                if (state.LeftFoot.Planted != 0)
                {
                    Assert.That(math.abs(state.LeftFoot.ContactPosition.y), Is.LessThanOrEqualTo(.003f * L),
                        $"Frame {frame}, left: liftoff {state.LeftFoot.LiftoffPoint}, target {state.LeftFoot.LandingTarget}, obstacle {state.LeftFoot.Obstacle.Valid}; landing must remain on the floor.");
                    leftCrossed |= state.LeftFoot.ContactPosition.z > far;
                }
                if (state.RightFoot.Planted != 0)
                {
                    Assert.That(math.abs(state.RightFoot.ContactPosition.y), Is.LessThanOrEqualTo(.003f * L),
                        $"Frame {frame}, right: liftoff {state.RightFoot.LiftoffPoint}, target {state.RightFoot.LandingTarget}, obstacle {state.RightFoot.Obstacle.Valid}; landing must remain on the floor.");
                    rightCrossed |= state.RightFoot.ContactPosition.z > far;
                }
                Assert.That(state.ResetCount, Is.Zero);
                Assert.That(state.NonFiniteInputCount, Is.Zero);
                if (input.RootPosition.z > far + 3f * L) break;
            }
            Assert.That(leftCrossed && rightCrossed, Is.True, "Both feet must land past the obstacle.");
            Assert.That(worst, Is.GreaterThanOrEqualTo(-.003f * L), "Evaluated heel/toe/sole edge penetrated the obstacle. " + worstTrace);
        }

        [TestCase(.5f, .25f)]
        [TestCase(.2f, .6f)]
        public void CooperatingMotorFinishesTheTransferWithoutDraggingPlantedLegs(float heightFraction, float widthFraction)
        {
            float L = body.MinimumLegReach, height = heightFraction * L;
            float near = -.5f * widthFraction * L, far = .5f * widthFraction * L;
            float speed = math.sqrt(.2f * settings.Gravity * L);
            var input = Input(-3f * L);
            var state = new UHPAGaitState();
            FillFeet(ref input, state, near, far, height);
            GaitCycle.Initialize(ref state, body, settings, input);
            int pausedFrames = 0;
            float pausedPhaseProgress = 0f, worstClearance = 0f, worstReach = 0f;
            bool completed = false;
            string worstTrace = "No penetration measured.";
            // Twenty seconds is a completion deadline, not a prescribed gait duration.
            int maximumFrames = (int)math.ceil(20f / input.DeltaTime);
            for (int frame = 0; frame < maximumFrames; frame++)
            {
                float3 previous = input.RootPosition;
                float3 proposed = previous + new float3(0, 0, speed * input.DeltaTime);
                input.RootPosition = GaitCycle.ConstrainObstacleRoot(previous, proposed, input.RootRotation, state, body, settings);
                input.ActualVelocity = (input.RootPosition - previous) / input.DeltaTime;
                input.GroundPoint = input.RootPosition;
                bool paused = math.distance(input.RootPosition.xz, previous.xz) <= 1e-6f * L;
                float previousPhase = state.Phase;
                FillFeet(ref input, state, near, far, height);
                input.LeftObstacle = Span(state.LeftFoot, input.RootPosition.z, near, far, height, L);
                input.RightObstacle = Span(state.RightFoot, input.RootPosition.z, near, far, height, L);
                GaitCycle.Step(ref state, body, settings, input, out var pose);
                if (paused)
                {
                    pausedFrames++;
                    pausedPhaseProgress += math.frac(state.Phase - previousPhase + 1f);
                }
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    var evaluated = side == 0 ? pose.LeftFoot : pose.RightFoot;
                    var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                    float clearance = SoleClearance(evaluated, limb, near, far, height, out int point, out float3 world);
                    if (clearance < worstClearance)
                    {
                        worstClearance = clearance;
                        worstTrace = $"Frame {frame}, side {side}, root {input.RootPosition}, planted {foot.Planted}, u {foot.SwingProgress}, contact {foot.ContactPosition}, liftoff {foot.LiftoffPoint}, target {foot.LandingTarget}, sole {point} at {world}, ankle {evaluated.Position}, paused frames {pausedFrames}, paused phase {pausedPhaseProgress}.";
                    }
                    if (foot.Planted == 0) continue;
                    float3 hip = input.RootPosition + math.mul(input.RootRotation,
                        body.HipsReference + pose.PelvisOffsetInRoot
                        + math.mul(pose.PelvisRotation, limb.UpperReference - body.HipsReference));
                    float reach = math.distance(hip, evaluated.Position);
                    worstReach = math.max(worstReach, reach);
                    Assert.That(reach, Is.LessThanOrEqualTo((settings.LegExtensionLimit + .005f) * L),
                        $"Frame {frame}, side {side}: planted hip {hip}, ankle {evaluated.Position}, root {input.RootPosition}, contact {foot.ContactPosition}, paused frames {pausedFrames}, paused phase {pausedPhaseProgress}.");
                }
                Assert.That(state.ResetCount, Is.Zero, $"Frame {frame}: motor cooperation reset gait.");
                Assert.That(state.NonFiniteInputCount, Is.Zero, $"Frame {frame}: motor cooperation rejected input.");
                if (state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0
                    && SolePastFace(pose.LeftFoot, body.LeftLeg, far) && SolePastFace(pose.RightFoot, body.RightLeg, far))
                {
                    completed = true;
                    break;
                }
            }
            string summary = $"Root {input.RootPosition}, left {state.LeftFoot.ContactPosition} / {state.LeftFoot.LandingTarget}, right {state.RightFoot.ContactPosition} / {state.RightFoot.LandingTarget}, paused frames {pausedFrames}, paused phase {pausedPhaseProgress}, max planted reach {worstReach / L} L.";
            Assert.That(completed, Is.True, "Both complete soles must clear the obstacle within twenty seconds. " + summary);
            Assert.That(worstClearance, Is.GreaterThanOrEqualTo(-.003f * L), worstTrace + " " + summary);
            if (pausedFrames > 0)
                Assert.That(pausedPhaseProgress, Is.GreaterThan(0f), "An accepted transfer must continue while the motor waits. " + summary);
        }

        private bool SolePastFace(in UHPAFootGaitOutput foot, in UHPALimbData limb, float far)
        {
            quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            for (int point = 0; point < 4; point++)
            {
                float3 world = foot.Position + math.mul(sole,
                    FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, point));
                if (world.z <= far) return false;
            }
            return true;
        }

        [Test]
        public void NeutralStoppingStepReacquiresTheSpanInsteadOfPlantingInsideTheObstacle()
        {
            float L = body.MinimumLegReach;
            float speed = math.sqrt(.2f * settings.Gravity * L);
            // Remove velocity-filter delay so first perception and the neutral stop share a sample.
            // The scenario represents a newly visible obstacle at the instant the controller stops.
            var stopSettings = settings;
            stopSettings.SpeedResponseSeconds = .001f;
            var input = Input(-3f * L);
            input.DeltaTime = 1f / 240f;
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, stopSettings, input);
            bool approachReady = false;
            float near = 0f;
            for (int frame = 0; frame < 1200; frame++)
            {
                input.RootPosition.z += speed * input.DeltaTime;
                input.ActualVelocity = new float3(0, 0, speed);
                input.GroundPoint = input.RootPosition;
                FillFeet(ref input, state, 0f, 0f, 0f);
                GaitCycle.Step(ref state, body, stopSettings, input, out var pose);
                if (state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0) continue;
                float supportFront = float.NegativeInfinity, neutralFront = float.NegativeInfinity;
                for (int side = 0; side < 2; side++)
                {
                    var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    var evaluated = side == 0 ? pose.LeftFoot : pose.RightFoot;
                    quaternion sole = math.mul(evaluated.Rotation, math.inverse(limb.EndRotationInRoot));
                    for (int point = 0; point < 4; point++)
                    {
                        float3 offset = FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, point);
                        // The flat neutral ankle is RootPosition + EndReference; the live support uses its actual roll.
                        neutralFront = math.max(neutralFront, (input.RootPosition + limb.EndReference + offset).z);
                        if (foot.Planted != 0)
                            supportFront = math.max(supportFront, (evaluated.Position + math.mul(sole, offset)).z);
                    }
                }
                float candidate = math.max(input.RootPosition.z, supportFront) + .005f * L;
                // The newly seen obstacle starts beyond the planted support, yet intersects an uncorrected
                // neutral sole. Select that geometry directly instead of prescribing an arbitrary swing phase.
                if (candidate < neutralFront - .005f * L)
                {
                    near = candidate;
                    approachReady = true;
                    break;
                }
            }
            Assert.That(approachReady, Is.True,
                "The approach must leave room for an obstacle beyond the planted support that overlaps the neutral sole.");
            float stoppedZ = input.RootPosition.z;
            float far = near + .6f * L, height = .2f * L;
            var span = new UHPAObstacleSpan { Valid = 1, Near = new float3(0, 0, near),
                Far = new float3(0, 0, far), Height = height, Normal = new float3(0, 0, -1) };
            bool neutralStopObserved = false, swingSpanObserved = false;
            for (int frame = 0; frame < 600; frame++)
            {
                input.ActualVelocity = float3.zero;
                input.LeftObstacle = input.RightObstacle = span;
                FillFeet(ref input, state, near, far, height);
                GaitCycle.Step(ref state, body, stopSettings, input, out var pose);
                neutralStopObserved |= state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling;
                for (int side = 0; side < 2; side++)
                {
                    var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                    swingSpanObserved |= foot.Planted == 0 && foot.Obstacle.Valid != 0;
                    string trace = $"Stopped frame {frame}, side {side}, transition {state.Transition}, contact {foot.ContactPosition}, target {foot.LandingTarget}, cached span {foot.Obstacle.Valid}, front {near}, back {far}.";
                    if (foot.Planted != 0 && math.abs(foot.ContactPosition.y) <= .003f * L)
                        Assert.That(foot.ContactPosition.z < near || foot.ContactPosition.z > far, Is.True,
                            "A neutral gathering step planted on the floor inside the obstacle. " + trace);
                    if (foot.Planted != 0)
                    {
                        var evaluated = side == 0 ? pose.LeftFoot : pose.RightFoot;
                        var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                        float clearance = SoleClearance(evaluated, limb, near, far, height, out int point, out float3 world);
                        Assert.That(clearance, Is.GreaterThanOrEqualTo(-.003f * L),
                            $"A planted neutral sole point {point} at {world} entered the obstacle. " + trace);
                    }
                    if (foot.Planted == 0 && (state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling))
                    {
                        Assert.That(foot.LandingTarget.z < near || foot.LandingTarget.z > far, Is.True,
                            "A neutral landing target ignored the current span. " + trace);
                        var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                        GaitCycle.LandingSolePoints(foot, limb, body, stopSettings, out var heel, out var toe, out var inner, out var outer);
                        bool nearSide = math.max(math.max(heel.z, toe.z), math.max(inner.z, outer.z)) < near;
                        bool farSide = math.min(math.min(heel.z, toe.z), math.min(inner.z, outer.z)) > far;
                        Assert.That(nearSide || farSide, Is.True, "The whole neutral landing sole must remain on one side of the obstacle. " + trace);
                    }
                }
                Assert.That(input.RootPosition.z, Is.EqualTo(stoppedZ), "The host must stay fixed during neutral gathering.");
                Assert.That(state.ResetCount, Is.Zero);
                Assert.That(state.NonFiniteInputCount, Is.Zero);
            }
            Assert.That(neutralStopObserved, Is.True, "The test must exercise the stopping/settling branch, rather than another ordinary crossing.");
            Assert.That(swingSpanObserved, Is.True, "The neutral swing must retain or reacquire the obstacle span.");
        }

        private UHPAObstacleSpan Span(in UHPAFootGaitState foot, float rootZ, float near, float far, float height, float L)
        {
            float start = foot.Planted != 0 ? foot.ContactPosition.z : foot.LiftoffPoint.z;
            if (start > far || far - math.max(start, rootZ) > settings.ObstacleLookaheadFraction * L) return default;
            return new UHPAObstacleSpan { Valid = 1, Near = new float3(0, 0, near),
                Far = new float3(0, 0, far), Height = height, Normal = new float3(0, 0, -1) };
        }

        private void FillFeet(ref UHPAGaitInput input, in UHPAGaitState state, float near, float far, float height)
        {
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                float3 point = state.Initialized == 0 ? input.RootPosition + limb.ContactReference
                    : foot.Planted != 0 ? foot.ContactPosition : foot.LandingTarget;
                var hit = Hit(point, near, far, height);
                var profile = new UHPASwingProfile();
                UHPAGroundHit heel = default, toe = default, inner = default, outer = default;
                if (state.Initialized != 0 && foot.Planted == 0)
                {
                    GaitCycle.LandingSolePoints(foot, limb, body, settings, out var h, out var t, out var i, out var o);
                    heel = Hit(h, near, far, height); toe = Hit(t, near, far, height);
                    inner = Hit(i, near, far, height); outer = Hit(o, near, far, height);
                    profile.Valid = profile.HasSampleChord = 1;
                    profile.SampleStart = foot.LiftoffPoint; profile.SampleEnd = foot.LandingTarget;
                    for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    {
                        float3 sample = math.lerp(foot.LiftoffPoint, foot.LandingTarget, UHPASwingProfile.Parameter(k));
                        float y = Surface(sample.z, near, far, height);
                        if (k < 4) profile.HeightsA[k] = y; else profile.HeightsB[k - 4] = y;
                    }
                }
                if (side == 0)
                {
                    input.LeftGroundHit = hit; input.LeftSwingProfile = profile;
                    input.LeftHeelHit = heel; input.LeftToeHit = toe; input.LeftInnerHit = inner; input.LeftOuterHit = outer;
                }
                else
                {
                    input.RightGroundHit = hit; input.RightSwingProfile = profile;
                    input.RightHeelHit = heel; input.RightToeHit = toe; input.RightInnerHit = inner; input.RightOuterHit = outer;
                }
            }
        }

        private static float Surface(float z, float near, float far, float height) => z >= near && z <= far ? height : 0f;
        private static UHPAGroundHit Hit(float3 p, float near, float far, float height)
            => new UHPAGroundHit { Valid = 1, Point = new float3(p.x, Surface(p.z, near, far, height), p.z), Normal = Up };

        private float SoleClearance(in UHPAFootGaitOutput foot, in UHPALimbData limb, float near, float far, float height,
            out int solePoint, out float3 worldPoint)
        {
            quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            float lowest = float.PositiveInfinity;
            solePoint = -1;
            worldPoint = default;
            for (int k = 0; k < 4; k++)
            {
                float3 point = foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, k));
                float clearance = point.y - Surface(point.z, near, far, height);
                if (clearance >= lowest) continue;
                lowest = clearance;
                solePoint = k;
                worldPoint = point;
            }
            return lowest;
        }

        private void AssertSoleBeforeFace(in UHPAFootGaitOutput foot, in UHPALimbData limb, float L)
        {
            quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            for (int k = 0; k < 4; k++)
            {
                float3 point = foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, k));
                Assert.That(point.z, Is.LessThanOrEqualTo(.003f * L), "Stopping sole passed through the high face.");
            }
        }
    }
}
