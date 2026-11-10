using System.Reflection;
using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleSupportOwnershipTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;
        private static readonly MethodInfo ToeOff = typeof(GaitCycle).GetMethod("ObstacleSupportToeOff", BindingFlags.Static | BindingFlags.NonPublic);
        [SetUp] public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body; settings = UHPAGaitSettings.Default;
        }
        [TearDown] public void TearDown() { baked?.Dispose(); rig?.Dispose(); }

        [TestCase(false)] [TestCase(true)]
        public void StaleMovingPhaseCannotTriggerEarlyToeOffBeforeTheMeasuredApproach(bool stale)
        {
            float L = body.MinimumLegReach;
            var span = new UHPAObstacleSpan { Valid = 1, Near = float3.zero, Far = new float3(0f, 0f, .2f * L), Height = .3f * L };
            var support = new UHPAFootGaitState { Planted = 1, ContactPosition = new float3(-.15f, 0f, -.5f * L) };
            var moving = new UHPAFootGaitState { Obstacle = span, SwingProgress = .8f,
                LiftoffPoint = new float3(.15f, 0f, -.6f * L), LandingTarget = new float3(.15f, 0f, .5f * L) };
            var plan = new UHPAObstaclePairPlan { Valid = 1, Takeoff = moving.LiftoffPoint,
                Landing = moving.LandingTarget, SupportPosition = support.ContactPosition, Near = span.Near, Far = span.Far,
                Height = span.Height };
            if (stale) moving.LiftoffPoint.z -= .1f * L;
            var state = new UHPAGaitState { LeftFoot = support, RightFoot = moving,
                RightObstacleCurve = new UHPAObstacleSwingCurve { PairPlan = plan } };
            var input = new UHPAGaitInput { RootPosition = new float3(0f, 0f, -2f * L) };
            float actual = (float)ToeOff.Invoke(null, new object[] { support, body.LeftLeg, state, body, settings, input });
            if (stale) Assert.That(actual, Is.EqualTo(0f), "Only measured approach may request toe-off after transfer ownership is lost.");
            else Assert.That(actual, Is.LessThan(0f), "The admitted airborne limb may coordinate its planted support before the root reaches the face.");
        }

        // Change only one ownership key while retaining a numerically valid cached plan.
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void OnlyTheAdmittedTransferCanFlattenItsLeadSupport(int mismatch)
        {
            var span = new UHPAObstacleSpan { Valid = 1, Near = float3.zero, Far = new float3(0f, 0f, .2f), Height = .3f };
            var support = new UHPAFootGaitState { Planted = 1, ContactPosition = new float3(-.15f, 0f, .5f) };
            var moving = new UHPAFootGaitState { Obstacle = span, SwingProgress = .1f,
                LiftoffPoint = new float3(.15f, 0f, -.5f), LandingTarget = new float3(.15f, 0f, .7f) };
            var plan = new UHPAObstaclePairPlan { Valid = 1, Takeoff = moving.LiftoffPoint,
                Landing = moving.LandingTarget, SupportPosition = support.ContactPosition,
                Near = span.Near, Far = span.Far, StartProgress = 0f, SupportRoll = .2f };
            if (mismatch == 1) moving.LiftoffPoint.z -= .1f;
            if (mismatch == 2) moving.LandingTarget.z += .1f;
            if (mismatch == 3) support.ContactPosition.z += .1f;
            if (mismatch == 4) moving.Obstacle = default;
            var state = new UHPAGaitState { LeftFoot = support, RightFoot = moving,
                RightObstacleCurve = new UHPAObstacleSwingCurve { PairPlan = plan } };
            float actual = (float)ToeOff.Invoke(null, new object[] { support, body.LeftLeg, state, body, settings, default(UHPAGaitInput) });
            if (mismatch == 0)
                Assert.That(actual, Is.InRange(0f, plan.SupportRoll), "A matching airborne transfer retains a controlled heel-strike flattening.");
            else
                Assert.That(actual, Is.EqualTo(float.MaxValue), "A previous step must not command this support's roll.");
        }
    }
}
