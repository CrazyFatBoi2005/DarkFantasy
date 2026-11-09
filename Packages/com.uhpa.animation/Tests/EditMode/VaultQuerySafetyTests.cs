using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class VaultQuerySafetyTests
    {
        [Test]
        public void ProfileSuppliesQueryLimitsAndReach()
        {
            var profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
            using var rig = new HumanoidTestRig();
            using var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            try
            {
                var settings = profile.Capture();
                Assert.That(settings.VaultMaximumHeightFraction, Is.GreaterThan(0f));
                Assert.That(settings.VaultMaximumDepthFraction, Is.GreaterThan(0f));
                var input = new UHPAVaultQueryInput { RootRotation = quaternion.identity, Velocity = new float3(0, 0, 3) };
                settings.VaultLookaheadSeconds = 1f;
                var ray = UHPAVaultQuery.FaceRay(baked.Body, settings, input, 0);
                // Perception includes the final support contacts needed to brake for a high obstacle.
                float brakingReach = .5f * settings.VaultSlowApproachSteps * 3f / settings.RunFrequencyMin;
                Assert.That(ray.Length, Is.EqualTo(settings.VaultLookaheadHeightFraction * baked.Body.Height
                    + 3f + brakingReach).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(profile); }
        }

        [Test]
        public void QueryRejectsNonFiniteGeometry()
        {
            var input = new UHPAVaultQueryInput { Grounded = 1, RootRotation = quaternion.identity };
            var hits = new UHPAMantleFaceHits
            {
                Ray0 = new UHPAMantleHit { Valid = 1, Point = new float3(0, float.NaN, 1), Normal = new float3(0, 0, -1) }
            };
            var result = UHPAVaultQuery.Evaluate(default, UHPAGaitSettings.Default, input, hits, default);
            Assert.That(result.Allowed, Is.Zero);
            Assert.That(result.Reason, Is.EqualTo(UHPAVaultReason.InvalidInput));
        }
    }
}
