using UnityEngine;
namespace UHPA.Solvers
{
    public readonly struct JointFrame
    {
        public Quaternion UpperRotation
        {
            get;
        }
        public Quaternion LowerRotation
        {
            get;
        }
        public Vector3 UpperAxis
        {
            get;
        }
        public Vector3 LowerAxis
        {
            get;
        }
        public JointFrame(Quaternion upper, Quaternion lower, Vector3 upperLocalAxis, Vector3 lowerLocalAxis)
        {
            UpperRotation = upper;
            LowerRotation = lower;
            UpperAxis = upperLocalAxis;
            LowerAxis = lowerLocalAxis;
        }
    }
    public readonly struct LimbGeometry
    {
        public Vector3 Root
        {
            get;
        }
        public float UpperLength
        {
            get;
        }
        public float LowerLength
        {
            get;
        }
        public JointFrame Frame
        {
            get;
        }
        public Vector2 FlexionLimits
        {
            get;
        }
        public LimbGeometry(Vector3 root, float upper, float lower, JointFrame frame, Vector2 limits)
        {
            Root = root;
            UpperLength = upper;
            LowerLength = lower;
            Frame = frame;
            FlexionLimits = limits;
        }
    }
    public readonly struct LimbTarget
    {
        public Vector3 Position
        {
            get;
        }
        public Vector3 BendDirection
        {
            get;
        }
        public Quaternion Rotation
        {
            get;
        }
        public LimbTarget(Vector3 position, Vector3 bendDirection, Quaternion rotation)
        {
            Position = position;
            BendDirection = bendDirection;
            Rotation = rotation;
        }
    }
    public readonly struct LimbSolution
    {
        public Vector3 Root
        {
            get;
        }
        public Vector3 Joint
        {
            get;
        }
        public Vector3 End
        {
            get;
        }
        public Quaternion UpperRotation
        {
            get;
        }
        public Quaternion LowerRotation
        {
            get;
        }
        public Quaternion EndRotation
        {
            get;
        }
        public float Error
        {
            get;
        }
        public bool Unreachable
        {
            get;
        }
        public LimbSolution(Vector3 root, Vector3 joint, Vector3 end, Quaternion upper, Quaternion lower, Quaternion terminal, float error, bool unreachable)
        {
            Root = root;
            Joint = joint;
            End = end;
            UpperRotation = upper;
            LowerRotation = lower;
            EndRotation = terminal;
            Error = error;
            Unreachable = unreachable;
        }
    }
}
