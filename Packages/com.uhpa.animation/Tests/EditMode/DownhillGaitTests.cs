using NUnit.Framework;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class DownhillGaitTests
    {
        private static float3 Normal(float degrees)
            => new float3(0, math.cos(math.radians(degrees)), -math.sin(math.radians(degrees)));

        [TestCase(-30f)]
        [TestCase(-20f)]
        public void SteepDownhillRestrictsRunning(float grade)
        {
            byte limited = 0;
            Assert.That(DownhillGait.RestrictsRunning(ref limited, new float3(0, 0, 2), Normal(grade),
                UHPAGaitSettings.Default), Is.True);
        }

        [Test]
        public void GradeFollowsTravelRatherThanFacingOrSlopeMagnitude()
        {
            float3 n = Normal(30f);
            Assert.That(DownhillGait.GradeDegrees(new float3(0, 0, 2), n), Is.EqualTo(30f).Within(1e-4f));
            Assert.That(DownhillGait.GradeDegrees(new float3(0, 0, -2), n), Is.EqualTo(-30f).Within(1e-4f));
            Assert.That(DownhillGait.GradeDegrees(new float3(2, 0, 0), n), Is.Zero.Within(1e-4f));
        }

        [Test]
        public void NoisyGradeKeepsWalkingUntilThreeDegreeRecovery()
        {
            var settings = UHPAGaitSettings.Default;
            var velocity = new float3(0, 0, 2);
            byte limited = 0;
            Assert.That(DownhillGait.RestrictsRunning(ref limited, velocity, Normal(-14.9f), settings), Is.False);
            Assert.That(DownhillGait.RestrictsRunning(ref limited, velocity, Normal(-15.1f), settings), Is.True);
            foreach (float grade in new[] { -14.9f, -15.1f, -14f, -12.1f })
                Assert.That(DownhillGait.RestrictsRunning(ref limited, velocity, Normal(grade), settings), Is.True);
            Assert.That(DownhillGait.RestrictsRunning(ref limited, velocity, Normal(-11.9f), settings), Is.False);
        }

        [Test]
        public void StationaryPausePreservesRestrictionAndReversingUphillReleasesIt()
        {
            var settings = UHPAGaitSettings.Default;
            var normal = Normal(-30f);
            byte limited = 0;
            Assert.That(DownhillGait.RestrictsRunning(ref limited, new float3(0, 0, 2), normal, settings), Is.True);
            Assert.That(DownhillGait.RestrictsRunning(ref limited, float3.zero, normal, settings), Is.True);
            Assert.That(DownhillGait.RestrictsRunning(ref limited, new float3(0, 0, -2), normal, settings), Is.False);
        }

        [Test]
        public void ProfileCarriesPolicyAndCustomThresholdsAreRespected()
        {
            var profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
            try
            {
                var settings = profile.Capture();
                Assert.That(settings.DownhillRunLimitDegrees, Is.EqualTo(15f));
                Assert.That(settings.DownhillRunHysteresisDegrees, Is.EqualTo(3f));
                settings.DownhillRunLimitDegrees = 25f;
                byte limited = 0;
                Assert.That(DownhillGait.RestrictsRunning(ref limited, new float3(0, 0, 2), Normal(-20f), settings), Is.False);
                Assert.That(DownhillGait.RestrictsRunning(ref limited, new float3(0, 0, 2), Normal(-30f), settings), Is.True);
            }
            finally { Object.DestroyImmediate(profile); }
        }
    }
}
