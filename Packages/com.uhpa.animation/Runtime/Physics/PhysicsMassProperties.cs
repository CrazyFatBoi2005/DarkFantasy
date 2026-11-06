using System;
using UnityEngine;

namespace UHPA.Physics
{
    public static class PhysicsMassProperties
    {
        public static Vector3 Sphere(float mass, float radius)
        {
            Validate(mass, radius);
            return Vector3.one * (.4f * mass * radius * radius);
        }
        public static Vector3 Capsule(float mass, float radius, float cylinderLength)
        {
            Validate(mass, radius);
            if (cylinderLength < 0 || float.IsNaN(cylinderLength) || float.IsInfinity(cylinderLength))
                throw new ArgumentOutOfRangeException(nameof(cylinderLength));
            float cylinderVolume = Mathf.PI * radius * radius * cylinderLength;
            float capsVolume = 4f / 3f * Mathf.PI * radius * radius * radius;
            float cylinderMass = mass * cylinderVolume / (cylinderVolume + capsVolume);
            float capsMass = mass - cylinderMass;
            float axial = (.5f * cylinderMass + .4f * capsMass) * radius * radius;
            float transverse = cylinderMass * (3 * radius * radius + cylinderLength * cylinderLength) / 12 +
                capsMass * (.4f * radius * radius + .25f * cylinderLength * cylinderLength + .375f * cylinderLength * radius);
            return new Vector3(transverse, axial, transverse);
        }
        private static void Validate(float mass, float radius)
        {
            if (mass <= 0 || radius <= 0 || float.IsNaN(mass) || float.IsNaN(radius) || float.IsInfinity(mass) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(mass), "Mass and radius must be positive finite metric values.");
        }
    }
}
