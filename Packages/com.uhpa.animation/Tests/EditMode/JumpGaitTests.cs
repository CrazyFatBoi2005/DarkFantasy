using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using GaitMath = UHPA.Gait.GaitMath;

namespace UHPA.Tests
{
    /// <summary>
    /// Jump layer (docs/uhpa/specs/jump.md) against a ballistic host: the controller takes off
    /// JumpTakeoffSeconds after the press, flies under gravity, and reports Grounded, its vertical velocity and
    /// the predicted time to touchdown. Flat floor at y = 0, optionally a ledge the body walks off.
    /// </summary>
    public sealed class JumpGaitTests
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

        private struct Result
        {
            public int Resets, NonFinite, StepsAfter;
            public float CrouchMin;        // lowest pelvis jump offset before takeoff (m)
            public float AbsorbMin;        // lowest pelvis jump offset after touchdown (m)
            public float LandingSpeed;     // latched impact speed (m/s)
            public float WorstPenetration; // deepest sole point under the floor while planted (m)
            public bool Landed, PlantedAfter;
            public float Drive;
            public float CrouchEnd, PreTakeoffVelocity, AbsorbPeakSeconds, MaxAnkle, MaxArmRate, MaxFootG, LaunchReach;
            public int AirSamples;
            public float FootPeakTime;
            public UHPAJumpPhase FootPeakPhase;
            public float MaxHipFlexion, MaxAirLean;
        }

