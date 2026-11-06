using System;
using UnityEngine;
namespace UHPA.Contacts
{
    /// <summary>One line probe and a calibrated joint-distance envelope, in world metres. The provider chooses the nearest physical hit.</summary>
    public readonly struct SupportProbeRequest
    {
        public Vector3 JointRoot { get; }
        public Vector3 Candidate { get; }
        public Quaternion ReferenceContactRotation { get; }
        public Vector3 ContactOffset { get; }
        public Vector3 Up { get; }
        public Vector3 RayOrigin { get; }
        public Vector3 RayDirection => -Up;
        public float RayDistance { get; }
        public float MinJointDistance { get; }
        public float MaxJointDistance { get; }
        public float MaxNormalTiltDegrees { get; }
        public bool IsValid { get; }
        public SupportProbeRequest(Vector3 jointRoot,Vector3 candidate,Quaternion referenceContactRotation,Vector3 contactOffset,Vector3 up,float probeAbove,float probeBelow,float minJointDistance,float maxJointDistance,float maxNormalTiltDegrees)
        {
            if(!SupportMath.Finite(jointRoot)||!SupportMath.Finite(candidate)||!SupportMath.Finite(contactOffset)||!SupportMath.TryUnit(up,out var unitUp)||!SupportMath.TryUnit(referenceContactRotation,out var rotation))throw new ArgumentException("Probe coordinates, rotation, offset and up must be finite; orientation/up cannot be zero.");
            if(!SupportMath.Finite(probeAbove)||!SupportMath.Finite(probeBelow)||probeAbove<0||probeBelow<0||!SupportMath.Finite(probeAbove+probeBelow)||probeAbove+probeBelow<=0)throw new ArgumentException("Probe distances must form a positive finite range.");
            if(!SupportMath.Finite(minJointDistance)||!SupportMath.Finite(maxJointDistance)||minJointDistance<0||maxJointDistance<=0||minJointDistance>maxJointDistance)throw new ArgumentException("Joint-distance interval is invalid.");
            if(!SupportMath.Finite(maxNormalTiltDegrees)||maxNormalTiltDegrees<0||maxNormalTiltDegrees>90)throw new ArgumentException("Support tilt must be between zero and ninety degrees.");
            var origin=candidate+unitUp*probeAbove;var end=candidate-unitUp*probeBelow;
            if(!SupportMath.Finite(origin)||!SupportMath.Finite(end))throw new ArgumentException("Probe endpoints overflow world coordinates.");
            JointRoot=jointRoot;Candidate=candidate;ReferenceContactRotation=rotation;ContactOffset=contactOffset;Up=unitUp;RayOrigin=origin;RayDistance=probeAbove+probeBelow;
            MinJointDistance=minJointDistance;MaxJointDistance=maxJointDistance;MaxNormalTiltDegrees=maxNormalTiltDegrees;IsValid=true;
        }
    }
    public readonly struct SupportHit
    {
        public SupportFrame Frame { get; }
        public Vector3 Point { get; }
        public Vector3 Normal { get; }
        public SupportHit(SupportFrame frame,Vector3 point,Vector3 normal){Frame=frame;Point=point;Normal=normal;}
    }
    public enum SupportProbeFailure { None,InvalidRequest,InvalidHit,NoSurface,UnavailableSurface,TooSteep,OutOfReach,OutsideProbe,BufferFull,QueryUnavailable,OriginObstructed }
    public readonly struct SupportProbeResult
    {
        private readonly bool initialized;
        private readonly SupportProbeFailure failure;
        public SupportProbeFailure Failure => initialized?failure:SupportProbeFailure.InvalidHit;
        public bool Succeeded => Failure==SupportProbeFailure.None;
        public SupportHit Hit { get; }
        public Pose ContactPose { get; }
        public Pose JointPose { get; }
        private SupportProbeResult(SupportProbeFailure reason,SupportHit hit=default,Pose contact=default,Pose joint=default){initialized=true;failure=reason;Hit=hit;ContactPose=contact;JointPose=joint;}
        public static SupportProbeResult Rejected(SupportProbeFailure reason)=>new SupportProbeResult(reason==SupportProbeFailure.None?SupportProbeFailure.InvalidHit:reason);
        internal static SupportProbeResult Accepted(SupportHit hit,Pose contact,Pose joint)=>new SupportProbeResult(SupportProbeFailure.None,hit,contact,joint);
    }
    public interface ISupportQuery:ISupportFrameSource
    {
        SupportProbeResult Probe(in SupportProbeRequest request);
    }
    public static class SupportProbeValidator
    {
        public static SupportProbeResult Evaluate(in SupportProbeRequest request,in SupportHit hit)
        {
            if(!request.IsValid)return SupportProbeResult.Rejected(SupportProbeFailure.InvalidRequest);
            if(!hit.Frame.Available)return SupportProbeResult.Rejected(SupportProbeFailure.UnavailableSurface);
            if(hit.Frame.Id==0||!SupportMath.TryPose(hit.Frame.Pose,out var framePose)||!SupportMath.Finite(hit.Point)||!SupportMath.TryUnit(hit.Normal,out var normal))return SupportProbeResult.Rejected(SupportProbeFailure.InvalidHit);
            var relative=hit.Point-request.RayOrigin;var direction=request.RayDirection;
            if(!SupportMath.Finite(relative))return SupportProbeResult.Rejected(SupportProbeFailure.InvalidHit);
            double norm=(double)direction.x*direction.x+(double)direction.y*direction.y+(double)direction.z*direction.z;
            double dot=(double)relative.x*direction.x+(double)relative.y*direction.y+(double)relative.z*direction.z;
            double depth=dot/Math.Sqrt(norm),projection=dot/norm;
            double x=relative.x-direction.x*projection,y=relative.y-direction.y*projection,z=relative.z-direction.z*projection;
            double rayTolerance=1e-5*Math.Min(request.RayDistance,request.MaxJointDistance);
            double reachTolerance=1e-5*request.MaxJointDistance;
            if(depth< -rayTolerance||depth>request.RayDistance+rayTolerance||x*x+y*y+z*z>rayTolerance*rayTolerance)return SupportProbeResult.Rejected(SupportProbeFailure.OutsideProbe);
            if(Vector3.Angle(normal,request.Up)>request.MaxNormalTiltDegrees+.0001f)return SupportProbeResult.Rejected(SupportProbeFailure.TooSteep);
            SupportMath.TryUnit(Quaternion.FromToRotation(request.Up,normal)*request.ReferenceContactRotation,out var rotation);
            var joint=hit.Point-rotation*request.ContactOffset;
            if(!SupportMath.Finite(joint))return SupportProbeResult.Rejected(SupportProbeFailure.InvalidHit);
            var delta=joint-request.JointRoot;
            if(!SupportMath.Finite(delta))return SupportProbeResult.Rejected(SupportProbeFailure.InvalidHit);
            double distance=Math.Sqrt((double)delta.x*delta.x+(double)delta.y*delta.y+(double)delta.z*delta.z);
            if(distance<request.MinJointDistance-reachTolerance||distance>request.MaxJointDistance+reachTolerance)return SupportProbeResult.Rejected(SupportProbeFailure.OutOfReach);
            var validHit=new SupportHit(new SupportFrame(hit.Frame.Id,hit.Frame.Revision,framePose),hit.Point,normal);
            return SupportProbeResult.Accepted(validHit,new Pose(hit.Point,rotation),new Pose(joint,rotation));
        }
    }
}
