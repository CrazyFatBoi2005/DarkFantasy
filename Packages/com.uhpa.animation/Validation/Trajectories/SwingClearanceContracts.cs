using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Caller-supplied bounding box in the foot pose frame. Calibration/skin deformation coverage is the caller's responsibility.</summary>
    public readonly struct SwingBox
    {
        public bool IsValid{get;}
        public Vector3 HalfExtents{get;}
        public Vector3 CenterOffset{get;}
        public SwingBox(Vector3 halfExtents,Vector3 centerOffset=default)
        {
            if(!SwingMath.Positive(halfExtents)||!SupportMath.Finite(centerOffset)||SwingMath.Length(halfExtents)>float.MaxValue||SwingMath.Length(centerOffset)>float.MaxValue)throw new ArgumentException("Box dimensions must be positive finite; center and derived radii must fit world floats.");
            HalfExtents=halfExtents;CenterOffset=centerOffset;IsValid=true;
        }
    }
    /// <summary>One fixed-orientation linear OBB sweep. Default is invalid; a zero-length sweep still requires an overlap check.</summary>
    public readonly struct BoxSweep
    {
        public bool IsValid{get;}
        public Vector3 StartCenter{get;}
        public Vector3 EndCenter{get;}
        public Vector3 HalfExtents{get;}
        public Quaternion Orientation{get;}
        public Vector3 Direction{get;}
        public float Distance{get;}
        public BoxSweep(Vector3 start,Vector3 end,Vector3 halfExtents,Quaternion orientation)
        {
            if(!SupportMath.Finite(start)||!SupportMath.Finite(end)||!SupportMath.Finite(end-start)||!SwingMath.Positive(halfExtents)||!SupportMath.TryUnit(orientation,out var rotation))throw new ArgumentException("Sweep must have finite coordinates, positive dimensions and a nonzero rotation.");
            double radius=SwingMath.Length(halfExtents);
            if(Math.Max(SwingMath.MaxAbs(start),SwingMath.MaxAbs(end))+radius>float.MaxValue)throw new ArgumentException("The world bounding volume exceeds float coordinates.");
            double x=(double)end.x-start.x,y=(double)end.y-start.y,z=(double)end.z-start.z;double length=Math.Sqrt(x*x+y*y+z*z);
            if(length>float.MaxValue)throw new ArgumentException("Sweep distance overflows world floats.");
            StartCenter=start;EndCenter=end;HalfExtents=halfExtents;Orientation=rotation;Distance=(float)length;
            Direction=length==0?Vector3.zero:new Vector3((float)(x/length),(float)(y/length),(float)(z/length));IsValid=true;
        }
    }
    public enum SwingFailure{None,InvalidRequest,Blocked,BufferFull,QueryUnavailable,QueryRangeUnsupported,PrecisionInsufficient,SubdivisionBudget,CandidateBudgetExhausted,EndpointBlocked,NumericalRange}
    public readonly struct ClearanceCheck
    {
        private readonly bool initialized;private readonly SwingFailure failure;
        public SwingFailure Failure=>initialized?failure:SwingFailure.QueryUnavailable;
        public bool Succeeded=>Failure==SwingFailure.None;
        private ClearanceCheck(SwingFailure value){initialized=true;failure=value;}
        public static ClearanceCheck Clear()=>new ClearanceCheck(SwingFailure.None);
        public static ClearanceCheck Rejected(SwingFailure value)=>new ClearanceCheck(value==SwingFailure.None?SwingFailure.InvalidRequest:value);
    }
    public interface ISwingClearanceQuery{ClearanceCheck Check(in BoxSweep sweep);}
    public readonly struct SwingPathPolicy
    {
        public bool IsValid{get;}
        public int SegmentLimit{get;}
        public int LiftAttempts{get;}
        public float Skin{get;}
        public float MaxInflation{get;}
        public SwingPathPolicy(int segmentLimit,int liftAttempts,float skin,float maxInflation)
        {
            if(segmentLimit<1||segmentLimit>512||(segmentLimit&(segmentLimit-1))!=0||liftAttempts<1||liftAttempts>32||!SupportMath.Finite(skin)||!SupportMath.Finite(maxInflation)||skin<=0||maxInflation<=skin)throw new ArgumentException("Capture finite clearance policy, power-of-two segment budget 1..512 and attempt budget 1..32.");
            SegmentLimit=segmentLimit;LiftAttempts=liftAttempts;Skin=skin;MaxInflation=maxInflation;IsValid=true;
        }
    }
    public readonly struct SwingPathRequest
    {
        public bool IsValid{get;}
        public Pose Start{get;}
        public Pose End{get;}
        public SwingBox Box{get;}
        public Vector3 Up{get;}
        public float InitialLift{get;}
        public float MaxLift{get;}
        public SwingPathRequest(Pose start,Pose end,SwingBox box,Vector3 up,float initialLift,float maxLift)
        {
            if(!SupportMath.TryPose(start,out var a)||!SupportMath.TryPose(end,out var b)||!box.IsValid||!SupportMath.TryUnit(up,out var axis)||!SupportMath.Finite(initialLift)||!SupportMath.Finite(maxLift)||initialLift<0||maxLift<initialLift||!SupportMath.Finite(b.position-a.position))throw new ArgumentException("Capture valid endpoints, box, up and a nonnegative finite lift range.");
            var control=axis*(1.6f*maxLift);
            if(!SupportMath.Finite(control)||!SupportMath.Finite(a.position+control)||!SupportMath.Finite(b.position+control)||!SupportMath.Finite(a.position+a.rotation*box.CenterOffset)||!SupportMath.Finite(b.position+b.rotation*box.CenterOffset))throw new ArgumentException("Path or box-center coordinates overflow world floats.");
            Start=a;End=b;Box=box;Up=axis;InitialLift=initialLift;MaxLift=maxLift;IsValid=true;
        }
    }
    internal static class SwingMath
    {
        public static bool Positive(Vector3 v)=>SupportMath.Finite(v)&&v.x>0&&v.y>0&&v.z>0;
        public static double Length(Vector3 v)=>Math.Sqrt((double)v.x*v.x+(double)v.y*v.y+(double)v.z*v.z);
        public static double MaxAbs(Vector3 v)=>Math.Max(Math.Abs((double)v.x),Math.Max(Math.Abs((double)v.y),Math.Abs((double)v.z)));
        public static double Angle(Quaternion a,Quaternion b)
        {
            double aa=(double)a.x*a.x+(double)a.y*a.y+(double)a.z*a.z+(double)a.w*a.w,bb=(double)b.x*b.x+(double)b.y*b.y+(double)b.z*b.z+(double)b.w*b.w;
            double dot=Math.Abs((double)a.x*b.x+(double)a.y*b.y+(double)a.z*b.z+(double)a.w*b.w)/Math.Sqrt(aa*bb);
            return 2*Math.Acos(Math.Max(0,Math.Min(1,dot)));
        }
        public static Quaternion Slerp(Quaternion a,Quaternion b,double phase)
        {
            double la=Math.Sqrt((double)a.x*a.x+(double)a.y*a.y+(double)a.z*a.z+(double)a.w*a.w),lb=Math.Sqrt((double)b.x*b.x+(double)b.y*b.y+(double)b.z*b.z+(double)b.w*b.w);
            double dot=((double)a.x*b.x+(double)a.y*b.y+(double)a.z*b.z+(double)a.w*b.w)/(la*lb);double sign=dot<0?-1:1;dot=Math.Max(0,Math.Min(1,Math.Abs(dot)));
            double angle=Math.Acos(dot),sin=Math.Sin(angle);double wa,wb;
            if(sin<1e-10){wa=(1-phase)/la;wb=phase*sign/lb;}else{wa=Math.Sin((1-phase)*angle)/(sin*la);wb=Math.Sin(phase*angle)*sign/(sin*lb);}
            SupportMath.TryUnit(new Quaternion((float)(a.x*wa+b.x*wb),(float)(a.y*wa+b.y*wb),(float)(a.z*wa+b.z*wb),(float)(a.w*wa+b.w*wb)),out var result);return result;
        }
    }
}
