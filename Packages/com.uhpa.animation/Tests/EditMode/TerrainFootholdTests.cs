using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class TerrainFootholdTests
    {
        private static UHPAGroundHit Hit(float x = 0f, float y = 0f, float z = 0f)
            => new UHPAGroundHit { Point = new float3(x, y, z), Normal = new float3(0, 1, 0), Valid = 1 };

        [Test]
        public void NarrowStoneScoresSupportButDoesNotAuthorizeExposedEdge()
        {
            var s = UHPAGaitSettings.Default;
            Assert.That(TerrainFoothold.SupportFraction(Hit(), Hit(z: -.1f), Hit(z: .1f), Hit(x: -.04f), default, 1f, s), Is.EqualTo(.75f));
            Assert.That(TerrainFoothold.Accept(Hit(), Hit(z: -.1f), Hit(z: .1f), Hit(x: -.04f), default, 1f, s), Is.False);
            Assert.That(TerrainFoothold.Accept(Hit(), Hit(z: -.1f), Hit(z: .1f), Hit(x: -.04f), Hit(x: .04f), 1f, s), Is.True);
        }

        [Test]
        public void LowerPlatformAndMissingCentreNeverInventSupport()
        {
            var s = UHPAGaitSettings.Default;
            Assert.That(TerrainFoothold.Accept(Hit(), Hit(), Hit(y: -.2f), Hit(), Hit(), 1f, s), Is.False);
            Assert.That(TerrainFoothold.Accept(default, Hit(), Hit(), Hit(), Hit(), 1f, s), Is.False);
            Assert.That(TerrainFoothold.Accept(Hit(), Hit(), Hit(y: .01f), Hit(), Hit(), 1f, s), Is.False,
                "Support scoring cannot waive the penetration budget.");
        }

        [Test]
        public void GentleConcavityFitsTheSoleAboveAllSamplesButDoesNotBridgeARock()
        {
            var s = UHPAGaitSettings.Default;
            var fitted = TerrainFoothold.FitPlane(Hit(), Hit(y: .004f), Hit(y: .004f), Hit(), Hit(), 1f, s);
            Assert.That(fitted.Point.y, Is.EqualTo(.004f));
            Assert.That(TerrainFoothold.Accept(fitted, Hit(y:.004f), Hit(y:.004f), Hit(), Hit(), 1f, s), Is.True);
            fitted = TerrainFoothold.FitPlane(Hit(), Hit(y: .1f), Hit(), Hit(), Hit(), 1f, s);
            Assert.That(fitted.Point.y, Is.Zero);
            Assert.That(TerrainFoothold.Accept(fitted, Hit(y:.1f), Hit(), Hit(), Hit(), 1f, s), Is.False);
        }

        [TestCase(.4f)]
        [TestCase(1f)]
        [TestCase(2f)]
        public void CandidatesScaleWithRigAndLongStepIsBounded(float scale)
        {
            var s = UHPAGaitSettings.Default;
            float3 target = new float3(0, 0, .5f * scale);
            float3 forward = new float3(0, 0, 1), right = new float3(1, 0, 0);
            Assert.That(TerrainFoothold.Candidate(1,target,0f,forward,right,scale,.2f*scale,scale,s).z,
                Is.EqualTo(.35f * scale).Within(1e-6f));
            Assert.That(TerrainFoothold.Candidate(7,target,0f,forward,right,scale,.2f*scale,scale,s).z,
                Is.EqualTo(1.2f * scale).Within(1e-6f));
            Assert.That(math.length(TerrainFoothold.Candidate(8,target,0f,forward,right,scale,.2f*scale,scale,s)), Is.Zero);
        }

        [Test]
        public void MicroSurfaceFilterIsFrameRateIndependentAndNeverSinksThroughRise()
        {
            var s = UHPAGaitSettings.Default;
            float a = .009f, b = a;
            for (int i=0;i<30;i++) a=TerrainFoothold.FilterHeight(a,0f,1f,1f/30f,s);
            for (int i=0;i<120;i++) b=TerrainFoothold.FilterHeight(b,0f,1f,1f/120f,s);
            Assert.That(a, Is.EqualTo(b).Within(1e-6f));
            Assert.That(TerrainFoothold.FilterHeight(0f,.009f,1f,1f/60f,s), Is.EqualTo(.009f));
            Assert.That(TerrainFoothold.FilterHeight(.2f,0f,1f,1f/60f,s), Is.Zero);
        }

        [Test]
        public void ProfileInitializersSupplyTerrainSettingsAndValidationRepairsInvalidValues()
        {
            var profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
            try
            {
                var s = profile.Capture();
                Assert.That(s.FootholdSupportFraction,Is.EqualTo(.75f));
                Assert.That(s.GapStepExtension,Is.EqualTo(1.2f));
                Assert.That(s.MicroTerrainFraction,Is.EqualTo(.01f));
                s.GapStepExtension=float.NaN;
                Assert.That(UHPAGaitValidation.Validate(ref s),Is.GreaterThan(0));
                Assert.That(s.GapStepExtension,Is.EqualTo(1.2f));
            }
            finally { Object.DestroyImmediate(profile); }
        }
    }
}
