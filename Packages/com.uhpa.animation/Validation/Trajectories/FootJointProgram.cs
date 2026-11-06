using System;
using System.Collections.Generic;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    public enum JointProgramFailure{None,InvalidRequest,UnsupportedStructure,StructureChanged,PoseMismatch,SourceUnavailable,EnvelopeRejected,NumericalRange,OutsideInterval}
    public readonly struct JointRotationTarget
    {
        public bool IsValid{get;}public Transform Transform{get;}public Quaternion Rotation{get;}
        public JointRotationTarget(Transform transform,Quaternion rotation)
        {if(transform==null||!SupportMath.TryUnit(rotation,out var q))throw new ArgumentException("Capture a live joint and finite target rotation.");Transform=transform;Rotation=q;IsValid=true;}
    }
    public readonly struct JointProgramResult
    {
        private readonly bool initialized;private readonly JointProgramFailure failure;
        public JointProgramFailure Failure=>initialized?failure:JointProgramFailure.SourceUnavailable;
        public bool Succeeded=>Failure==JointProgramFailure.None;
        public FootEnvelopeFailure EnvelopeFailure{get;}
        public FootJointCertificate Certificate{get;}
        internal JointProgramResult(JointProgramFailure reason,FootJointCertificate certificate=null,FootEnvelopeFailure detail=FootEnvelopeFailure.None){initialized=true;failure=reason;Certificate=certificate;EnvelopeFailure=detail;}
    }
    /// <summary>Authoring snapshot of a declared rotation program. It never applies a pose; hosts must own any skeleton writes.</summary>
    public sealed class FootJointProgram
    {
        private readonly SkinnedFootVolumeCapture source;
        private readonly Transform[] transforms,parents;
        private readonly Vector3[] frozenScales;
        private readonly int[] childCounts;
        private readonly double[] linearBias,positionBias;
        private readonly Dictionary<Transform,int> indices;
        private readonly Transform externalParent;
        private readonly bool hadParent;
        private readonly Matrix4x4 externalMatrix;
        private readonly Transform[] externalChain,externalParents;
        private readonly Vector3[] externalPositions,externalScales;
        private readonly Quaternion[] externalRotations;
        private readonly int foot;
        public JointRotationTree Tree{get;}
        public int Count=>transforms.Length;
        public Transform Transform(int index)=>transforms[index];
        private FootJointProgram(SkinnedFootVolumeCapture source,Transform[] transforms,Dictionary<Transform,int> indices,JointRotationTree tree,int foot)
        {
            this.source=source;this.transforms=transforms;this.indices=indices;Tree=tree;this.foot=foot;parents=new Transform[transforms.Length];frozenScales=new Vector3[transforms.Length];childCounts=new int[transforms.Length];linearBias=new double[transforms.Length];positionBias=new double[transforms.Length];for(int i=0;i<parents.Length;i++){parents[i]=transforms[i].parent;frozenScales[i]=transforms[i].localScale;childCounts[i]=transforms[i].childCount;}externalParent=parents[0];hadParent=externalParent!=null;externalMatrix=hadParent?externalParent.localToWorldMatrix:Matrix4x4.identity;
            var chain=new List<Transform>();for(var p=externalParent;p!=null;p=p.parent)chain.Add(p);externalChain=chain.ToArray();externalParents=new Transform[chain.Count];externalPositions=new Vector3[chain.Count];externalScales=new Vector3[chain.Count];externalRotations=new Quaternion[chain.Count];for(int i=0;i<chain.Count;i++){externalParents[i]=chain[i].parent;externalPositions[i]=chain[i].localPosition;externalScales[i]=chain[i].localScale;externalRotations[i]=chain[i].localRotation;}
            double parentUniform=tree.WorldScale(0)/tree.Node(0).Scale;var parentRotation=hadParent?externalParent.rotation:Quaternion.identity;double difference=0;
            for(int column=0;column<3;column++){Vector3 actual=externalMatrix.GetColumn(column);var axis=column==0?Vector3.right:column==1?Vector3.up:Vector3.forward;double d=FootAffineMath.Distance(actual,parentRotation*axis*(float)parentUniform);difference+=d*d;}double externalBias=Math.Sqrt(difference);
            for(int i=0;i<transforms.Length;i++)
            {
                int parent=tree.Node(i).Parent;double bias=parent<0?externalBias:linearBias[parent],uniform=parent<0?parentUniform:tree.WorldScale(parent);var s=frozenScales[i];double maximum=Math.Max(s.x,Math.Max(s.y,s.z));
                linearBias[i]=bias*maximum+uniform*(maximum-tree.Node(i).Scale);positionBias[i]=(parent<0?0:positionBias[parent])+bias*SwingMath.Length(tree.Node(i).Position);
            }
        }
        // Imported near-uniform scales remain untouched. Their exact static anisotropy is accounted for by matrix perturbation bounds.
        private static bool SupportedScale(Vector3 scale)=>SupportMath.Finite(scale)&&scale.x>0&&scale.y>0&&scale.z>0&&(double)Math.Max(scale.x,Math.Max(scale.y,scale.z))/Math.Min(scale.x,Math.Min(scale.y,scale.z))<=1.0001;
        public static bool TryCapture(SkinnedFootVolumeCapture source,Transform root,JointRotationTarget[] targets,out FootJointProgram program,out JointProgramFailure failure)
        {
            program=null;failure=JointProgramFailure.InvalidRequest;if(source==null||root==null||targets==null)return false;
            if(!source.TryCaptureDeformation(out var binding,out _)){failure=JointProgramFailure.SourceUnavailable;return false;}
            var collected=new List<Transform>{root};for(int index=0;index<collected.Count;index++)for(int child=0;child<collected[index].childCount;child++){if(collected.Count>=4096){failure=JointProgramFailure.UnsupportedStructure;return false;}collected.Add(collected[index].GetChild(child));}
            var map=new Dictionary<Transform,int>();for(int i=0;i<collected.Count;i++)map.Add(collected[i],i);
            if(!map.TryGetValue(binding.Foot,out int foot)){failure=JointProgramFailure.UnsupportedStructure;return false;}for(int i=0;i<binding.BoneDependencyCount;i++)if(!map.ContainsKey(binding.Dependency(i))){failure=JointProgramFailure.UnsupportedStructure;return false;}
            var ends=new Dictionary<Transform,Quaternion>();foreach(var target in targets)if(!target.IsValid||!map.ContainsKey(target.Transform)||ends.ContainsKey(target.Transform))return false;else ends.Add(target.Transform,target.Rotation);
            double parentScale=1;int externalDepth=0;for(var p=root.parent;p!=null;p=p.parent){if(++externalDepth>256||!SupportedScale(p.localScale)){failure=JointProgramFailure.UnsupportedStructure;return false;}parentScale*=Math.Min(p.localScale.x,Math.Min(p.localScale.y,p.localScale.z));}
            if(parentScale<1e-12||parentScale>1e12){failure=JointProgramFailure.UnsupportedStructure;return false;}
            var nodes=new JointRotationNode[collected.Count];
            try
            {
                for(int i=0;i<nodes.Length;i++){var t=collected[i];if(!SupportedScale(t.localScale)){failure=JointProgramFailure.UnsupportedStructure;return false;}nodes[i]=new JointRotationNode(i==0?-1:map[t.parent],t.localPosition,Math.Min(t.localScale.x,Math.Min(t.localScale.y,t.localScale.z)),t.localRotation,ends.TryGetValue(t,out var end)?end:t.localRotation);}
                var parent=root.parent==null?new Pose(Vector3.zero,Quaternion.identity):new Pose(root.parent.position,root.parent.rotation);var tree=new JointRotationTree(nodes,parent,(float)parentScale);program=new FootJointProgram(source,collected.ToArray(),map,tree,foot);failure=JointProgramFailure.None;return true;
            }
            catch(ArgumentException){failure=JointProgramFailure.UnsupportedStructure;return false;}
        }
        public JointWorldMotion WorldFootMotion(float begin,float end)
        {
            var motion=Tree.WorldMotion(foot,begin,end);
            return new JointWorldMotion(motion.Displacement+2*positionBias[foot],motion.Angle);
        }
        public JointProgramFailure ValidateCurrent(float phase)
        {
            if(!SupportMath.Finite(phase)||phase<0||phase>1)return JointProgramFailure.InvalidRequest;
            if(!source.DeformationSourceAvailable)return JointProgramFailure.SourceUnavailable;
            if(hadParent&&(externalParent==null||!externalParent.localToWorldMatrix.Equals(externalMatrix)))return JointProgramFailure.StructureChanged;
            // A matrix alone cannot distinguish a compensating negative scale/180-degree quaternion alias.
            for(int i=0;i<externalChain.Length;i++){var t=externalChain[i];if(t==null||t.parent!=externalParents[i]||!t.localPosition.Equals(externalPositions[i])||!t.localScale.Equals(externalScales[i])||!t.localRotation.Equals(externalRotations[i]))return JointProgramFailure.StructureChanged;}
            for(int i=0;i<transforms.Length;i++)
            {
                var t=transforms[i];if(t==null||t.parent!=parents[i])return JointProgramFailure.StructureChanged;var node=Tree.Node(i);
                if(!t.localPosition.Equals(node.Position)||!t.localScale.Equals(frozenScales[i])||t.childCount!=childCounts[i])return JointProgramFailure.StructureChanged;
                if(!SupportMath.TryUnit(t.localRotation,out var actual)||SwingMath.Angle(actual,Tree.LocalRotation(i,phase))>Math.PI/180*.0001)return JointProgramFailure.PoseMismatch;
            }
            return JointProgramFailure.None;
        }
        public JointProgramResult CertifyInterval(float begin,float end,in FootEnvelopePolicy policy)
        {
            if(!policy.IsValid||!SupportMath.Finite(begin)||!SupportMath.Finite(end)||begin<0||end<begin||end>1)return new JointProgramResult(JointProgramFailure.InvalidRequest);
            var state=ValidateCurrent(begin);if(state!=JointProgramFailure.None)return new JointProgramResult(state);
            if(!source.TryCaptureDeformation(out var binding,out _))return new JointProgramResult(JointProgramFailure.SourceUnavailable);
            var limits=new FootAffineLimit[binding.Model.DependencyCount];
            try
            {
                for(int i=0;i<binding.BoneDependencyCount;i++)
                {
                    int bone=indices[binding.Dependency(i)];var anchor=binding.Anchor(i);var limit=Tree.Limit(bone,foot,anchor,begin,end,0,0);double translationBias=positionBias[bone]+positionBias[foot]+linearBias[bone]*SwingMath.Length(anchor);
                    limits[i]=new FootAffineLimit(limit.X+2*linearBias[bone],limit.Y+2*linearBias[bone],limit.Z+2*linearBias[bone],limit.Translation+2*translationBias);
                }
                limits[binding.BoneDependencyCount]=Tree.OriginLimit(foot,begin,end,2*positionBias[foot]);
                var result=binding.Model.Build(limits,policy);if(!result.Succeeded)return new JointProgramResult(JointProgramFailure.EnvelopeRejected,null,result.Failure);
                var certificate=new FootJointCertificate(this,binding,result.Envelope,begin,end);if(certificate.ValidateCurrent(begin,out _)!=JointProgramFailure.None)return new JointProgramResult(JointProgramFailure.EnvelopeRejected);
                return new JointProgramResult(JointProgramFailure.None,certificate);
            }
            catch(ArgumentException){return new JointProgramResult(JointProgramFailure.NumericalRange);}
        }
    }
    public sealed class FootJointCertificate
    {
        private readonly FootJointProgram program;
        public FootSkinDeformationModel Binding{get;}public FootAffineEnvelope Envelope{get;}public float Begin{get;}public float End{get;}
        internal FootJointCertificate(FootJointProgram program,FootSkinDeformationModel binding,FootAffineEnvelope envelope,float begin,float end){this.program=program;Binding=binding;Envelope=envelope;Begin=begin;End=end;}
        public JointProgramFailure ValidateCurrent(float phase,out Pose pose)
        {
            pose=default;if(!SupportMath.Finite(phase)||phase<Begin||phase>End)return JointProgramFailure.OutsideInterval;
            var state=program.ValidateCurrent(phase);if(state!=JointProgramFailure.None)return state;
            var result=Binding.ValidateCurrent(Envelope,out pose);if(result==FootEnvelopeFailure.None)return JointProgramFailure.None;
            return result==FootEnvelopeFailure.SourceUnavailable?JointProgramFailure.SourceUnavailable:result==FootEnvelopeFailure.NumericalRange?JointProgramFailure.NumericalRange:JointProgramFailure.EnvelopeRejected;
        }
    }
}
