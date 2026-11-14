using System;

namespace DarkFantasy.UI
{
    public static class EquipmentCameraMath
    {
        private const double Radians = Math.PI / 180.0;
        public static float DistanceToFit(float halfWidth, float halfHeight, float halfDepth,
            float verticalFov, float aspect, float centerFraction, float margin)
        {
            double fov = Math.Max(10, Math.Min(100, verticalFov));
            double tangent = Math.Tan(fov * Radians * .5);
            double height = Math.Max(.05, halfHeight);
            double width = Math.Max(.05, halfWidth) / Math.Max(.1, aspect * centerFraction);
            return (float)(Math.Max(height, width) * Math.Max(1, margin) / tangent + Math.Max(0, halfDepth));
        }
        public static float FovToFit(float halfWidth, float halfHeight, float halfDepth, float distance,
            float aspect, float centerFraction, float margin, float minimum, float maximum)
        {
            double size = Math.Max(Math.Max(.05, halfHeight), Math.Max(.05, halfWidth) / Math.Max(.1, aspect * centerFraction));
            double depth = Math.Max(.05, distance - Math.Max(0, halfDepth));
            double degrees = 2 * Math.Atan(size * Math.Max(1, margin) / depth) / Radians;
            return (float)Math.Max(minimum, Math.Min(maximum, degrees));
        }
    }
}
