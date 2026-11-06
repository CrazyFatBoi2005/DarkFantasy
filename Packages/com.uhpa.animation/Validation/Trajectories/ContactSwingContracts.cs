using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Authoritative provider snapshot, not a permission to ignore a caller-invented plane.</summary>
    public readonly struct SupportCap
    {
        public bool IsValid{get;}
        public ulong Id{get;}
        public uint Revision{get;}
        public Vector3 Point{get;}
        public Vector3 Normal{get;}
        public float Tolerance{get;}
        public SupportCap(ulong id,uint revision,Vector3 point,Vector3 normal,float tolerance)
        {
            if(id==0||revision==0||!SupportMath.Finite(point)||!SupportMath.TryUnit(normal,out var axis)||!SupportMath.Finite(tolerance)||tolerance<=0)throw new ArgumentException("Capture a finite identified support plane and positive contact tolerance.");
            Id=id;Revision=revision;Point=point;Normal=axis;Tolerance=tolerance;IsValid=true;
        }
        internal bool Same(in SupportCap other)=>IsValid&&other.IsValid&&Id==other.Id&&Revision==other.Revision&&Point.Equals(other.Point)&&Normal.Equals(other.Normal)&&Tolerance==other.Tolerance;
    }
    public readonly struct SupportedBoxSweep
    {
        public bool IsValid{get;}
        public BoxSweep Sweep{get;}
        public SupportCap Support{get;}
        public double MinimumDistance{get;}
        public bool RespectsPlane=>IsValid&&MinimumDistance>=-Support.Tolerance;
        public SupportedBoxSweep(BoxSweep sweep,SupportCap support)
        {
            if(!sweep.IsValid||!support.IsValid)throw new ArgumentException("Capture a valid fixed-orientation sweep and support snapshot.");
            Sweep=sweep;Support=support;IsValid=true;
            var q=sweep.Orientation;double radius=sweep.HalfExtents.x*Math.Abs(ContactMath.Dot(support.Normal,q*Vector3.right))+sweep.HalfExtents.y*Math.Abs(ContactMath.Dot(support.Normal,q*Vector3.up))+sweep.HalfExtents.z*Math.Abs(ContactMath.Dot(support.Normal,q*Vector3.forward));
            MinimumDistance=Math.Min(ContactMath.Distance(sweep.StartCenter,support.Point,support.Normal),ContactMath.Distance(sweep.EndCenter,support.Point,support.Normal))-radius;
        }
    }
    public enum ContactFailure{None,InvalidRequest,SupportUnavailable,PlaneViolation,ClearanceRejected,QueryUnavailable,PolicyLimit,NumericalRange}
    public enum ContactPhase{Request,Release,Transfer,Landing,Complete}
    public readonly struct ContactCheck
    {
        private readonly bool initialized;private readonly ContactFailure failure;private readonly SwingFailure detail;
        public ContactFailure Failure=>initialized?failure:ContactFailure.QueryUnavailable;
        public SwingFailure ClearanceFailure=>initialized?detail:SwingFailure.QueryUnavailable;
        public bool Succeeded=>Failure==ContactFailure.None;
        private ContactCheck(ContactFailure reason,SwingFailure backend){initialized=true;failure=reason;detail=backend;}
        public static ContactCheck Clear()=>new ContactCheck(ContactFailure.None,SwingFailure.None);
        public static ContactCheck Rejected(ContactFailure reason,SwingFailure backend=SwingFailure.InvalidRequest)=>new ContactCheck(reason==ContactFailure.None?ContactFailure.InvalidRequest:reason,backend);
    }
    public interface IContactSwingQuery
    {
        ISwingClearanceQuery FreeSpace{get;}
        bool TryResolve(in SupportCap token,out SupportCap canonical);
        ContactCheck CheckContact(in SupportedBoxSweep sweep);
    }
    public readonly struct ContactSwingPolicy
    {
        public bool IsValid{get;}
        public SwingPathPolicy FreePolicy{get;}
        public float AirGap{get;}
        public float MaxAirRise{get;}
        public float MaxTravel{get;}
        public float MaxStepHeight{get;}
        public float MaxContactTolerance{get;}
        public float MaxSlopeDegrees{get;}
        public ContactSwingPolicy(SwingPathPolicy free,float airGap,float maxAirRise,float maxTravel,float maxStepHeight,float maxContactTolerance,float maxSlopeDegrees=15)
        {
            if(!free.IsValid||!SupportMath.Finite(airGap)||airGap<=0||!SupportMath.Finite(maxAirRise)||maxAirRise<=0||!SupportMath.Finite(maxTravel)||maxTravel<=0||!SupportMath.Finite(maxStepHeight)||maxStepHeight<0||!SupportMath.Finite(maxContactTolerance)||maxContactTolerance<=0||!SupportMath.Finite(maxSlopeDegrees)||maxSlopeDegrees<0||maxSlopeDegrees>=90)throw new ArgumentException("Capture a finite bounded contact-swing policy.");
            FreePolicy=free;AirGap=airGap;MaxAirRise=maxAirRise;MaxTravel=maxTravel;MaxStepHeight=maxStepHeight;MaxContactTolerance=maxContactTolerance;MaxSlopeDegrees=maxSlopeDegrees;IsValid=true;
        }
    }
    public readonly struct ContactSwingRequest
    {
        public bool IsValid{get;}
        public Pose Start{get;}
        public Pose End{get;}
        public SwingBox Box{get;}
        public Vector3 Up{get;}
        public SupportCap StartSupport{get;}
        public SupportCap EndSupport{get;}
        public ContactSwingRequest(Pose start,Pose end,SwingBox box,Vector3 up,SupportCap startSupport,SupportCap endSupport)
        {
            if(!SupportMath.TryPose(start,out var a)||!SupportMath.TryPose(end,out var b)||!box.IsValid||!SupportMath.TryUnit(up,out var axis)||!startSupport.IsValid||!endSupport.IsValid)throw new ArgumentException("Capture finite poses, box, up and both support tokens.");
            Start=a;End=b;Box=box;Up=axis;StartSupport=startSupport;EndSupport=endSupport;IsValid=true;
        }
    }
    internal static class ContactMath
    {
        public static double Dot(Vector3 a,Vector3 b)=>(double)a.x*b.x+(double)a.y*b.y+(double)a.z*b.z;
        public static double Distance(Vector3 p,Vector3 origin,Vector3 normal)=>((double)p.x-origin.x)*normal.x+((double)p.y-origin.y)*normal.y+((double)p.z-origin.z)*normal.z;
        public static float Smooth(float t)
        {
            // Keep the time remap inside the certified geometric domain even at cancellation-sensitive joins.
            double x=t;return (float)Math.Max(0,Math.Min(1,x*x*x*(10+x*(-15+6*x))));
        }
        public static BoxSweep Sweep(Pose a,Pose b,SwingBox box,float inflation)=>new BoxSweep(a.position+a.rotation*box.CenterOffset,b.position+b.rotation*box.CenterOffset,box.HalfExtents+Vector3.one*inflation,a.rotation);
    }
}