        /// <param name="froude">Walking or running speed before the jump (0 = standing).</param>
        /// <param name="apexFraction">Jump height in leg lengths (0 = no jump: walk off the ledge).</param>
        /// <param name="ledgeFraction">Ledge height in leg lengths the body walks off (0 = none).</param>
        private Result Run(float froude, float apexFraction, float ledgeFraction, int hostHz = 60, bool predictLanding = true)
        {
            float dt = 1f / hostHz;
            float L = body.MinimumLegReach, g = settings.Gravity;
            float speed = math.sqrt(froude * g * L);
            float ledgeZ = 1.5f * L, ledge = ledgeFraction * L;
            float Floor(float z) => ledgeFraction > 0f && z < ledgeZ ? ledge : 0f;
            var state = new UHPAGaitState();
            float z0 = 0f, y = Floor(z0), vy = 0f;
            var input = new UHPAGaitInput
            {
                RootPosition = new float3(0, y, z0), RootRotation = quaternion.identity,
                GroundPoint = new float3(0, y, z0), GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                HasGroundedSample = 1, Grounded = 1, DeltaTime = dt
            };
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            var result = new Result { CrouchMin = 0f, AbsorbMin = 0f };
            int pressFrame = apexFraction > 0f ? (int)(1.5f * hostHz) : -1;
            float takeoff = pressFrame * dt + settings.JumpTakeoffSeconds;
            bool grounded = true, flown = false;
            int landFrame = -1, stepsAtLanding = 0;
            float z = z0;
            var previousOutput = state.LastOutput;
            float3 leftVelocity = float3.zero, rightVelocity = float3.zero;
            var previousPhase = UHPAJumpPhase.None;
            for (int frame = 0; frame < 5 * hostHz; frame++)
            {
                float t = frame * dt;
                // Ramp the speed in over 0.8 s, then hold.
                float v = speed * math.saturate(t / .8f);
                z += v * dt;
                if (grounded && apexFraction > 0f && pressFrame >= 0 && t >= takeoff && !flown)
                {
                    vy = math.sqrt(2f * g * apexFraction * L);
                    grounded = false; flown = true;
                }
                if (grounded && y > Floor(z) + 1e-4f) { grounded = false; flown = true; vy = 0f; }
                float landingSeconds = 0f;
                if (!grounded)
                {
                    vy -= g * dt;
                    y += vy * dt;
                    float floor = Floor(z);
                    if (y <= floor) { y = floor; vy = vy < 0f ? vy : 0f; grounded = true; landFrame = frame; stepsAtLanding = state.LeftFoot.StepCount + state.RightFoot.StepCount; }
                    else
                    {
                        // Time to fall to the floor from height y - floor at vertical speed vy.
                        float h = y - floor;
                        landingSeconds = (vy + math.sqrt(vy * vy + 2f * g * h)) / g;
                    }
                }
                else y = Floor(z);
                var previous = input.RootPosition;
                input.RootPosition = new float3(0, y, z);
                input.ActualVelocity = new float3(0, 0, v);
                input.VerticalVelocity = grounded ? 0f : vy;
                input.LandingSeconds = predictLanding ? landingSeconds : 0f;
                input.GroundPoint = new float3(0, Floor(z), z);
                input.Grounded = (byte)(grounded ? 1 : 0);
                input.JumpRequested = (byte)(frame == pressFrame ? 1 : 0);
                float impact = landFrame == frame ? -(vy - 0f) : 0f;
                if (landFrame == frame) input.VerticalVelocity = 0f;
                GaitCycle.Step(ref state, body, settings, Hits(input, state), out var output);
                if (frame < takeoff / dt && frame >= pressFrame && pressFrame >= 0)
                {
                    result.CrouchMin = math.min(result.CrouchMin, state.Jump.Offset);
                    result.CrouchEnd = state.Jump.Offset;
                    result.PreTakeoffVelocity = state.Jump.OffsetVelocity;
                }
                if (landFrame >= 0 && frame >= landFrame)
                {
                    result.Landed = true;
                    if (state.Jump.Offset < result.AbsorbMin)
                    {
                        result.AbsorbMin = state.Jump.Offset;
                        result.AbsorbPeakSeconds = state.Jump.Seconds;
                    }
                    result.LandingSpeed = math.max(result.LandingSpeed, state.Jump.LandingSpeed);
                }
                if (state.Jump.Drive != 0f) result.Drive = state.Jump.Drive;
                var lv = (output.LeftFoot.Position - previousOutput.LeftFoot.Position) / dt;
                var rv = (output.RightFoot.Position - previousOutput.RightFoot.Position) / dt;
                bool jumping = state.Jump.Phase != UHPAJumpPhase.None || previousPhase != UHPAJumpPhase.None;
                if (jumping && frame > pressFrame + 1)
                {
                    float footG = math.max(math.length(lv - leftVelocity), math.length(rv - rightVelocity)) / (dt * g);
                    if (footG > result.MaxFootG) { result.MaxFootG = footG; result.FootPeakTime = t; result.FootPeakPhase = state.Jump.Phase; }
                    result.MaxArmRate = math.max(result.MaxArmRate, math.max(math.abs(output.LeftHand.ShoulderRadians - previousOutput.LeftHand.ShoulderRadians),
                        math.abs(output.RightHand.ShoulderRadians - previousOutput.RightHand.ShoulderRadians)) / dt);
                }
                if (state.Jump.Phase == UHPAJumpPhase.Air)
                {
                    result.AirSamples++;
                    result.MaxAirLean = math.max(result.MaxAirLean, output.TorsoLeanRadians);
                }
                foreach (var (foot, limb) in new[] { (output.LeftFoot, body.LeftLeg), (output.RightFoot, body.RightLeg) })
                {
                    float3 hip = body.HipsReference + output.PelvisOffsetInRoot + math.mul(output.PelvisRotation, limb.UpperReference - body.HipsReference);
                    float3 ankle = foot.Position - input.RootPosition;
                    if (jumping) result.MaxAnkle = math.max(result.MaxAnkle, math.degrees(GaitMath.AnkleDorsiflexion(limb, hip, ankle, foot.Rotation)));
                    if (jumping)
                    {
                        float3 knee = MantleCycle.KneePoint(limb, hip, ankle, MantleCycle.KneeBend(limb, ankle - hip, output.PelvisRotation));
                        result.MaxHipFlexion = math.max(result.MaxHipFlexion, MantleCycle.HipFlexion(limb, knee - hip, output.PelvisRotation));
                    }
                    if (state.Jump.Phase == UHPAJumpPhase.Air && state.Jump.Seconds < settings.JumpTakeoffSeconds)
                        result.LaunchReach = math.max(result.LaunchReach, math.length(ankle - hip) / limb.Reach);
                }
                previousOutput = output; leftVelocity = lv; rightVelocity = rv; previousPhase = state.Jump.Phase;
                // Sole points of planted feet against the floor under them.
                foreach (var (foot, fs, limb) in new[] { (output.LeftFoot, state.LeftFoot, body.LeftLeg), (output.RightFoot, state.RightFoot, body.RightLeg) })
                {
                    if (fs.Planted == 0) continue;
                    quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
                    for (int p = 0; p < 4; p++)
                    {
                        float3 w = foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, p));
                        result.WorstPenetration = math.max(result.WorstPenetration, Floor(w.z) - w.y);
                    }
                }
                _ = impact;
            }
            result.Resets = state.ResetCount;
            result.NonFinite = state.NonFiniteInputCount;
            result.StepsAfter = state.LeftFoot.StepCount + state.RightFoot.StepCount - stepsAtLanding;
            result.PlantedAfter = state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0
                || froude > 0f;
            return result;
        }

        private UHPAGaitInput Hits(UHPAGaitInput input, in UHPAGaitState state)
        {
            float L = body.MinimumLegReach;
            UHPAGroundHit Hit(float3 p) => new UHPAGroundHit { Point = new float3(p.x, input.GroundPoint.y, p.z), Normal = new float3(0, 1, 0), Valid = 1 };
            if (state.Initialized != 0)
            {
                input.LeftGroundHit = Hit(state.LeftFoot.Planted != 0 ? state.LeftFoot.ContactPosition : state.LeftFoot.LandingTarget);
                input.RightGroundHit = Hit(state.RightFoot.Planted != 0 ? state.RightFoot.ContactPosition : state.RightFoot.LandingTarget);
            }
            _ = L;
            return input;
        }

        [Test]
        public void StandingJumpCrouchesFliesAndAbsorbsTheLanding()
        {
            float L = body.MinimumLegReach;
            var r = Run(0f, .3f, 0f);
            UnityEngine.Debug.Log($"[Jump] standing: crouch {-r.CrouchMin / L:F3} L, absorb {-r.AbsorbMin / L:F3} L at {r.LandingSpeed:F2} m/s, resets {r.Resets}, pen {r.WorstPenetration / L:F4} L");
            Assert.That(r.Resets, Is.Zero);
            Assert.That(r.NonFinite, Is.Zero);
            Assert.That(r.Landed, Is.True);
            Assert.That(-r.CrouchMin, Is.GreaterThan(.7f * settings.JumpCrouchFraction * L), "visible countermovement within the compressed input window");
            float expected = L * math.lerp(settings.JumpAbsorbMinFraction, settings.JumpAbsorbMaxFraction,
                math.saturate(r.LandingSpeed / math.sqrt(2f * settings.Gravity * L)));
            Assert.That(-r.AbsorbMin, Is.EqualTo(expected).Within(.2f * expected), "absorption depth");
            Assert.That(r.WorstPenetration, Is.LessThanOrEqualTo(.003f * L));
            Assert.That(r.PlantedAfter, Is.True, "both feet back on the floor");
        }

        [Test]
        public void RunningJumpTakesOffFromOneFootAndKeepsRunning()
        {
            float L = body.MinimumLegReach;
            var r = Run(.8f, .25f, 0f);
            UnityEngine.Debug.Log($"[Jump] running: drive {r.Drive}, absorb {-r.AbsorbMin / L:F3} L, steps after {r.StepsAfter}, resets {r.Resets}, pen {r.WorstPenetration / L:F4} L");
            Assert.That(r.Resets, Is.Zero);
            Assert.That(r.NonFinite, Is.Zero);
            Assert.That(r.Drive, Is.Not.Zero, "one-foot takeoff when running");
            Assert.That(r.StepsAfter, Is.GreaterThanOrEqualTo(2), "the gait carries on after the landing");
            Assert.That(r.WorstPenetration, Is.LessThanOrEqualTo(.003f * L));
        }

        [Test]
        public void WalkingOffALedgeFallsAndAbsorbs()
        {
            float L = body.MinimumLegReach;
            var r = Run(.15f, 0f, .5f);
            UnityEngine.Debug.Log($"[Jump] ledge: absorb {-r.AbsorbMin / L:F3} L at {r.LandingSpeed:F2} m/s, resets {r.Resets}, pen {r.WorstPenetration / L:F4} L");
            Assert.That(r.Resets, Is.Zero);
            Assert.That(r.NonFinite, Is.Zero);
            Assert.That(r.Landed, Is.True);
            Assert.That(r.LandingSpeed, Is.GreaterThan(.5f * math.sqrt(2f * settings.Gravity * .5f * L)), "impact speed latched");
            Assert.That(-r.AbsorbMin, Is.GreaterThan(settings.JumpAbsorbMinFraction * L));
            Assert.That(r.WorstPenetration, Is.LessThanOrEqualTo(.003f * L));
        }

        [TestCase(0f, 30)]
        [TestCase(0f, 60)]
        [TestCase(0f, 120)]
        [TestCase(-1f, 60)]
        [TestCase(1f, 30)]
        [TestCase(1f, 60)]
        [TestCase(1f, 120)]
        public void TouchdownDoesNotRecaptureTheApexTuckOrRunningSplit(float drive, int hostHz)
        {
            // Isolate the host's airborne -> grounded boundary. At contact both velocity and time to
            // landing are zero, just as they are at an apex without a prediction. The phase must decide.
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity,
                GroundNormal = new float3(0f, 1f, 0f),
                SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity,
                HasGroundedSample = 1, Grounded = 1, DeltaTime = 1f / hostHz
            };
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            state.Jump.Phase = UHPAJumpPhase.Air;
            state.Jump.Drive = drive;
            state.Jump.LastVerticalVelocity = -math.sqrt(settings.Gravity * body.MinimumLegReach);
            GaitCycle.Step(ref state, body, settings, Hits(input, state), out _);

            Assert.That(state.Jump.Phase, Is.EqualTo(UHPAJumpPhase.Land));
            float tolerance = 1e-5f * body.MinimumLegReach;
            Assert.That(math.distance(state.Jump.LeftLanded.ContactPosition, body.LeftLeg.ContactReference),
                Is.LessThan(tolerance), "left touchdown anchor must not regain apex tuck/split");
            Assert.That(math.distance(state.Jump.RightLanded.ContactPosition, body.RightLeg.ContactReference),
                Is.LessThan(tolerance), "right touchdown anchor must not regain apex tuck/split");
            foreach (var (foot, limb) in new[] { (state.Jump.LeftLanded, body.LeftLeg), (state.Jump.RightLanded, body.RightLeg) })
            {
                quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
                float heel = (foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, 0))).y;
                float toe = (foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, 1))).y;
                Assert.That(toe, Is.LessThan(heel), "forefoot first, heel still raised at capture");
                Assert.That(toe, Is.GreaterThanOrEqualTo(-tolerance), "toe cannot penetrate the landing surface");
            }
        }

        [TestCase(0f, 30)] [TestCase(0f, 60)] [TestCase(0f, 120)]
        [TestCase(.8f, 30)] [TestCase(.8f, 60)] [TestCase(.8f, 120)]
        public void JumpHasPropulsionAbsorptionAndContinuousRecovery(float froude, int hostHz)
        {
            var r = Run(froude, .45f, 0f, hostHz);
            float L = body.MinimumLegReach;
            UnityEngine.Debug.Log($"[JumpQuality] Fr{froude} {hostHz}Hz: crouch {-r.CrouchMin/L:F3} end {r.CrouchEnd/L:F3}, propulsion {r.PreTakeoffVelocity:F3}, reach {r.LaunchReach:F3}, absorb {r.AbsorbPeakSeconds:F3}s, ankle {r.MaxAnkle:F2}, feet {r.MaxFootG:F1}g at {r.FootPeakTime:F3}s {r.FootPeakPhase}, arms {math.degrees(r.MaxArmRate):F0}deg/s");
            Assert.That(r.PreTakeoffVelocity, Is.GreaterThan(0f), "extension starts while the host is grounded");
            Assert.That(r.CrouchEnd, Is.GreaterThan(r.CrouchMin + .005f * L), "pelvis rises before launch");
            Assert.That(r.LaunchReach, Is.GreaterThan(.95f), "support leg lengthens before flight tuck");
            Assert.That(r.LaunchReach, Is.LessThanOrEqualTo(settings.LegExtensionLimit + 1e-4f), "keep the knee away from its straight-chain singularity");
            Assert.That(r.MaxHipFlexion, Is.LessThanOrEqualTo(120f), "anatomical hip flexion limit");
            float tuckLean = math.radians(settings.JumpCrouchLeanDegrees) * settings.JumpTuckFraction
                / settings.JumpCrouchFraction * (froude == 0f ? 1f : .5f);
            Assert.That(r.MaxAirLean, Is.GreaterThan(.8f * tuckLean), "flight tuck includes the trunk, not just the feet");
            float depth = L * math.lerp(settings.JumpAbsorbMinFraction, settings.JumpAbsorbMaxFraction,
                math.saturate(r.LandingSpeed / math.sqrt(2f * settings.Gravity * L)));
            float peakTime = math.E * depth / r.LandingSpeed;
            Assert.That(r.AbsorbPeakSeconds, Is.EqualTo(peakTime).Within(2f / hostHz), "peak absorption follows impact speed and allowed depth");
            Assert.That(r.MaxAnkle, Is.LessThan(settings.AnkleDorsiflexionDegrees + 1f));
            Assert.That(r.MaxFootG, Is.LessThan(70f), "regression guard below the old running foot impulse (~92g), not a human force target");
            float armRate = 4f / (math.E * settings.JumpTakeoffSeconds) * math.radians(settings.JumpArmBackDegrees + settings.JumpArmForwardDegrees);
            Assert.That(r.MaxArmRate, Is.LessThan(armRate * 1.1f), "phase switches must preserve the bounded spring response");
            Assert.That(r.Resets, Is.Zero);
            Assert.That(r.NonFinite, Is.Zero);
            Assert.That(r.WorstPenetration, Is.LessThanOrEqualTo(.003f * L));
            Assert.That(r.PlantedAfter, Is.True);
            if (froude > 0f) Assert.That(r.StepsAfter, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void InstantTakeoffAndUnknownLandingPredictionStayFinite()
        {
            settings.JumpTakeoffSeconds = 0f;
            settings.JumpPreExtendSeconds = 0f;
            var r = Run(0f, .3f, 0f, 120, false);
            Assert.That(r.AirSamples, Is.GreaterThan(0));
            Assert.That(r.NonFinite, Is.Zero);
            Assert.That(r.Resets, Is.Zero);
            Assert.That(r.Landed, Is.True);
        }

        [Test]
        public void ProfileInitializersReachTheShowcase()
        {
            var profile = UnityEngine.ScriptableObject.CreateInstance<UHPAGaitProfile>();
            try
            {
                var actual = profile.Capture();
                Assert.That(actual.JumpTuckFraction, Is.EqualTo(settings.JumpTuckFraction));
                Assert.That(actual.JumpCompressionFraction, Is.EqualTo(settings.JumpCompressionFraction));
                Assert.That(actual.JumpRunningCompressionFraction, Is.EqualTo(settings.JumpRunningCompressionFraction));
                Assert.That(actual.JumpSplitFraction, Is.EqualTo(settings.JumpSplitFraction));
                Assert.That(actual.JumpLandingToeDegrees, Is.EqualTo(settings.JumpLandingToeDegrees));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        private UHPAGaitInput GroundedInput(float dt = 1f / 120f) => new UHPAGaitInput
        {
            RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
            SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
            HasGroundedSample = 1, Grounded = 1, DeltaTime = dt
        };

        [Test]
        public void UnknownLandingTimeDoesNotPitchTheFootAtTheApex()
        {
            var input = GroundedInput();
            input.Grounded = 0;
            input.RootPosition.y = body.MinimumLegReach;
            input.VerticalVelocity = .001f;
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            state.Jump.Phase = UHPAJumpPhase.Air;
            state.Jump.Seconds = 1f;
            state.PelvisOffsetInRoot = new float3(0f, -settings.PelvisRestLowerFraction * body.MinimumLegReach, 0f);
            state.Jump.TakeoffSpeed = math.sqrt(settings.Gravity * body.MinimumLegReach);
            state.Jump.ArmAngles = new float2(-math.radians(settings.JumpArmBackDegrees));
            GaitCycle.Step(ref state, body, settings, Hits(input, state), out var before);
            input.VerticalVelocity = -.001f;
            GaitCycle.Step(ref state, body, settings, Hits(input, state), out var after);
            float angle = math.degrees(2f * math.acos(math.min(1f, math.abs(math.dot(before.LeftFoot.Rotation.value, after.LeftFoot.Rotation.value)))));
            Assert.That(angle, Is.LessThan(.1f), "zero ETA means unknown, not a 21-degree landing-pitch switch");
            Assert.That(before.TorsoLeanRadians, Is.GreaterThan(math.radians(settings.JumpCrouchLeanDegrees) * .9f));
            Assert.That(math.abs(after.TorsoLeanRadians - before.TorsoLeanRadians), Is.LessThan(.001f), "trunk tuck is continuous through apex");
            Assert.That(math.abs(after.LeftHand.ShoulderRadians - before.LeftHand.ShoulderRadians), Is.LessThan(.001f));
        }

        [Test]
        public void WalkOffDoesNotIntroduceJumpApexLean()
        {
            var input = GroundedInput();
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            input.Grounded = 0;
            float before = state.LastOutput.TorsoLeanRadians;
            float fallDelay = math.sqrt(2f * settings.JumpAbsorbMinFraction * body.MinimumLegReach / settings.Gravity);
            for (int i = 0; i < math.ceil(fallDelay / input.DeltaTime) + 2; i++)
            {
                input.VerticalVelocity -= settings.Gravity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, Hits(input, state), out var output);
                if (state.Jump.Phase == UHPAJumpPhase.Air)
                {
                    Assert.That(output.TorsoLeanRadians, Is.EqualTo(before).Within(.001f), "fall detection must not snap into a jump-apex trunk pose");
                    return;
                }
                before = output.TorsoLeanRadians;
            }
            Assert.Fail("walk-off did not enter Air");
        }

        [Test]
        public void CancelledJumpUnwindsArmsEvenWithZeroCrouchDepth()
        {
            settings.JumpCrouchFraction = 0f;
            var input = GroundedInput();
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            float previous = 0f, maximumRate = 0f;
            var previousPhase = UHPAJumpPhase.None;
            var previousFoot = state.LastOutput.LeftFoot;
            for (int i = 0; i < 240; i++)
            {
                input.JumpRequested = (byte)(i == 0 ? 1 : 0);
                GaitCycle.Step(ref state, body, settings, Hits(input, state), out var output);
                maximumRate = math.max(maximumRate, math.abs(output.LeftHand.ShoulderRadians - previous) / input.DeltaTime);
                previous = output.LeftHand.ShoulderRadians;
                if (previousPhase == UHPAJumpPhase.Crouch && state.Jump.Phase == UHPAJumpPhase.Land
                    || previousPhase == UHPAJumpPhase.Land && state.Jump.Phase == UHPAJumpPhase.None)
                {
                    float angle = 2f * math.acos(math.min(1f, math.abs(math.dot(previousFoot.Rotation.value, output.LeftFoot.Rotation.value))));
                    Assert.That(math.degrees(angle), Is.LessThan(5f), "cancel must unwind the toe push, not drop its 35-degree pitch");
                    Assert.That(math.distance(previousFoot.Position, output.LeftFoot.Position), Is.LessThan(.01f * body.MinimumLegReach));
                }
                previousPhase = state.Jump.Phase;
                previousFoot = output.LeftFoot;
            }
            Assert.That(state.Jump.Phase, Is.EqualTo(UHPAJumpPhase.None));
            Assert.That(math.abs(previous), Is.LessThan(.001f));
            float bound = 4f / (math.E * settings.JumpTakeoffSeconds) * math.radians(settings.JumpArmBackDegrees + settings.JumpArmForwardDegrees);
            Assert.That(maximumRate, Is.LessThan(bound * 1.1f), "cancel must not cut the arms straight to idle");
        }

        [Test]
        public void LandingCapturesEachFootsSurfaceAndCarriesItsAnchors()
        {
            float L = body.MinimumLegReach;
            var input = GroundedInput();
            input.SupportId = 1;
            input.HasSupportTransport = 1;
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            state.Jump.Phase = UHPAJumpPhase.Air;
            state.Jump.LastVerticalVelocity = -math.sqrt(settings.Gravity * L);
            input = Hits(input, state);
            input.LeftGroundHit.Point.y = .1f * L;
            GaitCycle.Step(ref state, body, settings, input, out var landed);
            Assert.That(state.Jump.LeftLanded.ContactPosition.y, Is.EqualTo(.1f * L).Within(1e-5f));
            Assert.That(state.Jump.RightLanded.ContactPosition.y, Is.EqualTo(0f).Within(1e-5f));
            quaternion sole = math.mul(landed.LeftFoot.Rotation, math.inverse(body.LeftLeg.EndRotationInRoot));
            for (int p = 0; p < 4; p++)
            {
                float height = (landed.LeftFoot.Position + math.mul(sole,
                    FootClearance.SoleOffset(body.LeftLeg, settings.FootLengthHeightFraction * body.Height, p))).y;
                Assert.That(height, Is.GreaterThanOrEqualTo(.1f * L - 1e-5f));
            }
            float3 oldLeft = state.Jump.LeftLanded.ContactPosition, oldRight = state.Jump.RightLanded.ContactPosition;
            var oldRotation = state.Jump.LeftLandingRotation;
            quaternion turn = quaternion.RotateY(.1f);
            float3 translation = new float3(.05f * L, 0, .02f * L);
            input.SupportDeltaPosition = input.SupportPosition = input.RootPosition = translation;
            input.SupportDeltaRotation = input.SupportRotation = input.RootRotation = turn;
            input.SupportVelocity = input.ActualVelocity = translation / input.DeltaTime;
            input.LeftGroundHit.Point = translation + math.mul(turn, oldLeft);
            input.RightGroundHit.Point = translation + math.mul(turn, oldRight);
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(math.distance(state.Jump.LeftLanded.ContactPosition, translation + math.mul(turn, oldLeft)), Is.LessThan(1e-4f * L));
            Assert.That(math.distance(state.Jump.RightLanded.ContactPosition, translation + math.mul(turn, oldRight)), Is.LessThan(1e-4f * L));
            Assert.That(math.abs(math.dot(state.Jump.LeftLandingRotation.value, math.mul(turn, oldRotation).value)), Is.GreaterThan(.99999f));
        }

        [Test]
        public void TurningRootAfterLandingDoesNotTurnTheCapturedFeet()
        {
            var input = GroundedInput();
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, Hits(input, state));
            state.Jump.Phase = UHPAJumpPhase.Air;
            state.Jump.LastVerticalVelocity = -math.sqrt(settings.Gravity * body.MinimumLegReach);
            GaitCycle.Step(ref state, body, settings, Hits(input, state), out _);
            var rotation = state.Jump.LeftLandingRotation;
            input.RootRotation = quaternion.RotateY(math.PI * .5f);
            GaitCycle.Step(ref state, body, settings, Hits(input, state), out var output);
            Assert.That(math.abs(math.dot(rotation.value, state.Jump.LeftLandingRotation.value)), Is.GreaterThan(.99999f));
            float3 forward = math.mul(math.mul(output.LeftFoot.Rotation, math.inverse(body.LeftLeg.EndRotationInRoot)), new float3(0, 0, 1));
            Assert.That(math.abs(math.atan2(forward.x, forward.z)), Is.LessThan(.02f), "landing toe pivot stays in its support frame");
        }
    }
}
