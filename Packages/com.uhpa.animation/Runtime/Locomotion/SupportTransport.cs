using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Locomotion
{
    /// <summary>Prescribed rigid transport plus velocity at the visual root. Default is no transport; values never move an object by themselves.</summary>
    public readonly struct SupportTransport
    {
        private readonly bool initialized;
        private readonly Pose delta;
        public Pose Delta => initialized?delta:new Pose(Vector3.zero,Quaternion.identity);
        public bool HasData => initialized;
        public Vector3 Velocity { get; }
        public float YawRate { get; }
        public SupportTransport(Pose mapping,Vector3 velocity,float yawRate)
        {
            if(!SupportMath.TryPose(mapping,out var valid)||!SupportMath.Finite(velocity)||!SupportMath.Finite(yawRate))throw new ArgumentException("Support transport must be finite with a nonzero rotation.");
            initialized=true;delta=valid;Velocity=velocity;YawRate=yawRate;
        }
        public Pose Apply(Pose world)
        {
            if(!SupportMath.TryPose(world,out var valid))throw new ArgumentException("Transported world pose must be finite.");
            if(!initialized)return valid;
            var position=delta.position+delta.rotation*valid.position;
            if(!SupportMath.Finite(position)||!SupportMath.TryUnit(delta.rotation*valid.rotation,out var rotation))throw new ArgumentException("Transport overflowed world coordinates.");
            return new Pose(position,rotation);
        }
    }
}
