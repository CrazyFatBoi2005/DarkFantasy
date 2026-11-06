using System;
using System.Collections.Generic;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Trajectories
{
    public sealed partial class SkinnedFootVolumeCapture
    {
        internal bool DeformationSourceAvailable
        {
            get
            {
                if(retired||end==null||visualRoot==null)return false;
                foreach(var r in regions){if(!BasicCurrent(r)){retired=true;return false;}for(int i=0;i<r.Bones.Length;i++)if(r.Bones[i]==null){retired=true;return false;}}
                return true;
            }
        }
        /// <summary>Authoring snapshot: performs the full allocating source audit before capturing a new affine model.</summary>
        public bool TryCaptureDeformation(out FootSkinDeformationModel model,out FootEnvelopeFailure failure)
        {
            model=null;failure=FootEnvelopeFailure.SourceUnavailable;
            if(AuditSource()!=FootVolumeFailure.None||!TryMeasure(out _,out _))return false;
            var dependencies=new List<Transform>();var indices=new Dictionary<Transform,int>();
            foreach(var r in regions)for(int i=0;i<r.Selection.VertexCount;i++)
            {var weight=r.Weights[r.Selection.VertexIndices[i]];for(int j=0;j<4;j++)if(Weight(weight,j)>0){var bone=r.Bones[Bone(weight,j)];if(!indices.ContainsKey(bone)){indices.Add(bone,dependencies.Count);dependencies.Add(bone);}}}
            if(dependencies.Count>=4096){failure=FootEnvelopeFailure.InvalidRequest;return false;}
            var anchors=new Vector3[dependencies.Count];
            for(int i=0;i<anchors.Length;i++)
            {var matrix=dependencies[i].localToWorldMatrix;if(!SupportMath.Finite(matrix.determinant)||matrix.determinant==0){failure=FootEnvelopeFailure.NumericalRange;return false;}anchors[i]=dependencies[i].worldToLocalMatrix.MultiplyPoint3x4(end.position);if(!SupportMath.Finite(anchors[i])){failure=FootEnvelopeFailure.NumericalRange;return false;}}
            var vertices=new List<FootAffineVertex>();var conditions=new List<Vector3[]>();
            foreach(var r in regions)for(int i=0;i<r.Selection.VertexCount;i++)
            {
                int vertex=r.Selection.VertexIndices[i];var weight=r.Weights[vertex];var influences=new List<FootAffineInfluence>();var terms=new List<Vector3>();double sum=0;
                for(int j=0;j<4;j++)
                {float value=Weight(weight,j);sum+=value;if(value==0)continue;int bone=Bone(weight,j),dependency=indices[r.Bones[bone]];var point=r.BindPoses[bone].MultiplyPoint3x4(r.Vertices[vertex])-anchors[dependency];if(!SupportMath.Finite(point)||!BindCondition(r.BindPoses[bone],r.Vertices[vertex],out var condition)){failure=FootEnvelopeFailure.NumericalRange;return false;}condition=Vector3.Max(condition,new Vector3(Mathf.Abs(anchors[dependency].x),Mathf.Abs(anchors[dependency].y),Mathf.Abs(anchors[dependency].z)));influences.Add(new FootAffineInfluence(dependency,point,value));terms.Add(condition);}
                // In exact arithmetic sum(w)=1; float authoring values need the residual origin term to preserve the actual weighted-world identity.
                if(sum!=1){influences.Add(new FootAffineInfluence(dependencies.Count,Vector3.zero,sum-1));terms.Add(Vector3.zero);}
                vertices.Add(new FootAffineVertex(influences.ToArray()));conditions.Add(terms.ToArray());
            }
            try{model=new FootSkinDeformationModel(this,end,dependencies.ToArray(),anchors,vertices.ToArray(),conditions.ToArray());failure=FootEnvelopeFailure.None;return true;}
            catch(ArgumentException){failure=FootEnvelopeFailure.NumericalRange;return false;}
        }
        private static bool BindCondition(Matrix4x4 bind,Vector3 point,out Vector3 condition)
        {
            condition=Vector3.zero;
            for(int row=0;row<3;row++){double value=(Math.Abs((double)bind[row,0]*point.x)+Math.Abs((double)bind[row,1]*point.y)+Math.Abs((double)bind[row,2]*point.z)+Math.Abs((double)bind[row,3]))*(1+2*1.1920928955078125e-7);if(value>float.MaxValue)return false;condition[row]=(float)value;}
            return true;
        }
    }
    /// <summary>Links immutable affine geometry to its audited source lifetime. Main-thread current witnesses are not a continuous-motion certificate.</summary>
    public sealed class FootSkinDeformationModel
    {
        private readonly SkinnedFootVolumeCapture source;
        private readonly Transform foot;
        private readonly Transform[] dependencies;
        private readonly Vector3[] anchors;
        private readonly Matrix4x4[] matrices;
        private readonly FootAffineVertex[] points;
        private readonly Vector3[][] conditions;
        private readonly FootAffineFrame[] work;
        public FootAffineModel Model{get;}
        internal Transform Foot=>foot;
        internal Transform Dependency(int index)=>dependencies[index];
        internal Vector3 Anchor(int index)=>anchors[index];
        internal int BoneDependencyCount=>dependencies.Length;
        internal FootSkinDeformationModel(SkinnedFootVolumeCapture source,Transform foot,Transform[] dependencies,Vector3[] anchors,FootAffineVertex[] points,Vector3[][] conditions)
        {
            this.source=source;this.foot=foot;this.dependencies=dependencies;this.anchors=anchors;this.points=points;this.conditions=conditions;matrices=new Matrix4x4[dependencies.Length];work=new FootAffineFrame[dependencies.Length+1];
            if(CopyCurrentFrames(work,float.MaxValue,out _)!=FootEnvelopeFailure.None)throw new ArgumentException("Cannot capture finite relative skinning frames.");
            Model=new FootAffineModel(work,points);
        }
        private static bool Within(Vector3 p,float maximum)=>SupportMath.Finite(p)&&Math.Abs((double)p.x)<=maximum&&Math.Abs((double)p.y)<=maximum&&Math.Abs((double)p.z)<=maximum;
        /// <summary>Copies one observed pose. Caller owns the buffer; observing multiple poses does not bound the intervening IK trajectory.</summary>
        public FootEnvelopeFailure CopyCurrentFrames(FootAffineFrame[] destination,float maximumWorldCoordinate,out Pose pose)
        {
            pose=default;
            if(destination==null||destination.Length!=work.Length||!SupportMath.Finite(maximumWorldCoordinate)||maximumWorldCoordinate<=0)return FootEnvelopeFailure.InvalidRequest;
            if(!source.DeformationSourceAvailable||foot==null)return FootEnvelopeFailure.SourceUnavailable;
            if(!SupportMath.TryPose(new Pose(foot.position,foot.rotation),out pose)||!Within(pose.position,maximumWorldCoordinate))return FootEnvelopeFailure.NumericalRange;
            var inverse=Quaternion.Inverse(pose.rotation);
            try
            {
                for(int i=0;i<dependencies.Length;i++)
                {
                    if(dependencies[i]==null)return FootEnvelopeFailure.SourceUnavailable;var m=dependencies[i].localToWorldMatrix;matrices[i]=m;for(int j=0;j<16;j++)if(!SupportMath.Finite(m[j]))return FootEnvelopeFailure.NumericalRange;
                    Vector3 origin=m.GetColumn(3);if(!Within(origin,maximumWorldCoordinate))return FootEnvelopeFailure.NumericalRange;
                    destination[i]=new FootAffineFrame(inverse*(Vector3)m.GetColumn(0),inverse*(Vector3)m.GetColumn(1),inverse*(Vector3)m.GetColumn(2),inverse*(m.MultiplyPoint3x4(anchors[i])-pose.position));
                }
                destination[dependencies.Length]=new FootAffineFrame(Vector3.zero,Vector3.zero,Vector3.zero,inverse*pose.position);
                // Bound absolute native bind+world terms before cancellation; a small final point alone is insufficient.
                for(int i=0;i<points.Length;i++)for(int j=0;j<points[i].InfluenceCount;j++)
                {var influence=points[i][j];if(influence.Dependency==dependencies.Length)continue;var m=matrices[influence.Dependency];var c=conditions[i][j];for(int row=0;row<3;row++)if(Math.Abs((double)m[row,0])*c.x+Math.Abs((double)m[row,1])*c.y+Math.Abs((double)m[row,2])*c.z+Math.Abs((double)m[row,3])>maximumWorldCoordinate)return FootEnvelopeFailure.NumericalRange;}
                return FootEnvelopeFailure.None;
            }
            catch(ArgumentException){return FootEnvelopeFailure.NumericalRange;}
        }
        public FootEnvelopeFailure ValidateCurrent(FootAffineEnvelope envelope,out Pose pose)
        {
            pose=default;if(envelope==null)return FootEnvelopeFailure.InvalidRequest;
            if(!ReferenceEquals(envelope.Model,Model))return FootEnvelopeFailure.ModelMismatch;
            var status=CopyCurrentFrames(work,envelope.Policy.MaximumWorldCoordinate,out pose);if(status!=FootEnvelopeFailure.None)return status;
            status=envelope.Validate(Model,work);if(status!=FootEnvelopeFailure.None)return status;
            try{var range=new BoxSweep(pose.position+pose.rotation*envelope.Box.CenterOffset,pose.position+pose.rotation*envelope.Box.CenterOffset,envelope.Box.HalfExtents,pose.rotation);return FootEnvelopeFailure.None;}
            catch(ArgumentException){return FootEnvelopeFailure.NumericalRange;}
        }
    }
}
