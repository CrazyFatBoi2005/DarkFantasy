using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Whole-interval world displacement and rotation from its beginning, NOT endpoint deltas.</summary>
    public readonly struct JointWorldMotion
    {
        public bool IsValid{get;} public double Displacement{get;} public double Angle{get;}
        public JointWorldMotion(double displacement,double angle)
        {if(!FootAffineMath.Nonnegative(displacement)||!FootAffineMath.Nonnegative(angle))throw new ArgumentException("Capture finite nonnegative whole-interval bounds.");Displacement=displacement;Angle=Math.Min(Math.PI,angle);IsValid=true;}
    }
    public readonly struct JointAirCover
    {
        public bool IsValid{get;}public float Begin{get;}public float End{get;}public BoxSweep Sweep{get;}public double Inflation{get;}
        public JointAirCover(float begin,float end,Pose reference,SwingBox deformationBox,JointWorldMotion motion,float skin,double deformationExpansion=0)
        {
            if(!SupportMath.Finite(begin)||!SupportMath.Finite(end)||begin<0||end<=begin||end>1||!SupportMath.TryPose(reference,out var pose)||!deformationBox.IsValid||!motion.IsValid||!SupportMath.Finite(skin)||skin<=0||!FootAffineMath.Nonnegative(deformationExpansion))throw new ArgumentException("Capture an interval, frame, deformation box, motion bounds and positive skin.");
            double radius=SwingMath.Length(deformationBox.CenterOffset)+SwingMath.Length(deformationBox.HalfExtents);
            double inflation=motion.Displacement+2*Math.Sin(motion.Angle*.5)*radius+skin;
            // Outward allowance includes rounding of the world center and final float half extents.
            inflation+=64*1.1920928955078125e-7*Math.Max(1,SwingMath.MaxAbs(pose.position)+radius+inflation);
            var half=deformationBox.HalfExtents+Vector3.one*(float)inflation;
            var center=pose.position+pose.rotation*deformationBox.CenterOffset;
            Sweep=new BoxSweep(center,center,half,pose.rotation);Inflation=inflation+deformationExpansion;
            if(!FootAffineMath.Finite(Inflation))throw new ArgumentException("Expansion exceeds the numerical domain.");Begin=begin;End=end;IsValid=true;
        }
    }
    public enum JointAirFailure{None,InvalidRequest,SourceUnavailable,StructureChanged,PoseMismatch,EnvelopeRejected,NumericalRange,RefinementRequired,SubdivisionBudget,QueryUnavailable,BufferFull,QueryRangeUnsupported}
    /// <summary>Authority for entire-interval geometry. Implementations own source auditing and any calibration pose writes; never pose a borrowed gameplay rig.</summary>
    public interface IJointAirCoverProvider
    {
        JointAirFailure GetCover(float begin,float end,float skin,out JointAirCover cover);
        JointAirFailure ValidateSnapshot();
    }
    public readonly struct JointAirPolicy
    {
        public bool IsValid{get;}public int SegmentLimit{get;}public float Skin{get;}public float MaximumInflation{get;}
        public JointAirPolicy(int segmentLimit,float skin,float maximumInflation)
        {if(segmentLimit<1||segmentLimit>512||(segmentLimit&(segmentLimit-1))!=0||!SupportMath.Finite(skin)||skin<=0||!SupportMath.Finite(maximumInflation)||maximumInflation<=skin)throw new ArgumentException("Capture a power-of-two budget 1..512, positive skin and larger inflation budget.");SegmentLimit=segmentLimit;Skin=skin;MaximumInflation=maximumInflation;IsValid=true;}
    }
    public sealed class JointAirPlan
    {
        private readonly JointAirCover[] covers;
        public int Count=>covers.Length;public JointAirCover this[int index]=>covers[index];
        internal JointAirPlan(JointAirCover[] source){covers=(JointAirCover[])source.Clone();}
    }
    public readonly struct JointAirResult
    {
        private readonly bool initialized;private readonly JointAirFailure failure;
        public JointAirFailure Failure=>initialized?failure:JointAirFailure.SourceUnavailable;public bool Succeeded=>Failure==JointAirFailure.None;
        public int Prepared{get;}public int Queries{get;}public JointAirPlan Plan{get;}
        internal JointAirResult(JointAirFailure failure,int prepared,int queries,JointAirPlan plan=null){initialized=true;this.failure=failure;Prepared=prepared;Queries=queries;Plan=plan;}
    }
    /// <summary>Synchronous snapshot proof. Does not certify later obstacle changes, contact permission, arbitrary IK, or the entire body.</summary>
    public static class JointAirPlanner
    {
        public static JointAirResult Plan(IJointAirCoverProvider provider,ISwingClearanceQuery query,in JointAirPolicy policy)
        {
            int prepared=0,queries=0;if(provider==null||query==null||!policy.IsValid)return new JointAirResult(JointAirFailure.InvalidRequest,0,0);
            var state=provider.ValidateSnapshot();if(state!=JointAirFailure.None)return new JointAirResult(state,0,0);
            for(int segments=1;segments<=policy.SegmentLimit;segments*=2)
            {
                var covers=new JointAirCover[segments];bool retry=false;
                for(int i=0;i<segments;i++)
                {
                    float begin=(float)i/segments,end=(float)(i+1)/segments;prepared++;
                    state=provider.GetCover(begin,end,policy.Skin,out var cover);
                    if(state==JointAirFailure.RefinementRequired){retry=true;break;}
                    if(state!=JointAirFailure.None)return new JointAirResult(state,prepared,queries);
                    if(!cover.IsValid||cover.Begin!=begin||cover.End!=end)return new JointAirResult(JointAirFailure.InvalidRequest,prepared,queries);
                    if(cover.Inflation>policy.MaximumInflation){retry=true;break;}
                    covers[i]=cover;queries++;var clearance=query.Check(cover.Sweep);
                    if(clearance.Failure==SwingFailure.Blocked){retry=true;break;}
                    if(!clearance.Succeeded)
                    {
                        state=clearance.Failure==SwingFailure.BufferFull?JointAirFailure.BufferFull:clearance.Failure==SwingFailure.QueryRangeUnsupported?JointAirFailure.QueryRangeUnsupported:JointAirFailure.QueryUnavailable;
                        return new JointAirResult(state,prepared,queries);
                    }
                }
                if(retry)continue;
                state=provider.ValidateSnapshot();if(state!=JointAirFailure.None)return new JointAirResult(state,prepared,queries);
                return new JointAirResult(JointAirFailure.None,prepared,queries,new JointAirPlan(covers));
            }
            // An intersecting cover can be conservative; exhaustion is never reported as proven physical collision.
            return new JointAirResult(JointAirFailure.SubdivisionBudget,prepared,queries);
        }
    }
}
