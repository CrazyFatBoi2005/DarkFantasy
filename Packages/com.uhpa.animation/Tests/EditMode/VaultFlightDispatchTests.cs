using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class VaultFlightDispatchTests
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

        [Test]
        public void NativeFlightDispatchAgreesWithManagedValidationOnAcceptedAndRejectedPlans()
        {
            Assert.That(BurstCompiler.IsEnabled, Is.True, "This regression must exercise native validation.");
            UHPATraversalPlanner.Warmup();
            float leg = body.MinimumLegReach, height = body.Height;
            float speed = math.sqrt(1.25f * settings.Gravity * leg), face = 8f * leg;
            var obstacle = new UHPAVaultObstacle
            {
                Valid = 1, EdgePoint = new float3(0, .285f * height, face),
                Into = new float3(0, 0, 1), Right = new float3(1, 0, 0), TopNormal = new float3(0, 1, 0),
                Depth = .12f * height, Height = .285f * height, FloorHeight = 0, BackFloorHeight = 0
            };
            const float dt = 1f / 60f;
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                HasGroundedSample = 1, Grounded = 1, SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity, DeltaTime = dt
            };
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            float z = 0, velocity = 0;
            bool armed = false, captured = false;
            int frames = (int)math.ceil(((face + 6f * leg) / speed + 2f) / dt);
            for (int frame = 0; frame < frames; frame++)
            {
                velocity = math.min(speed, velocity + speed * dt);
                z += velocity * dt;
                input.RootPosition = new float3(0, 0, z);
                input.GroundPoint = input.RootPosition;
                input.ActualVelocity = new float3(0, 0, velocity);
                if (!armed && face - z < .15f * height + VaultCycle.Lookahead(body, settings, velocity)) armed = true;
                input.Vault = new UHPAVaultCommand { Armed = (byte)(armed ? 1 : 0), Obstacle = obstacle };
                GaitCycle.Step(ref state, body, settings, input, out _, true);
                if (state.Vault.Phase != UHPAVaultPhase.Takeoff) continue;
                captured = true;
                AssertAgreement(state.Vault, input, true, "accepted low hurdle");
                var intersecting = state.Vault;
                // Put the captured pelvis inside a tall, deep solid on its very first sampled frame.
                // This changes test geometry only; no clearance threshold is relaxed.
                intersecting.StartDepth = .5f * leg;
                intersecting.Obstacle.Depth = 100f * leg;
                intersecting.Obstacle.Height = 100f * height;
                intersecting.Obstacle.EdgePoint.y = 100f * height;
                intersecting.Obstacle.FloorHeight = -100f * height;
                AssertAgreement(intersecting, input, false, "pelvis intersects solid");
                var invalid = state.Vault;
                invalid.CrossStart = invalid.Touchdown;
                AssertAgreement(invalid, input, false, "crossing interval is empty");
                break;
            }
            Assert.That(captured, Is.True, "The ordinary test-rig run must actually capture a hurdle plan.");
        }

        private void AssertAgreement(in UHPAVaultState plan, in UHPAGaitInput input, bool expected, string context)
        {
            bool managed = GaitCycle.VaultFlightClears(plan, body, settings, input);
            bool executed = false, native = false;
            UHPATraversalPlanner.TryVaultFlight(ref executed, ref native, plan, body, settings, input, 0, int.MaxValue);
            Assert.That(executed, Is.True, context + " must execute the native entry point");
            Assert.That(managed, Is.EqualTo(expected), context + " managed verdict");
            Assert.That(native, Is.EqualTo(managed), context + " native/managed disagreement");
        }

        [Test]
        public void PerFootStateStaysWithinItsMonoCopyBudget()
        {
            // Six contacts share the gait state, including four crawl supports. The current 624-byte
            // payload stays small; duplicating the arc table here exceeded Mono's outgoing-copy limit.
            Assert.That(UnsafeUtility.SizeOf<UHPAFootGaitState>(), Is.LessThanOrEqualTo(640));
        }
    }
}
