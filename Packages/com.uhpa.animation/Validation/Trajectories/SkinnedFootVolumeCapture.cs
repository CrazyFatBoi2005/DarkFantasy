using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UHPA.Contacts;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Trajectories
{
    /// <summary>Current pose of captured geometry only. Audit live sources before use; this is not future-deformation coverage.</summary>
    public readonly struct FootVolumeFrame
    {
        private readonly SkinnedFootVolumeCapture owner;
        public bool IsValid{get;}
        public Pose Pose{get;}
        public SwingBox Box{get;}
        public long Revision{get;}
        public long AuditRevision{get;}
        public int VertexCount{get;}
        public int TriangleCount{get;}
        internal FootVolumeFrame(SkinnedFootVolumeCapture source,Pose pose,SwingBox box,long revision,long audit,int vertices,int triangles)
        {owner=source;Pose=pose;Box=box;Revision=revision;AuditRevision=audit;VertexCount=vertices;TriangleCount=triangles;IsValid=true;}
        public bool MatchesCapturedPose()=>IsValid&&owner!=null&&owner.MatchesPose(Revision,AuditRevision);
    }
    /// <summary>Read-only captured LBS geometry. Full allocating source audit and allocation-free captured-pose measurement are deliberately separate.</summary>
    public sealed partial class SkinnedFootVolumeCapture:IDisposable
    {
        private sealed class Region
        {
            public SkinnedMeshRenderer Renderer;
            public Mesh Mesh;
            public Vector3[] Vertices;
            public BoneWeight[] Weights;
            public Matrix4x4[] BindPoses,Matrices;
            public Transform[] Bones;
            public int[] Triangles;
            public ulong[] SubmeshCounts;
            public uint[] BaseVertices;
            public FootRegionSelection Selection;
            public SkinQuality Quality;
            public bool Enabled,Active;
        }
        private readonly Region[] regions;
        private readonly Transform end,visualRoot;
        private readonly FootRegionPolicy policy;
        private readonly SkinWeights globalWeights;
        private Matrix4x4 endAtMeasure;
        private long revision,auditRevision;
        private bool retired;
        public int SourceCount=>regions.Length;
        public int VertexCount{get;}
        public int TriangleCount{get;}
        public int SeedCount{get;}
        private SkinnedFootVolumeCapture(Region[] source,Transform root,Transform foot,in FootRegionPolicy settings)
        {regions=source;visualRoot=root;end=foot;policy=settings;globalWeights=QualitySettings.skinWeights;auditRevision=1;foreach(var r in source){VertexCount+=r.Selection.VertexCount;TriangleCount+=r.Selection.TriangleCount;SeedCount+=r.Selection.SeedCount;}}
        private static bool Finite(Matrix4x4 matrix){for(int i=0;i<16;i++)if(!SupportMath.Finite(matrix[i]))return false;return true;}
        private static bool SourceSupported(SkinnedMeshRenderer renderer)
        {return renderer!=null&&renderer.sharedMesh!=null&&renderer.sharedMesh.isReadable&&renderer.sharedMesh.blendShapeCount==0&&renderer.GetComponent<Cloth>()==null&&(renderer.quality==SkinQuality.Bone4||renderer.quality==SkinQuality.Auto&&(QualitySettings.skinWeights==SkinWeights.FourBones||QualitySettings.skinWeights==SkinWeights.Unlimited));}
        private static float Weight(BoneWeight w,int index)=>index==0?w.weight0:index==1?w.weight1:index==2?w.weight2:w.weight3;
        private static int Bone(BoneWeight w,int index)=>index==0?w.boneIndex0:index==1?w.boneIndex1:index==2?w.boneIndex2:w.boneIndex3;
        private static bool ValidateWeights(BoneWeight[] weights,Transform[] bones,Matrix4x4[] bindPoses,int count)
        {
            if(weights.Length!=count||bones.Length==0||bindPoses.Length!=bones.Length)return false;
            for(int i=0;i<bones.Length;i++)if(bones[i]==null||!Finite(bindPoses[i])||!Finite(bones[i].localToWorldMatrix))return false;
            foreach(var weight in weights)
            {
                double sum=0;for(int j=0;j<4;j++){float value=Weight(weight,j);int index=Bone(weight,j);if(!SupportMath.Finite(value)||value<0||value>0&&(index<0||index>=bones.Length))return false;sum+=value;}
                if(Math.Abs(sum-1)>1e-4)return false;
            }
            return true;
        }
        private static Vector3 World(Region region,int index)
        {
            var weight=region.Weights[index];var vertex=region.Vertices[index];double x=0,y=0,z=0;
            for(int j=0;j<4;j++)
            {
                float value=Weight(weight,j);if(value==0)continue;int bone=Bone(weight,j);var local=region.BindPoses[bone].MultiplyPoint3x4(vertex);var point=region.Matrices[bone].MultiplyPoint3x4(local);x+=(double)value*point.x;y+=(double)value*point.y;z+=(double)value*point.z;
            }
            return new Vector3((float)x,(float)y,(float)z);
        }
        public static bool TryCapture(RigBinding rig,in LimbAnatomy leg,in FootRegionPolicy policy,out SkinnedFootVolumeCapture capture,out FootVolumeFailure failure)
        {
            capture=null;failure=FootVolumeFailure.InvalidRequest;
            if(rig==null||rig.Root==null||!policy.IsValid||(leg.EndRole!=BoneRole.LeftFoot&&leg.EndRole!=BoneRole.RightFoot)||rig[leg.EndRole]==null||rig[leg.UpperRole]==null)return false;
            return TryCapture(rig.Root,rig[leg.UpperRole],rig[leg.EndRole],rig.Root.up,policy,out capture,out failure);
        }
        public static bool TryCapture(Transform root,Transform upper,Transform foot,Vector3 up,in FootRegionPolicy policy,out SkinnedFootVolumeCapture capture,out FootVolumeFailure failure)
        {
            capture=null;failure=FootVolumeFailure.InvalidRequest;
            if(root==null||upper==null||foot==null||!upper.IsChildOf(root)||!foot.IsChildOf(upper)||!policy.IsValid||!SupportMath.TryUnit(up,out var normal))return false;
            if(root.GetComponentsInChildren<MeshRenderer>(true).Length!=0){failure=FootVolumeFailure.UnsupportedSource;return false;}
            var sources=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);if(sources.Length==0){failure=FootVolumeFailure.EmptyRegion;return false;}
            var result=new List<Region>();
            foreach(var skin in sources)
            {
                if(!SourceSupported(skin)){failure=FootVolumeFailure.UnsupportedSource;return false;}
                var mesh=skin.sharedMesh;var counts=mesh.GetBonesPerVertex();for(int i=0;i<counts.Length;i++)if(counts[i]>4){failure=FootVolumeFailure.UnsupportedSource;return false;}
                for(int i=0;i<mesh.subMeshCount;i++)if(mesh.GetTopology(i)!=MeshTopology.Triangles){failure=FootVolumeFailure.UnsupportedSource;return false;}
                var r=new Region{Renderer=skin,Mesh=mesh,Vertices=mesh.vertices,Weights=mesh.boneWeights,BindPoses=mesh.bindposes,Bones=skin.bones,Triangles=mesh.triangles,Quality=skin.quality,Enabled=skin.enabled,Active=skin.gameObject.activeInHierarchy};r.Matrices=new Matrix4x4[r.Bones.Length];
                r.SubmeshCounts=new ulong[mesh.subMeshCount];r.BaseVertices=new uint[mesh.subMeshCount];for(int i=0;i<mesh.subMeshCount;i++){r.SubmeshCounts[i]=mesh.GetIndexCount(i);r.BaseVertices[i]=mesh.GetBaseVertex(i);}
                if(!ValidateWeights(r.Weights,r.Bones,r.BindPoses,r.Vertices.Length)){failure=FootVolumeFailure.InvalidGeometry;return false;}
                for(int i=0;i<r.Bones.Length;i++)r.Matrices[i]=r.Bones[i].localToWorldMatrix;
                var world=new Vector3[r.Vertices.Length];var share=new float[world.Length];
                for(int i=0;i<world.Length;i++)
                {
                    if(!SupportMath.Finite(r.Vertices[i])){failure=FootVolumeFailure.InvalidGeometry;return false;}
                    world[i]=World(r,i);for(int j=0;j<4;j++){float value=Weight(r.Weights[i],j);if(value==0)continue;var bone=r.Bones[Bone(r.Weights[i],j)];if(bone==upper||bone.IsChildOf(upper))share[i]+=value;}
                }
                r.Selection=FootRegionSelection.Select(world,r.Triangles,share,foot.position,normal,policy);
                if(r.Selection.Failure!=FootVolumeFailure.None&&r.Selection.Failure!=FootVolumeFailure.EmptyRegion){failure=r.Selection.Failure;return false;}
                // Even an empty-region renderer remains in the audit so a later source replacement cannot add an unmeasured foot.
                result.Add(r);
            }
            capture=new SkinnedFootVolumeCapture(result.ToArray(),root,foot,policy);if(capture.VertexCount==0){capture=null;failure=FootVolumeFailure.EmptyRegion;return false;}
            failure=FootVolumeFailure.None;return true;
        }
        private bool BasicCurrent(Region r)=>r.Renderer!=null&&r.Mesh!=null&&r.Renderer.sharedMesh==r.Mesh&&r.Mesh.isReadable&&r.Mesh.blendShapeCount==0&&r.Mesh.vertexCount==r.Vertices.Length&&r.Renderer.quality==r.Quality&&r.Renderer.enabled==r.Enabled&&r.Renderer.gameObject.activeInHierarchy==r.Active&&QualitySettings.skinWeights==globalWeights;
        /// <summary>Full source comparison. May allocate Unity property arrays. Required before using a captured volume against a live renderer.</summary>
        public FootVolumeFailure AuditSource()
        {
            if(retired||end==null||visualRoot==null)return FootVolumeFailure.Unavailable;
            var current=visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(current.Length!=regions.Length||visualRoot.GetComponentsInChildren<MeshRenderer>(true).Length!=0){retired=true;return FootVolumeFailure.SourceChanged;}
            for(int i=0;i<current.Length;i++)if(current[i]!=regions[i].Renderer){retired=true;return FootVolumeFailure.SourceChanged;}
            foreach(var r in regions)
            {
                if(!BasicCurrent(r)||r.Renderer.GetComponent<Cloth>()!=null){retired=true;return FootVolumeFailure.SourceChanged;}
                if(r.Mesh.subMeshCount!=r.SubmeshCounts.Length){retired=true;return FootVolumeFailure.SourceChanged;}
                for(int i=0;i<r.SubmeshCounts.Length;i++)if(r.Mesh.GetTopology(i)!=MeshTopology.Triangles||r.Mesh.GetIndexCount(i)!=r.SubmeshCounts[i]||r.Mesh.GetBaseVertex(i)!=r.BaseVertices[i]){retired=true;return FootVolumeFailure.SourceChanged;}
                var vertices=r.Mesh.vertices;var weights=r.Mesh.boneWeights;var poses=r.Mesh.bindposes;var triangles=r.Mesh.triangles;var bones=r.Renderer.bones;
                if(vertices.Length!=r.Vertices.Length||weights.Length!=r.Weights.Length||poses.Length!=r.BindPoses.Length||triangles.Length!=r.Triangles.Length||bones.Length!=r.Bones.Length){retired=true;return FootVolumeFailure.SourceChanged;}
                var counts=r.Mesh.GetBonesPerVertex();for(int i=0;i<counts.Length;i++)if(counts[i]>4){retired=true;return FootVolumeFailure.SourceChanged;}
                for(int i=0;i<vertices.Length;i++)if(!vertices[i].Equals(r.Vertices[i])||!weights[i].Equals(r.Weights[i])){retired=true;return FootVolumeFailure.SourceChanged;}
                for(int i=0;i<poses.Length;i++)if(!poses[i].Equals(r.BindPoses[i])||bones[i]!=r.Bones[i]){retired=true;return FootVolumeFailure.SourceChanged;}
                for(int i=0;i<triangles.Length;i++)if(triangles[i]!=r.Triangles[i]){retired=true;return FootVolumeFailure.SourceChanged;}
            }
            auditRevision++;return FootVolumeFailure.None;
        }
        public SkinnedMeshRenderer GetSource(int index)=>regions[index].Renderer;
        public FootRegionSelection GetSelection(int index)=>regions[index].Selection;
        public bool TryMeasure(out FootVolumeFrame frame,out FootVolumeFailure failure)
        {
            frame=default;failure=FootVolumeFailure.Unavailable;revision++;
            if(retired||end==null)return false;
            if(!SupportMath.TryPose(new Pose(end.position,end.rotation),out var pose)){failure=FootVolumeFailure.InvalidGeometry;return false;}
            Vector3 x=pose.rotation*Vector3.right,y=pose.rotation*Vector3.up,z=pose.rotation*Vector3.forward;
            double minX=double.PositiveInfinity,minY=minX,minZ=minX,maxX=double.NegativeInfinity,maxY=maxX,maxZ=maxX,maxAbs=1;
            foreach(var r in regions)
            {
                if(!BasicCurrent(r)){retired=true;failure=FootVolumeFailure.SourceChanged;return false;}
                for(int i=0;i<r.Bones.Length;i++){if(r.Bones[i]==null){retired=true;return false;}r.Matrices[i]=r.Bones[i].localToWorldMatrix;if(!Finite(r.Matrices[i])){failure=FootVolumeFailure.InvalidGeometry;return false;}}
                for(int selectedIndex=0;selectedIndex<r.Selection.VertexCount;selectedIndex++)
                {
                    int index=r.Selection.VertexIndices[selectedIndex];
                    var p=World(r,index);if(!SupportMath.Finite(p)){failure=FootVolumeFailure.NumericalRange;return false;}
                    double dx=(double)p.x-pose.position.x,dy=(double)p.y-pose.position.y,dz=(double)p.z-pose.position.z;
                    if(Math.Sqrt(dx*dx+dy*dy+dz*dz)>policy.MaximumRegionRadius){failure=FootVolumeFailure.RegionLimit;return false;}
                    double a=dx*x.x+dy*x.y+dz*x.z,b=dx*y.x+dy*y.y+dz*y.z,c=dx*z.x+dy*z.y+dz*z.z;
                    minX=Math.Min(minX,a);maxX=Math.Max(maxX,a);minY=Math.Min(minY,b);maxY=Math.Max(maxY,b);minZ=Math.Min(minZ,c);maxZ=Math.Max(maxZ,c);maxAbs=Math.Max(maxAbs,Math.Max(Math.Abs(p.x),Math.Max(Math.Abs(p.y),Math.Abs(p.z))));
                }
            }
            double padding=policy.Padding+32*1.1920928955078125e-7*maxAbs;
            var center=new Vector3((float)((minX+maxX)*.5),(float)((minY+maxY)*.5),(float)((minZ+maxZ)*.5));var half=new Vector3((float)((maxX-minX)*.5+padding),(float)((maxY-minY)*.5+padding),(float)((maxZ-minZ)*.5+padding));
            try
            {
                var box=new SwingBox(half,center);var worldCenter=pose.position+pose.rotation*center;
                // Reuse the trajectory contract's whole-world-volume range guard, not just finite local fields.
                var worldBox=new BoxSweep(worldCenter,worldCenter,half,pose.rotation);if(!worldBox.IsValid){failure=FootVolumeFailure.NumericalRange;return false;}
                endAtMeasure=end.localToWorldMatrix;frame=new FootVolumeFrame(this,pose,box,revision,auditRevision,VertexCount,TriangleCount);failure=FootVolumeFailure.None;return true;
            }
            catch(ArgumentException){failure=FootVolumeFailure.NumericalRange;return false;}
        }
        internal bool MatchesPose(long measuredRevision,long auditedRevision)
        {
            if(retired||end==null||revision!=measuredRevision||auditRevision!=auditedRevision||!end.localToWorldMatrix.Equals(endAtMeasure))return false;
            foreach(var r in regions){if(!BasicCurrent(r))return false;for(int i=0;i<r.Bones.Length;i++)if(r.Bones[i]==null||!r.Bones[i].localToWorldMatrix.Equals(r.Matrices[i]))return false;}return true;
        }
        public void Dispose(){retired=true;revision++;}
    }
}
