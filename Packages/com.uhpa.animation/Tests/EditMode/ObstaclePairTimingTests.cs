using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstaclePairTimingTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;
        [SetUp] public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body; settings = UHPAGaitSettings.Default;
        }
        [TearDown] public void TearDown() { baked?.Dispose(); rig?.Dispose(); }
        private UHPAObstaclePairPlan Plan(bool trail, float start = .2f, float direction = 1f)
        {
            float L = body.MinimumLegReach;
            return new UHPAObstaclePairPlan { Valid = 1, StartProgress = start,
                Near = float3.zero, Far = new float3(0f,0f,direction * .25f * L), Height = .5f * L,
                SupportPosition = new float3(0f,0f,direction * (trail ? L : -L)),
                StartPelvis = new float3(-.02f,-.08f,0f), EndPelvis = new float3(.02f,-.03f,0f) };
        }
        [TestCase(1f)] [TestCase(-1f)]
        public void TrailBodyKeepsTravellingLinearlyThroughTheWholeTransfer(float direction)
        {
            var lead = Plan(false, .2f, direction); var trail = Plan(true, .2f, direction);
            float peak = .2f + .8f * settings.SwingPeak;
            // The body used to finish its travel by the clearance peak and stand still for the rest of
            // the swing; now trail and lead progress at the same constant rate and finish at touchdown.
            Assert.That(GaitCycle.ObstacleRootProgress(trail, peak, settings.SwingPeak), Is.EqualTo(settings.SwingPeak).Within(1e-6f));
            Assert.That(GaitCycle.ObstacleRootProgress(lead, peak, settings.SwingPeak), Is.EqualTo(settings.SwingPeak).Within(1e-6f));
            float previous = 0f;
            for (int i = 0; i <= 100; i++)
            {
                float u = math.lerp(.2f, 1f, i / 100f);
                float value = GaitCycle.ObstacleRootProgress(trail, u, settings.SwingPeak);
                Assert.That(value, Is.EqualTo(i / 100f).Within(1e-5f));
                Assert.That(value, Is.GreaterThanOrEqualTo(previous)); previous = value;
            }
        }
        [Test]
        public void LatePlanBeginsAtItsCapturedPoseAndNeverMovesRootBackward()
        {
            var plan = Plan(true, .7f);
            Assert.That(GaitCycle.ObstacleRootProgress(plan, .7f, settings.SwingPeak), Is.Zero);
            Assert.That(math.distance(GaitCycle.ObstaclePairOffset(plan, .7f, body, settings), plan.StartPelvis), Is.LessThan(1e-6f));
            float previous = 0f;
            for (int i = 0; i <= 1000; i++)
            {
                float value = GaitCycle.ObstacleRootProgress(plan, math.lerp(.7f, 1f, i / 1000f), settings.SwingPeak);
                Assert.That(value, Is.InRange(previous - 2e-6f, 1f + 2e-6f)); previous = value;
            }
        }
        [Test]
        public void AnticipatoryRisePreservesBothDoubleSupportEndpointsAndItsBodyScaledBudget()
        {
            var plan = Plan(false);
            Assert.That(math.distance(GaitCycle.ObstaclePairOffset(plan, plan.StartProgress, body, settings), plan.StartPelvis), Is.LessThan(1e-6f));
            Assert.That(math.distance(GaitCycle.ObstaclePairOffset(plan, 1f, body, settings), plan.EndPelvis), Is.LessThan(1e-6f));
            float budget = settings.ObstaclePelvisRiseFraction * body.MinimumLegReach;
            float ceiling = math.max(plan.StartPelvis.y, plan.EndPelvis.y) + budget;
            for (int i = 0; i <= 1000; i++)
            {
                float3 value = GaitCycle.ObstaclePairOffset(plan, math.lerp(plan.StartProgress, 1f, i / 1000f), body, settings);
                Assert.That(value.y, Is.LessThanOrEqualTo(ceiling + 2e-6f));
                Assert.That(value.x, Is.InRange(plan.StartPelvis.x - 2e-6f, plan.EndPelvis.x + 2e-6f));
            }
        }
        [Test]
        public void HalfHeightObstacleReceivesHalfTheAnticipatoryRiseAndFlatGroundReceivesNone()
        {
            var full = Plan(false); full.StartPelvis = full.EndPelvis = new float3(0f,-.04f,0f);
            full.Height = settings.StepOverFraction * body.MinimumLegReach;
            var half = full; half.Height *= .5f;
            var flat = full; flat.Height = 0f;
            float peak = full.StartProgress + (1f-full.StartProgress)*settings.SwingPeak;
            float rise = GaitCycle.ObstaclePairOffset(full, peak, body, settings).y-full.EndPelvis.y;
            float halfRise = GaitCycle.ObstaclePairOffset(half, peak, body, settings).y-half.EndPelvis.y;
            Assert.That(rise, Is.EqualTo(settings.ObstaclePelvisRiseFraction*body.MinimumLegReach).Within(1e-6f));
            Assert.That(halfRise, Is.EqualTo(rise*.5f).Within(1e-6f));
            Assert.That(GaitCycle.ObstaclePairOffset(flat, peak, body, settings).y, Is.EqualTo(flat.EndPelvis.y).Within(1e-6f));
        }
        [Test]
        public void EarlyTrailRootClockHasTheExpectedFiniteMaximumSpeedBudget()
        {
            var plan = Plan(true, 0f);
            float bound = 1.875f/settings.SwingPeak;
            const float dt=.0001f;
            for (int i=0;i<10000;i++)
            {
                float u=i*dt;
                float speed=(GaitCycle.ObstacleRootProgress(plan,u+dt,settings.SwingPeak)
                    -GaitCycle.ObstacleRootProgress(plan,u,settings.SwingPeak))/dt;
                Assert.That(speed, Is.InRange(-.02f,bound+.02f));
            }
        }
    }
}
