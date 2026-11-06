using System;
using UnityEngine;
namespace UHPA.Physics
{
    public static class PhysicsJointCalibration
    {
        public static Vector3 HingeAxis(Vector3 segmentDirection, Vector3 bendDirection)
        {
            var axis = Vector3.Cross(bendDirection, segmentDirection);
            if (axis.sqrMagnitude < 1e-10f)
                throw new ArgumentException("Segment and bend directions must define a hinge plane.");
            return axis.normalized;
        }
        public static float Flexion(Vector3 upper, Vector3 middle, Vector3 end) => Vector3.Angle(middle - upper, end - middle);
        // Unity's joint twist is connected-frame relative to body-frame: its positive coordinate is opposite a positive child Quaternion rotation.
        public static Vector3 UnityHingeAxis(Vector3 segmentDirection, Vector3 bendDirection) => -HingeAxis(segmentDirection, bendDirection);
        public static Vector2 RelativeLimits(Vector2 absoluteLimits, float referenceFlexion) =>
            new Vector2(absoluteLimits.x - referenceFlexion, absoluteLimits.y - referenceFlexion);
    }
}
