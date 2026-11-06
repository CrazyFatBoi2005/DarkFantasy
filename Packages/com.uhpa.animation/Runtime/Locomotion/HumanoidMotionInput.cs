using System;
using UHPA.Body;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Locomotion
{
    public readonly struct HumanoidMotionInput
    {
        public Pose RootPose { get; }
        public Vector3 Velocity { get; }
        public Vector3 PlanarVelocity { get; }
        public float YawRate { get; }
        public float WorldYawRate { get; }
        public SupportTransport Transport { get; }
        public Pose GroundPose { get; }
        public Vector3 GroundNormal { get; }
        public BodyState State { get; }
        public bool Running { get; }
        public HumanoidMotionInput(Pose rootPose, Vector3 actualVelocity, float actualYawRate, Pose groundPose, Vector3 groundNormal, BodyState state, bool running = false, SupportTransport transport = default)
        {
            if (!GaitMath.Finite(rootPose.position) || !GaitMath.Finite(groundPose.position) || !GaitMath.Finite(actualVelocity) || !GaitMath.Finite(actualYawRate) || !GaitMath.Finite(groundNormal) || !SupportMath.TryUnit(groundNormal,out var unitNormal))
                throw new ArgumentException("Motion poses, velocity and ground normal must be finite; normal cannot be zero.");
            RootPose = new Pose(rootPose.position, GaitMath.Unit(rootPose.rotation));
            GroundPose = new Pose(groundPose.position, GaitMath.Unit(groundPose.rotation));
            GroundNormal = unitNormal;
            Velocity = actualVelocity;
            var relative=actualVelocity-transport.Velocity;var relativeYaw=actualYawRate-transport.YawRate;
            var planar=Vector3.ProjectOnPlane(relative,GroundNormal);
            if(!GaitMath.Finite(relative)||!GaitMath.Finite(relativeYaw)||!GaitMath.Finite(planar))throw new ArgumentException("Relative motion overflowed its finite range.");
            PlanarVelocity=planar;YawRate=relativeYaw;WorldYawRate=actualYawRate;Transport=transport;
            State = state;
            Running = running;
        }
    }
    internal static class GaitMath
    {
        public static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        public static Quaternion Unit(Quaternion q)
        {
            if(!SupportMath.TryUnit(q,out var unit))throw new ArgumentException("A finite nonzero rotation is required.");
            return unit;
        }
        public static float Range(float value, float min, float max, string name)
        {
            if (!Finite(value) || value < min || value > max) throw new ArgumentOutOfRangeException(name);
            return value;
        }
        public static Vector3 ProjectPoint(Vector3 point, in HumanoidMotionInput input) => point - input.GroundNormal * Vector3.Dot(point - input.GroundPose.position, input.GroundNormal);
    }
}
