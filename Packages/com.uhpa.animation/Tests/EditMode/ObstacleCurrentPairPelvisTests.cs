using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleCurrentPairPelvisTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;

        [SetUp] public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body;
            settings = UHPAGaitSettings.Default;
        }

        [TearDown] public void TearDown() { baked?.Dispose(); rig?.Dispose(); }

        private float3 Ideal(in UHPAObstaclePairPlan plan, quaternion pelvisRotation, float3 a, float3 b)
        {
            bool feasible = ObstaclePairGeometry.TryHighestPelvis(a, b,
                math.mul(plan.Rotation, math.mul(pelvisRotation, body.LeftLeg.UpperReference - body.HipsReference)),
                math.mul(plan.Rotation, math.mul(pelvisRotation, body.RightLeg.UpperReference - body.HipsReference)),
                (body.LeftLeg.UpperLength + body.LeftLeg.LowerLength) * settings.LegExtensionLimit,
                (body.RightLeg.UpperLength + body.RightLeg.LowerLength) * settings.LegExtensionLimit,
                out float3 result);
            Assert.That(feasible, Is.True);
            return result;
        }

        private float3 WorldPelvis(in UHPAObstaclePairPlan plan, float progress, quaternion pelvisRotation,
            float3 a, float3 b, float3 root)
        {
            float3 offset = GaitCycle.ObstaclePairReachHeight(plan, progress, new float3(0f, -.1f, 0f),
                pelvisRotation, a, body.LeftLeg, b, body.RightLeg, root, body, settings);
            return root + math.mul(plan.Rotation, body.HipsReference + offset);
        }

        [Test]
        public void WorldAnchoredAnklesDeterminePelvisAfterActorRootLagsOrAdvances()
        {
            var plan = new UHPAObstaclePairPlan { Valid = 1, Rotation = quaternion.RotateY(.6f), StartProgress = .2f };
            float3 a = new float3(-.16f, .13f, -.3f), b = new float3(.16f, .2f, .5f);
            float3 expected = Ideal(plan, quaternion.identity, a, b);
            foreach (float z in new[] { -2f, 0f, 3f })
            {
                float3 actual = WorldPelvis(plan, 1f, quaternion.identity, a, b, new float3(.4f, 0f, z));
                Assert.That(math.distance(actual, expected), Is.LessThan(2e-6f),
                    "Actor-root lag must not lower or move the support-defined world pelvis.");
            }
        }

        [Test]
        public void AcceptedEndpointReproducesCommonPelvisWithRotatedHipOffsets()
        {
            var plan = new UHPAObstaclePairPlan { Valid = 1, Rotation = quaternion.RotateY(-.8f), StartProgress = .35f,
                StartPelvisError = new float3(.07f, -.1f, -.03f) };
            quaternion pelvisRotation = quaternion.EulerXYZ(.12f, .17f, -.08f);
            float3 a = new float3(-.16f, .13f, -.3f), b = new float3(.16f, .2f, .5f);
            float3 expected = Ideal(plan, pelvisRotation, a, b);
            float3 actual = WorldPelvis(plan, 1f, pelvisRotation, a, b, new float3(1f, 0f, -1f));
            Assert.That(math.distance(actual, expected), Is.LessThan(2e-6f));
            AssertReachable(plan, pelvisRotation, actual, a, b);
        }

        [Test]
        public void FeasibleCapturedPoseIsPreservedAtStartOfLateReplan()
        {
            var plan = new UHPAObstaclePairPlan { Valid = 1, Rotation = quaternion.RotateY(.4f), StartProgress = .7f };
            quaternion pelvisRotation = quaternion.EulerXYZ(.08f, -.12f, .04f);
            float3 a = new float3(-.16f, .13f, -.3f), b = new float3(.16f, .2f, .5f);
            float3 expected = Ideal(plan, pelvisRotation, a, b) - new float3(0f, .04f, 0f);
            AssertReachable(plan, pelvisRotation, expected, a, b);
            plan.StartPelvisError = math.mul(math.inverse(plan.Rotation), expected - Ideal(plan, pelvisRotation, a, b));
            float3 actual = WorldPelvis(plan, plan.StartProgress, pelvisRotation, a, b, new float3(.2f, 0f, -.8f));
            Assert.That(math.distance(actual, expected), Is.LessThan(2e-6f),
                "A feasible current pose must not jump to the highest point when a late plan is accepted.");
        }

        private void AssertReachable(in UHPAObstaclePairPlan plan, quaternion pelvisRotation,
            float3 pelvis, float3 a, float3 b)
        {
            float3 hipA = pelvis + math.mul(plan.Rotation, math.mul(pelvisRotation, body.LeftLeg.UpperReference - body.HipsReference));
            float3 hipB = pelvis + math.mul(plan.Rotation, math.mul(pelvisRotation, body.RightLeg.UpperReference - body.HipsReference));
            Assert.That(math.distance(hipA, a), Is.LessThanOrEqualTo((body.LeftLeg.UpperLength + body.LeftLeg.LowerLength) * settings.LegExtensionLimit + 2e-6f));
            Assert.That(math.distance(hipB, b), Is.LessThanOrEqualTo((body.RightLeg.UpperLength + body.RightLeg.LowerLength) * settings.LegExtensionLimit + 2e-6f));
        }
    }
}
