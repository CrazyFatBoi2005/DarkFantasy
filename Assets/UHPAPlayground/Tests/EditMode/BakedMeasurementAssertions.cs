using System;
using NUnit.Framework;
using UHPA.Baked;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    internal static class BakedMeasurementAssertions
    {
        internal static void Body(UHPABodyData actual, HumanoidMeasurements expected)
        {
            Assert.That(actual.Height, Is.EqualTo(expected.Height).Within(1e-6f));
            Assert.That(actual.MinimumLegReach, Is.EqualTo(expected.MinimumLegReach).Within(1e-6f));
            Vector(actual.HipsReference, expected.HipsReference);
            Vector(actual.HeadReference, expected.HeadReference);
            Vector(actual.RootScaleAtBind, expected.RootScaleAtBind);
            Rotation(actual.HipsRotationInRoot, expected.HipsRotationInRoot);
            Rotation(actual.SpineRotationInRoot, expected.SpineRotationInRoot);
            Rotation(actual.HeadRotationInRoot, expected.HeadRotationInRoot);
            Limb(actual.LeftLeg, expected.LeftLeg);
            Limb(actual.RightLeg, expected.RightLeg);
            Limb(actual.LeftArm, expected.LeftArm);
            Limb(actual.RightArm, expected.RightArm);
        }

        private static void Limb(UHPALimbData actual, LimbAnatomy expected)
        {
            Assert.That(actual.UpperRole, Is.EqualTo((int)expected.UpperRole));
            Assert.That(actual.MiddleRole, Is.EqualTo((int)expected.MiddleRole));
            Assert.That(actual.EndRole, Is.EqualTo((int)expected.EndRole));
            Assert.That(actual.UpperLength, Is.EqualTo(expected.UpperLength).Within(1e-6f));
            Assert.That(actual.LowerLength, Is.EqualTo(expected.LowerLength).Within(1e-6f));
            Assert.That(actual.Reach, Is.EqualTo(expected.Reach).Within(1e-6f));
            Vector(actual.UpperReference, expected.UpperReference);
            Vector(actual.MiddleReference, expected.MiddleReference);
            Vector(actual.EndReference, expected.EndReference);
            Vector(actual.ContactReference, expected.ContactReference);
            Vector(actual.UpperAxisLocal, expected.UpperAxis);
            Vector(actual.LowerAxisLocal, expected.LowerAxis);
            Vector(actual.BendDirectionInRoot, expected.BendDirection);
            Vector(actual.SupportOffsetMetres, expected.SupportOffsetMetres);
            Rotation(actual.UpperRotationInRoot, expected.UpperRotationInRoot);
            Rotation(actual.MiddleRotationInRoot, expected.MiddleRotationInRoot);
            Rotation(actual.EndRotationInRoot, expected.EndRotationInRoot);
            Rotation(actual.EndRotationRelativeToMiddle, expected.EndRotationRelativeToMiddle);
            Limits(actual.FlexionLimitsRadians, expected.FlexionLimits);
        }

        internal static void Vector(float3 actual, Vector3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(1e-6f));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(1e-6f));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(1e-6f));
        }

        internal static void Limits(float2 actual, Vector2 degrees)
        {
            Assert.That(actual.x, Is.EqualTo(degrees.x * Mathf.Deg2Rad).Within(1e-6f));
            Assert.That(actual.y, Is.EqualTo(degrees.y * Mathf.Deg2Rad).Within(1e-6f));
        }

        internal static void Rotation(quaternion actual, Quaternion expected)
        {
            // Double precision avoids Quaternion.Angle rounding tiny copy errors to visible angles.
            double dot = (double)actual.value.x * expected.x + (double)actual.value.y * expected.y
                + (double)actual.value.z * expected.z + (double)actual.value.w * expected.w;
            double a = (double)actual.value.x * actual.value.x + (double)actual.value.y * actual.value.y
                + (double)actual.value.z * actual.value.z + (double)actual.value.w * actual.value.w;
            double b = (double)expected.x * expected.x + (double)expected.y * expected.y
                + (double)expected.z * expected.z + (double)expected.w * expected.w;
            double cosine = Math.Min(1, Math.Abs(dot) / Math.Sqrt(a * b));
            Assert.That(2 * Math.Acos(cosine) * 180 / Math.PI, Is.LessThan(1e-4));
        }
    }
}
