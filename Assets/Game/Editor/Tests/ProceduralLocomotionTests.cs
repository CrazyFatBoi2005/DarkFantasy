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
        public void RigMetrics_HipsHeightForReachKeepsAStridingFootInsideTheChain()
        {
            RigMetrics m = Zombie();
            float halfStride = m.Scaled(0.7f) * 0.5f;   // spec 12: strideFactor 0.7, foot plants half a stride ahead

            float hips = m.HipsHeightForReach(halfStride);
            float span = hips - m.HipToJointDrop - m.AnkleHeight;
            float distance = Mathf.Sqrt(span * span + halfStride * halfStride);

            Assert.That(
                distance,
                Is.LessThanOrEqualTo(m.ReachLimit + 1e-5f),
                "The whole point of the metric: at this hips height the planted foot is still reachable.");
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
    }
}
