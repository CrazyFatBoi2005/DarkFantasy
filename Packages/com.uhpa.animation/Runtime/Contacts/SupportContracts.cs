using System;
using UnityEngine;
namespace UHPA.Contacts
{
    /// <summary>An adapter measurement. Validate before consuming; default represents an unavailable support.</summary>
    public readonly struct SupportFrame
    {
        public ulong Id { get; }
        public uint Revision { get; }
        public Pose Pose { get; }
        public bool Available { get; }
        public SupportFrame(ulong id,uint revision,Pose pose,bool available=true){Id=id;Revision=revision;Pose=pose;Available=available;}
    }
    public interface ISupportFrameSource
    {
        bool TryGetFrame(ulong id,out SupportFrame frame);
    }
    public enum SupportFailure
    {
        None,Unavailable,IdentityChanged,InvalidFrame,InvalidContact,InvalidLimits,InvalidDeltaTime,
        TranslationDiscontinuity,RotationDiscontinuity,TiltExceeded,NonFiniteMotion
    }
    /// <summary>Immutable per-anchor limits. Translation bounds contact-point travel per sample, not a gameplay movement speed.</summary>
    public readonly struct SupportMotionLimits
    {
        public float MaxContactStepMetres { get; }
        public float MaxRotationStepDegrees { get; }
        public float MaxNormalTiltDegrees { get; }
        public Vector3 ReferenceUp { get; }
        public bool IsValid { get; }
        public SupportMotionLimits(float maxContactStepMetres,float maxRotationStepDegrees,float maxNormalTiltDegrees,Vector3 referenceUp)
        {
            if(!SupportMath.Finite(maxContactStepMetres)||maxContactStepMetres<=0)throw new ArgumentOutOfRangeException(nameof(maxContactStepMetres));
            if(!SupportMath.Finite(maxRotationStepDegrees)||maxRotationStepDegrees<0||maxRotationStepDegrees>180)throw new ArgumentOutOfRangeException(nameof(maxRotationStepDegrees));
            if(!SupportMath.Finite(maxNormalTiltDegrees)||maxNormalTiltDegrees<0||maxNormalTiltDegrees>90)throw new ArgumentOutOfRangeException(nameof(maxNormalTiltDegrees));
            if(!SupportMath.TryUnit(referenceUp,out var up))throw new ArgumentException("Reference up must be finite and nonzero.",nameof(referenceUp));
            MaxContactStepMetres=maxContactStepMetres;MaxRotationStepDegrees=maxRotationStepDegrees;MaxNormalTiltDegrees=maxNormalTiltDegrees;ReferenceUp=up;IsValid=true;
        }
    }
    public readonly struct SupportResolution
    {
        public bool Succeeded => Failure==SupportFailure.None;
        public bool Applied { get; }
        private readonly bool initialized;
        private readonly SupportFailure failure;
        public SupportFailure Failure => initialized?failure:SupportFailure.InvalidFrame;
        public Pose Pose { get; }
        public Vector3 Normal { get; }
        public Vector3 PointDelta { get; }
        public Vector3 PointVelocity { get; }
        /// <summary>World mapping pNext = SupportDelta.position + SupportDelta.rotation * pPrevious. The host, never this anchor, owns root carry.</summary>
        public Pose SupportDelta { get; }
        /// <summary>Shortest-axis angular velocity in radians per second, in world coordinates.</summary>
        public Vector3 AngularVelocity { get; }
        internal SupportResolution(Pose pose,Vector3 normal,SupportFailure failure,bool applied=false,Vector3 pointDelta=default,Vector3 pointVelocity=default,Pose? supportDelta=null,Vector3 angularVelocity=default)
        {Pose=pose;Normal=normal;initialized=true;this.failure=failure;Applied=applied;PointDelta=pointDelta;PointVelocity=pointVelocity;SupportDelta=supportDelta??new Pose(Vector3.zero,Quaternion.identity);AngularVelocity=angularVelocity;}
    }
    internal static class SupportMath
    {
        public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static bool Finite(Vector3 value)=>Finite(value.x)&&Finite(value.y)&&Finite(value.z);
        public static bool TryUnit(Vector3 value,out Vector3 unit)
        {
            unit=default;if(!Finite(value))return false;
            double length=Math.Sqrt((double)value.x*value.x+(double)value.y*value.y+(double)value.z*value.z);
            if(length==0)return false;
            unit=new Vector3((float)(value.x/length),(float)(value.y/length),(float)(value.z/length));return true;
        }
        public static bool TryUnit(Quaternion value,out Quaternion unit)
        {
            unit=default;if(!Finite(value.x)||!Finite(value.y)||!Finite(value.z)||!Finite(value.w))return false;
            double length=Math.Sqrt((double)value.x*value.x+(double)value.y*value.y+(double)value.z*value.z+(double)value.w*value.w);
            if(length==0)return false;
            unit=new Quaternion((float)(value.x/length),(float)(value.y/length),(float)(value.z/length),(float)(value.w/length));return true;
        }
        public static bool TryPose(Pose value,out Pose pose)
        {
            pose=default;if(!Finite(value.position)||!TryUnit(value.rotation,out var rotation))return false;
            pose=new Pose(value.position,rotation);return true;
        }
    }
}
