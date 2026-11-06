using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Snapshot of a certified free-space path for a supplied OBB. It is not an execution guarantee after obstacles change.</summary>
    public readonly struct FootSwingPath
    {
        private readonly SwingPathRequest request;
        private readonly float inflation;
        public bool IsValid{get;}
        public float Lift{get;}
        public int SegmentCount{get;}
        internal FootSwingPath(in SwingPathRequest input,float lift,int segments,float padding){request=input;Lift=lift;SegmentCount=segments;inflation=padding;IsValid=true;}
        public Pose Evaluate(float phase)
        {
            if(!IsValid)throw new InvalidOperationException("No certified path is available.");
            if(!SupportMath.Finite(phase)||phase<0||phase>1)throw new ArgumentOutOfRangeException(nameof(phase));
            if(phase==0)return request.Start;if(phase==1)return request.End;
            double t=phase,s=t*t*t*(10+t*(-15+6*t)),arch=16*t*t*(1-t)*(1-t)*Lift;
            var a=request.Start.position;var b=request.End.position;var up=request.Up;
            var position=new Vector3((float)(a.x+((double)b.x-a.x)*s+up.x*arch),(float)(a.y+((double)b.y-a.y)*s+up.y*arch),(float)(a.z+((double)b.z-a.z)*s+up.z*arch));
            return new Pose(position,SwingMath.Slerp(request.Start.rotation,request.End.rotation,t));
        }
        public BoxSweep GetSweep(int interval)
        {
            if(!IsValid)throw new InvalidOperationException("No certified path is available.");if(interval<0||interval>=SegmentCount)throw new ArgumentOutOfRangeException(nameof(interval));
            var a=Evaluate((float)interval/SegmentCount);var b=Evaluate((float)(interval+1)/SegmentCount);
            var mid=SwingMath.Slerp(request.Start.rotation,request.End.rotation,(interval+.5)/SegmentCount);
            return new BoxSweep(a.position+a.rotation*request.Box.CenterOffset,b.position+b.rotation*request.Box.CenterOffset,request.Box.HalfExtents+Vector3.one*inflation,mid);
        }
        internal static double NumericPadding(in SwingPathRequest input)
        {
            double scale=Math.Max(SwingMath.MaxAbs(input.Start.position),SwingMath.MaxAbs(input.End.position))+input.MaxLift+SwingMath.Length(input.Box.CenterOffset)+SwingMath.Length(input.Box.HalfExtents);
            return 32.0/8388608*Math.Max(1e-6,scale);
        }
        internal static float Padding(in SwingPathRequest input,float lift,int segments,in SwingPathPolicy policy)
        {
            double x=(double)input.End.position.x-input.Start.position.x,y=(double)input.End.position.y-input.Start.position.y,z=(double)input.End.position.z-input.Start.position.z;
            double ux=input.Up.x*(double)lift*1.6,uy=input.Up.y*(double)lift*1.6,uz=input.Up.z*(double)lift*1.6;
            double norm=Math.Max(Math.Sqrt(ux*ux+uy*uy+uz*uz),Math.Max(Math.Sqrt((x-ux)*(x-ux)+(y-uy)*(y-uy)+(z-uz)*(z-uz)),Math.Sqrt((x+ux)*(x+ux)+(y+uy)*(y+uy)+(z+uz)*(z+uz))));
            double theta=SwingMath.Angle(input.Start.rotation,input.End.rotation)/segments;
            double curve=20*norm/(8.0*segments*segments);
            // The second-derivative bound also covers equal-time interpolation of a rotating center offset.
            double center=SwingMath.Length(input.Box.CenterOffset)*theta*theta/8;
            double corner=2*SwingMath.Length(input.Box.HalfExtents)*Math.Sin(theta/4);
            double result=(curve+center+corner+NumericPadding(input)+policy.Skin)*(1+2e-7)+1e-12;
            return result>float.MaxValue?float.PositiveInfinity:(float)result;
        }
    }
    public readonly struct SwingPlanResult
    {
        private readonly bool initialized;private readonly SwingFailure failure;
        public SwingFailure Failure=>initialized?failure:SwingFailure.InvalidRequest;
        public bool Succeeded=>Failure==SwingFailure.None;
        public FootSwingPath Path{get;}
        public int QueryCount{get;}
        public int Attempts{get;}
        internal SwingPlanResult(SwingFailure reason,int queries,int attempts,FootSwingPath path=default){initialized=true;failure=reason;QueryCount=queries;Attempts=attempts;Path=path;}
    }
    /// <summary>Bounded candidate search. Failure means no tested envelope was certified, not that every possible physical path is blocked.</summary>
    public sealed class FootSwingPlanner
    {
        private readonly ISwingClearanceQuery query;private readonly SwingPathPolicy policy;
        public FootSwingPlanner(ISwingClearanceQuery source,SwingPathPolicy limits){query=source??throw new ArgumentNullException(nameof(source));if(!limits.IsValid)throw new ArgumentException("Capture a valid swing policy.");policy=limits;}
        public SwingPlanResult Plan(in SwingPathRequest request)
        {
            if(!request.IsValid)return new SwingPlanResult(SwingFailure.InvalidRequest,0,0);
            if(FootSwingPath.NumericPadding(request)+policy.Skin>=policy.MaxInflation)return new SwingPlanResult(SwingFailure.PrecisionInsufficient,0,0);
            int calls=0,lastAttempt=0,attempts=request.InitialLift==request.MaxLift?1:policy.LiftAttempts;
            try
            {
                var extents=request.Box.HalfExtents+Vector3.one*policy.Skin;
                var start=request.Start.position+request.Start.rotation*request.Box.CenterOffset;var end=request.End.position+request.End.rotation*request.Box.CenterOffset;
                calls++;var check=query.Check(new BoxSweep(start,start,extents,request.Start.rotation));if(!check.Succeeded)return new SwingPlanResult(check.Failure==SwingFailure.Blocked?SwingFailure.EndpointBlocked:check.Failure,calls,0);
                calls++;check=query.Check(new BoxSweep(end,end,extents,request.End.rotation));if(!check.Succeeded)return new SwingPlanResult(check.Failure==SwingFailure.Blocked?SwingFailure.EndpointBlocked:check.Failure,calls,0);
                for(int attempt=0;attempt<attempts;attempt++)
                {
                    lastAttempt=attempt+1;float lift=attempts==1?request.InitialLift:(float)(request.InitialLift+((double)request.MaxLift-request.InitialLift)*attempt/(attempts-1));int count=1;
                    float padding=FootSwingPath.Padding(request,lift,count,policy);
                    while(padding>policy.MaxInflation&&count<policy.SegmentLimit){count*=2;padding=FootSwingPath.Padding(request,lift,count,policy);}
                    if(!SupportMath.Finite(padding)||padding>policy.MaxInflation)return new SwingPlanResult(SwingFailure.SubdivisionBudget,calls,attempt+1);
                    var path=new FootSwingPath(request,lift,count,padding);bool clear=true;
                    for(int i=0;i<count;i++)
                    {
                        var sweep=path.GetSweep(i);calls++;check=query.Check(sweep);
                        if(check.Succeeded)continue;
                        if(check.Failure!=SwingFailure.Blocked)return new SwingPlanResult(check.Failure,calls,attempt+1);
                        clear=false;break;
                    }
                    if(clear)return new SwingPlanResult(SwingFailure.None,calls,attempt+1,path);
                }
                return new SwingPlanResult(SwingFailure.CandidateBudgetExhausted,calls,attempts);
            }
            catch(ArgumentException){return new SwingPlanResult(SwingFailure.NumericalRange,calls,lastAttempt);}
        }
    }
}
