using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Covers every stateless piece of the procedural locomotion rig. Nothing here touches a
    /// scene: the maths is deliberately separated from the MonoBehaviours so it can be run
    /// without an Animator, exactly like MovementSpeedTests does for the controller.
    /// </summary>
    public class ProceduralLocomotionTests
    {
        /// <summary>Measured off zombie-rigged.fbx on 2026-07-27. Used so the derived
        /// values in these tests read against a real character, not invented numbers.</summary>
        private static RigMetrics Zombie()
        {
            return new RigMetrics
            {
                Height = 1.8115f,
                LegLength = 0.5191f,
                Thigh = 0.3242f,
                Shin = 0.1391f,
                StanceWidth = 0.3640f,
                AnkleHeight = 0.0605f,
                HipToJointDrop = -0.0030f,
                RootToSole = 0.9264f,
                ArmLength = 0.5009f,
                HeadSize = 0.6910f,
                TorsoLength = 0.6021f,
            };
        }

        [Test]
        public void RigMetrics_LegChainIsThighPlusShin()
        {
            Assert.That(Zombie().LegChain, Is.EqualTo(0.4633f).Within(1e-4f));
        }

        [Test]
        public void RigMetrics_ReachLimitComesFromTheChainNotTheHipHeight()
        {
            RigMetrics m = Zombie();

            Assert.That(m.ReachLimit, Is.EqualTo(0.98f * m.LegChain).Within(1e-5f));
            Assert.That(
                m.ReachLimit,
                Is.LessThan(m.LegLength),
                "The knee sits low on this rig: the bone chain is shorter than hip height, " +
                "so using LegLength as the reach limit would ask for a pose the leg cannot hit.");
        }

        [Test]
        public void RigMetrics_HipToJointDropReconcilesHipHeightWithTheChain()
        {
            RigMetrics m = Zombie();

            Assert.That(m.IkRootHeight, Is.EqualTo(m.LegLength - m.HipToJointDrop).Within(1e-6f));
            Assert.That(m.RestLegSpan, Is.EqualTo(m.LegLength - m.HipToJointDrop - m.AnkleHeight).Within(1e-6f));

            Assert.That(
                m.RestLegSpan,
                Is.GreaterThan(m.ReachLimit),
                "LegLength is measured Hips-to-sole while the chain starts at the UpperLeg joint. " +
                "On this rig the joints sit level with the pelvis, so standing the hips at LegLength " +
                "asks the chain to span more than it has even with zero stride. Anything computing a " +
                "rest height must go through HipsHeightForReach, not LegLength.");
        }

        [Test]
        public void RigMetrics_HipsHeightForReachKeepsAStridingFootInsideTheChainForTheWholeStance()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);              // spec 12: strideFactor 0.7
            float plantAhead = stride * 0.5f;           // spec 12: the foot plants half a stride ahead of the hips

            // The reach-critical instant is the end of stance, not the plant. A planted foot
            // holds a world position while the hips walk away from it, so its offset only comes
            // back to a mirror image of the plant because the trigger period agrees with the
            // plant offset: a step every half stride, two feet alternating, so a given foot
            // holds for exactly one stride of travel. Feed StridePhase the stride itself and
            // that becomes two strides, the foot ends up 1.5 strides behind, and no hips height
            // exists that keeps it reachable.
            float travelWhilePlanted = StridePhase.StepInterval(stride) * StridePhase.StepsPerStride;
            float offsetAtLiftOff = plantAhead - travelWhilePlanted;

            Assert.That(
                offsetAtLiftOff,
                Is.EqualTo(-plantAhead).Within(1e-5f),
                "Plant and lift-off must be mirror images, otherwise one end of the stance sits " +
                "further out than the hips height was ever solved for.");

            float hips = m.HipsHeightForReach(plantAhead);
            float span = hips - m.HipToJointDrop - m.AnkleHeight;

            for (int i = 0; i <= 20; i++)
            {
                float offset = Mathf.Lerp(plantAhead, offsetAtLiftOff, i / 20f);
                float distance = Mathf.Sqrt(span * span + offset * offset);

                Assert.That(
                    distance,
                    Is.LessThanOrEqualTo(m.ReachLimit + 1e-5f),
                    "The whole point of the metric: the foot stays reachable for the whole stance. " +
                    "Fore-aft offset " + offset + " is outside the chain at this hips height.");
            }

            Assert.That(
                hips,
                Is.LessThan(m.LegLength),
                "The pelvis has to stand lower than LegLength for the stride to be reachable at all.");
        }

        [Test]
        public void RigMetrics_HipsHeightForReachClampsInsteadOfGoingNaN()
        {
            RigMetrics m = Zombie();

            float impossible = m.HipsHeightForReach(m.LegChain * 10f);

            Assert.That(float.IsNaN(impossible), Is.False, "A negative square root must not escape.");
            Assert.That(
                impossible,
                Is.EqualTo(m.AnkleHeight + m.HipToJointDrop).Within(1e-6f),
                "Past the chain the best the hips can do is sit level with the target.");
        }

        [Test]
        public void RigMetrics_FactorsScaleWithTheRig()
        {
            RigMetrics m = Zombie();

            Assert.That(m.Scaled(0.7f), Is.EqualTo(0.7f * m.LegLength).Within(1e-5f));

            RigMetrics twice = m;
            twice.LegLength = m.LegLength * 2f;
            Assert.That(
                twice.Scaled(0.7f),
                Is.EqualTo(2f * m.Scaled(0.7f)).Within(1e-5f),
                "Doubling the rig must double every derived length without touching the factor.");
        }

        [Test]
        public void StridePhase_AStepIsHalfAStrideSoEachFootHoldsForExactlyOne()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);
            float interval = StridePhase.StepInterval(stride);

            Assert.That(
                interval,
                Is.EqualTo(stride * 0.5f).Within(1e-6f),
                "A stride is the full cycle and holds one step per foot.");

            bool step;
            int steps = 0;
            float accum = 0f;
            for (int i = 0; i < 4; i++)          // quarters of a stride: exact in binary floats
            {
                accum = StridePhase.Advance(accum, stride / 4f, interval, out step);
                if (step)
                {
                    steps++;
                }
            }

            Assert.That(
                steps,
                Is.EqualTo(StridePhase.StepsPerStride),
                "One stride of travel is two footfalls. Trigger once per stride instead and a " +
                "given foot only re-plants every second stride, dragging it a stride and a half " +
                "behind the hips — past the reach limit, where TwoBoneIk straightens and the " +
                "foot slides off its world target.");
        }

        [Test]
        public void StridePhase_TriggersExactlyAtTheStepInterval()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.3f, 0.5f, out step);
            Assert.That(step, Is.False);
            Assert.That(accum, Is.EqualTo(0.3f).Within(1e-5f));

            accum = StridePhase.Advance(accum, 0.2f, 0.5f, out step);
            Assert.That(step, Is.True, "Reaching the step interval exactly must fire the step.");
            Assert.That(accum, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void StridePhase_CarriesTheRemainder()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.8f, 0.5f, out step);

            Assert.That(step, Is.True);
            Assert.That(
                accum,
                Is.EqualTo(0.3f).Within(1e-5f),
                "Dropping the remainder would make fast movement drift out of phase.");
        }

        [Test]
        public void StridePhase_TurningInPlaceStillSteps()
        {
            RigMetrics m = Zombie();
            float yawRate = 180f * Mathf.Deg2Rad;      // half a turn per second
            float displacement = yawRate * 0.5f * (m.StanceWidth * 0.5f);

            // Initialised because the loop condition reads it before the first Advance call:
            // C# definite-assignment does not accept an `out` write from inside the body there.
            bool step = false;
            float accum = 0f;
            for (int i = 0; i < 60 && !step; i++)
            {
                accum = StridePhase.Advance(
                    accum, displacement / 60f * 2f, StridePhase.StepInterval(m.Scaled(0.7f)), out step);
            }

            Assert.That(step, Is.True, "Spinning on the spot must eventually trigger a step.");
        }

        [Test]
        public void StridePhase_ZeroStepIntervalNeverSteps()
        {
            bool step;
            StridePhase.Advance(5f, 5f, 0f, out step);
            Assert.That(step, Is.False, "A zero stride must not divide by zero or spin the planner.");
        }

        [Test]
        public void TwoBoneIk_ReachableTargetIsHitExactly()
        {
            RigMetrics m = Zombie();
            var root = new Vector3(0f, m.LegLength, 0f);
            var target = new Vector3(0.1f, m.LegLength - m.ReachLimit * 0.9f, 0.1f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(Vector3.Distance(end, target), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f), "Thigh must not stretch.");
            Assert.That(Vector3.Distance(mid, end), Is.EqualTo(m.Shin).Within(1e-3f), "Shin must not stretch.");
        }

        [Test]
        public void TwoBoneIk_UnreachableTargetStraightensInsteadOfStretching()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;
            var target = new Vector3(0f, -(m.LegChain * 3f), 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(
                Vector3.Distance(root, end),
                Is.EqualTo(m.LegChain).Within(1e-3f),
                "Out of range the leg extends to its full chain and stops — it must never stretch.");
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f));
        }

        [Test]
        public void TwoBoneIk_DegenerateTargetProducesNoNaN()
        {
            RigMetrics m = Zombie();

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, Vector3.zero, Vector3.forward, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False);
            Assert.That(float.IsNaN(end.x) || float.IsNaN(end.y) || float.IsNaN(end.z), Is.False);
        }

        [Test]
        public void TwoBoneIk_BendDirectionParallelToTheLegDoesNotProduceNaN()
        {
            RigMetrics m = Zombie();
            var target = new Vector3(0f, -m.LegChain * 0.5f, 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, target, Vector3.down, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False,
                "A pole vector parallel to the limb is a degenerate cross product and must be handled.");
        }
    }
}
