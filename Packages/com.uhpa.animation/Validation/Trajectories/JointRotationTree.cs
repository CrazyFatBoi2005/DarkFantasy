using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    public readonly struct JointRotationNode
    {
        public bool IsValid{get;}public int Parent{get;}public Vector3 Position{get;}public float Scale{get;}public Quaternion Start{get;}public Quaternion End{get;}
        public JointRotationNode(int parent,Vector3 position,float scale,Quaternion start,Quaternion end)
        {
            if(parent< -1||!SupportMath.Finite(position)||!SupportMath.Finite(scale)||scale<=0||!SupportMath.TryUnit(start,out var a)||!SupportMath.TryUnit(end,out var b))throw new ArgumentException("Capture a finite joint with positive uniform scale and valid rotations.");
            Parent=parent;Position=position;Scale=scale;Start=a;End=b;IsValid=true;
        }
    }
    public readonly struct JointRotationPose
    {
        public Pose Pose{get;}public double Scale{get;}
        internal JointRotationPose(Pose pose,double scale){Pose=pose;Scale=scale;}
    }
    /// <summary>Fixed translations/uniform scales; shortest local quaternion arcs. Bounds describe the whole declared interval, not observed samples.</summary>
    public sealed class JointRotationTree
    {
        private readonly JointRotationNode[] nodes;
        private readonly double[] angles,scales;
        private readonly int[] depth;
        private readonly Pose parentPose;private readonly double parentScale;
        public int Count=>nodes.Length;
        public JointRotationNode Node(int index)=>nodes[index];
        public double WorldScale(int index)=>scales[index];
        public int Depth(int index)=>depth[index];
        public double PositionRadius(int index)
        {Index(index);double radius=SwingMath.Length(parentPose.position);for(int p=index;p>=0;p=nodes[p].Parent)radius+=EdgeLength(p);return radius;}
        public double NumericalTranslationAllowance(int bone,int foot,Vector3 anchor)
        {Index(bone);Index(foot);return 32*1.1920928955078125e-7*(depth[bone]+depth[foot]+2)*Math.Max(1,Math.Max(PositionRadius(bone)+scales[bone]*SwingMath.Length(anchor),PositionRadius(foot)));}
        public JointRotationTree(JointRotationNode[] source,Pose externalParent,float externalScale)
        {
            if(source==null||source.Length<1||source.Length>4096||!SupportMath.TryPose(externalParent,out parentPose)||!SupportMath.Finite(externalScale)||externalScale<=0)throw new ArgumentException("Capture a bounded nonempty tree and fixed uniform parent.");
            nodes=(JointRotationNode[])source.Clone();parentScale=externalScale;angles=new double[nodes.Length];scales=new double[nodes.Length];depth=new int[nodes.Length];
            for(int i=0;i<nodes.Length;i++)
            {
                var node=nodes[i];if(!node.IsValid||(i==0?node.Parent!=-1:node.Parent<0||node.Parent>=i))throw new ArgumentException("Nodes must be parent-first with exactly one root.");
                depth[i]=node.Parent<0?1:depth[node.Parent]+1;if(depth[i]>256)throw new ArgumentException("Hierarchy depth exceeds the bounded evaluator.");
                scales[i]=(node.Parent<0?externalScale:scales[node.Parent])*node.Scale;if(scales[i]<1e-12||scales[i]>1e12)throw new ArgumentException("Metric scale is outside the rotation clinic.");angles[i]=SwingMath.Angle(node.Start,node.End);
            }
        }
        private void Index(int node){if(node<0||node>=nodes.Length)throw new ArgumentOutOfRangeException(nameof(node));}
        private static void Interval(float begin,float end){if(!SupportMath.Finite(begin)||!SupportMath.Finite(end)||begin<0||end<begin||end>1)throw new ArgumentException("Capture an interval within [0,1].");}
        private static void Padding(double columns,double translation){if(!FootAffineMath.Nonnegative(columns)||!FootAffineMath.Nonnegative(translation))throw new ArgumentException("Capture finite nonnegative numerical padding.");}
        public Quaternion LocalRotation(int node,float phase){Index(node);Interval(phase,phase);return SwingMath.Slerp(nodes[node].Start,nodes[node].End,phase);}
        public JointRotationPose Evaluate(int node,float phase)
        {
            Index(node);Interval(phase,phase);var local=nodes[node];var parent=local.Parent<0?new JointRotationPose(parentPose,parentScale):Evaluate(local.Parent,phase);
            var position=parent.Pose.position+parent.Pose.rotation*(local.Position*(float)parent.Scale);var rotation=parent.Pose.rotation*SwingMath.Slerp(local.Start,local.End,phase);
            if(!SupportMath.TryPose(new Pose(position,rotation),out var pose))throw new ArgumentException("Forward kinematics exceeds world coordinates.");return new JointRotationPose(pose,scales[node]);
        }
        private int CommonAncestor(int a,int b)
        {while(a!=b){if(a>=0&&(b<0||depth[a]>=depth[b]))a=nodes[a].Parent;else b=nodes[b].Parent;}return a;}
        private double RelativeAngle(int a,int b,double span)
        {
            int common=CommonAncestor(a,b);double total=0;for(int p=a;p!=common;p=nodes[p].Parent)total+=angles[p];for(int p=b;p!=common;p=nodes[p].Parent)total+=angles[p];return Math.Min(Math.PI,total*span);
        }
        private static double Chord(double angle)=>2*Math.Sin(Math.Min(Math.PI,angle)*.5);
        private double EdgeLength(int child)=>SwingMath.Length(nodes[child].Position)*(nodes[child].Parent<0?parentScale:scales[nodes[child].Parent]);
        private double BranchChange(int node,int common,int frame,double span)
        {double result=0;for(int p=node;p!=common;p=nodes[p].Parent)result+=EdgeLength(p)*Chord(RelativeAngle(frame,nodes[p].Parent,span));return result;}
        public JointWorldMotion WorldMotion(int node,float begin,float end)
        {
            Index(node);Interval(begin,end);double span=(double)end-begin;
            double numeric=64*1.1920928955078125e-7*(depth[node]+2);
            return new JointWorldMotion(BranchChange(node,-1,-1,span)+numeric*Math.Max(1,PositionRadius(node)),RelativeAngle(node,-1,span)+numeric);
        }
        public Vector3 AnchorAt(int bone,int foot,float phase)
        {var b=Evaluate(bone,phase);var f=Evaluate(foot,phase);var result=Quaternion.Inverse(b.Pose.rotation)*(f.Pose.position-b.Pose.position)/(float)b.Scale;if(!SupportMath.Finite(result))throw new ArgumentException("Anchor exceeds local coordinates.");return result;}
        public FootAffineFrame RelativeFrame(int bone,int foot,Vector3 anchor,float phase)
        {
            Index(bone);Index(foot);if(!SupportMath.Finite(anchor))throw new ArgumentException("Capture finite anchor.");var b=Evaluate(bone,phase);var f=Evaluate(foot,phase);var inverse=Quaternion.Inverse(f.Pose.rotation);var q=inverse*b.Pose.rotation;float scale=(float)b.Scale;
            return new FootAffineFrame(q*Vector3.right*scale,q*Vector3.up*scale,q*Vector3.forward*scale,inverse*(b.Pose.position+b.Pose.rotation*(anchor*scale)-f.Pose.position));
        }
        public FootAffineLimit Limit(int bone,int foot,Vector3 anchor,float begin,float end,double columnPadding,double translationPadding)
        {
            Index(bone);Index(foot);Interval(begin,end);Padding(columnPadding,translationPadding);if(!SupportMath.Finite(anchor))throw new ArgumentException("Capture finite anchor.");double span=(double)end-begin;int common=CommonAncestor(bone,foot);double relative=RelativeAngle(bone,foot,span),column=scales[bone]*Chord(relative),translation;
            if(common==bone)
            {
                // Referencing the ankle cancels correlated parent motion. Only internal chain bending changes its anchor.
                var reference=RelativeFrame(bone,foot,anchor,begin);translation=SwingMath.Length(reference.Translation)*Chord(relative)+BranchChange(foot,bone,bone,span);
            }
            else translation=BranchChange(bone,common,foot,span)+BranchChange(foot,common,foot,span)+SwingMath.Length(anchor)*scales[bone]*Chord(relative);
            double numericColumn=32*1.1920928955078125e-7*(depth[bone]+depth[foot]+2)*scales[bone];
            return new FootAffineLimit(column+columnPadding+numericColumn,column+columnPadding+numericColumn,column+columnPadding+numericColumn,translation+translationPadding+NumericalTranslationAllowance(bone,foot,anchor));
        }
        public FootAffineFrame OriginFrame(int foot,float phase)
        {var f=Evaluate(foot,phase);return new FootAffineFrame(Vector3.zero,Vector3.zero,Vector3.zero,Quaternion.Inverse(f.Pose.rotation)*f.Pose.position);}
        public FootAffineLimit OriginLimit(int foot,float begin,float end,double translationPadding)
        {
            Index(foot);Interval(begin,end);Padding(0,translationPadding);double span=(double)end-begin;double displacement=BranchChange(foot,-1,-1,span);double rotation=RelativeAngle(foot,-1,span);double reference=SwingMath.Length(Evaluate(foot,begin).Pose.position);
            double numeric=32*1.1920928955078125e-7*(depth[foot]+2)*Math.Max(1,PositionRadius(foot));
            return new FootAffineLimit(0,0,0,displacement+reference*Chord(rotation)+translationPadding+numeric);
        }
    }
}
