using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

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
        }

        /// <param name="froude">Walking or running speed before the jump (0 = standing).</param>
        /// <param name="apexFraction">Jump height in leg lengths (0 = no jump: walk off the ledge).</param>
        /// <param name="ledgeFraction">Ledge height in leg lengths the body walks off (0 = none).</param>
        private Result Run(float froude, float apexFraction, float ledgeFraction)
        {
            const float dt = 1f / 60f;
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
            int pressFrame = apexFraction > 0f ? 90 : -1;
            float takeoff = pressFrame * dt + settings.JumpTakeoffSeconds;
            bool grounded = true, flown = false;
            int landFrame = -1, stepsAtLanding = 0;
            float z = z0;
            for (int frame = 0; frame < 300; frame++)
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
                input.LandingSeconds = landingSeconds;
                input.GroundPoint = new float3(0, Floor(z), z);
                input.Grounded = (byte)(grounded ? 1 : 0);
                input.JumpRequested = (byte)(frame == pressFrame ? 1 : 0);
                float impact = landFrame == frame ? -(vy - 0f) : 0f;
                if (landFrame == frame) input.VerticalVelocity = 0f;
                GaitCycle.Step(ref state, body, settings, Hits(input, state), out var output);
                if (frame < takeoff / dt && frame >= pressFrame && pressFrame >= 0)
                    result.CrouchMin = math.min(result.CrouchMin, state.Jump.Offset);
                if (landFrame >= 0 && frame >= landFrame)
                {
                    result.Landed = true;
                    result.AbsorbMin = math.min(result.AbsorbMin, state.Jump.Offset);
                    result.LandingSpeed = math.max(result.LandingSpeed, state.Jump.LandingSpeed);
                }
                if (state.Jump.Drive != 0f) result.Drive = state.Jump.Drive;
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
            // The crouch is about 91 % done at takeoff (4 / omega = takeoff time).
            Assert.That(-r.CrouchMin, Is.GreaterThan(.8f * settings.JumpCrouchFraction * L), "crouch depth");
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
    }
}
