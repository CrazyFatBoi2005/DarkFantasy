using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Snapshot of a supplied OBB bridge. Contact phases are fixed-orientation lines; free transfer remains strictly certified.</summary>
    public readonly struct ContactSwingPath
    {
        private readonly Pose start,end;
        public bool IsValid{get;}
        public Pose AirStart{get;}
        public Pose AirEnd{get;}
        public FootSwingPath Transfer{get;}
        public SupportedBoxSweep ReleaseSweep{get;}
        public SupportedBoxSweep LandingSweep{get;}
        internal ContactSwingPath(Pose a,Pose b,Pose airA,Pose airB,FootSwingPath transfer,SupportedBoxSweep release,SupportedBoxSweep landing)
        {start=a;end=b;AirStart=airA;AirEnd=airB;Transfer=transfer;ReleaseSweep=release;LandingSweep=landing;IsValid=true;}
        public Pose Evaluate(float phase)
        {
            if(!IsValid)throw new InvalidOperationException("No certified contact bridge is available.");if(!SupportMath.Finite(phase)||phase<0||phase>1)throw new ArgumentOutOfRangeException(nameof(phase));
            if(phase==0)return start;if(phase==1)return end;
            if(phase<=.25f)return new Pose(Vector3.Lerp(start.position,AirStart.position,ContactMath.Smooth(phase*4)),start.rotation);
            if(phase>=.75f)return new Pose(Vector3.Lerp(AirEnd.position,end.position,ContactMath.Smooth((phase-.75f)*4)),end.rotation);
            // Reparameterization changes timing, not the certified free-space geometry.
            return Transfer.Evaluate(ContactMath.Smooth((phase-.25f)*2));
        }
    }
    public readonly struct ContactSwingResult
    {
        private readonly bool initialized;private readonly ContactFailure failure;
        public ContactFailure Failure=>initialized?failure:ContactFailure.QueryUnavailable;
        public bool Succeeded=>Failure==ContactFailure.None;
        public ContactPhase Phase{get;}
        public SwingFailure ClearanceFailure{get;}
        public ContactSwingPath Path{get;}
        public int QueryCount{get;}
        internal ContactSwingResult(ContactFailure reason,ContactPhase phase,int calls,SwingFailure detail=SwingFailure.None,ContactSwingPath path=default){initialized=true;failure=reason;Phase=phase;QueryCount=calls;ClearanceFailure=detail;Path=path;}
    }
    public sealed class ContactSwingPlanner
    {
        private readonly IContactSwingQuery query;private readonly ContactSwingPolicy policy;
        private readonly ISwingClearanceQuery free;private readonly FootSwingPlanner transferPlanner;
        public ContactSwingPlanner(IContactSwingQuery source,ContactSwingPolicy limits)
        {query=source??throw new ArgumentNullException(nameof(source));if(!limits.IsValid)throw new ArgumentException("Capture a valid contact policy.");policy=limits;free=source.FreeSpace;if(free!=null)transferPlanner=new FootSwingPlanner(free,limits.FreePolicy);}
        private static bool Resolved(in SupportCap requested,in SupportCap actual)=>actual.IsValid&&requested.Id==actual.Id&&requested.Revision==actual.Revision;
        private static bool Touches(Pose pose,SwingBox box,in SupportCap cap)
        {var sweep=new SupportedBoxSweep(ContactMath.Sweep(pose,pose,box,0),cap);return Math.Abs(sweep.MinimumDistance)<=cap.Tolerance;}
        private static double AirHeight(Vector3 point,Vector3 up,in SupportCap cap,double radius)
        {
            double height=ContactMath.Dot(point,up),denominator=ContactMath.Dot(up,cap.Normal);
            return height+(radius-ContactMath.Distance(point,cap.Point,cap.Normal))/denominator;
        }
        public ContactSwingResult Plan(in ContactSwingRequest request)
        {
            if(!request.IsValid)return new ContactSwingResult(ContactFailure.InvalidRequest,ContactPhase.Request,0);
            if(free==null||!ReferenceEquals(free,query.FreeSpace))return new ContactSwingResult(ContactFailure.QueryUnavailable,ContactPhase.Request,0);
            if(!query.TryResolve(request.StartSupport,out var a)||!query.TryResolve(request.EndSupport,out var b)||!Resolved(request.StartSupport,a)||!Resolved(request.EndSupport,b))return new ContactSwingResult(ContactFailure.SupportUnavailable,ContactPhase.Request,0);
            int calls=0;ContactPhase phase=ContactPhase.Request;
            try
            {
                if(a.Tolerance>policy.MaxContactTolerance||b.Tolerance>policy.MaxContactTolerance||Vector3.Angle(a.Normal,request.Up)>policy.MaxSlopeDegrees+.0001f||Vector3.Angle(b.Normal,request.Up)>policy.MaxSlopeDegrees+.0001f||SwingMath.Length(request.End.position-request.Start.position)>policy.MaxTravel||Math.Abs(ContactMath.Distance(request.End.position,request.Start.position,request.Up))>policy.MaxStepHeight)return new ContactSwingResult(ContactFailure.PolicyLimit,phase,0);
                if(!Touches(request.Start,request.Box,a)||!Touches(request.End,request.Box,b))return new ContactSwingResult(ContactFailure.PlaneViolation,phase,0);
                double radius=SwingMath.Length(request.Box.CenterOffset)+SwingMath.Length(request.Box.HalfExtents)+policy.AirGap+Math.Sqrt(3)*policy.FreePolicy.MaxInflation;
                double h=Math.Max(Math.Max(AirHeight(request.Start.position,request.Up,a,radius),AirHeight(request.Start.position,request.Up,b,radius)),Math.Max(AirHeight(request.End.position,request.Up,a,radius),AirHeight(request.End.position,request.Up,b,radius)));
                double startHeight=ContactMath.Dot(request.Start.position,request.Up),endHeight=ContactMath.Dot(request.End.position,request.Up);
                h=Math.Max(h,Math.Max(startHeight,endHeight));if(h-Math.Min(startHeight,endHeight)>policy.MaxAirRise)return new ContactSwingResult(ContactFailure.PolicyLimit,phase,0);
                var airA=new Pose(request.Start.position+request.Up*(float)(h-startHeight),request.Start.rotation);var airB=new Pose(request.End.position+request.Up*(float)(h-endHeight),request.End.rotation);
                var freeRequest=new SwingPathRequest(airA,airB,request.Box,request.Up,0,0);
                float skin=(float)((policy.FreePolicy.Skin+FootSwingPath.NumericPadding(freeRequest))*(1+2e-7));
                if(skin>a.Tolerance||skin>b.Tolerance)return new ContactSwingResult(ContactFailure.PolicyLimit,phase,0);
                var release=new SupportedBoxSweep(ContactMath.Sweep(request.Start,airA,request.Box,skin),a);var landing=new SupportedBoxSweep(ContactMath.Sweep(airB,request.End,request.Box,skin),b);
                if(!release.RespectsPlane||!landing.RespectsPlane)return new ContactSwingResult(ContactFailure.PlaneViolation,phase,0);
                phase=ContactPhase.Release;calls++;var contact=query.CheckContact(release);if(!contact.Succeeded)return new ContactSwingResult(contact.Failure,phase,calls,contact.ClearanceFailure);
                phase=ContactPhase.Transfer;var transfer=transferPlanner.Plan(freeRequest);calls+=transfer.QueryCount;if(!transfer.Succeeded)return new ContactSwingResult(ContactFailure.ClearanceRejected,phase,calls,transfer.Failure);
                phase=ContactPhase.Landing;calls++;contact=query.CheckContact(landing);if(!contact.Succeeded)return new ContactSwingResult(contact.Failure,phase,calls,contact.ClearanceFailure);
                if(!query.TryResolve(a,out var finalA)||!query.TryResolve(b,out var finalB)||!a.Same(finalA)||!b.Same(finalB))return new ContactSwingResult(ContactFailure.SupportUnavailable,ContactPhase.Complete,calls);
                return new ContactSwingResult(ContactFailure.None,ContactPhase.Complete,calls,SwingFailure.None,new ContactSwingPath(request.Start,request.End,airA,airB,transfer.Path,release,landing));
            }
            catch(ArgumentException){return new ContactSwingResult(ContactFailure.NumericalRange,phase,calls);}
        }
    }
}
