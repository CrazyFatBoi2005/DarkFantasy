using System.Collections.Generic;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Locomotion
{
    /// <summary>Cached weighted sole geometry. No BakeMesh or vertex allocations while stepping. Handles soles partly weighted to the calf.</summary>
    internal sealed class FootSupportEnvelope
    {
        private readonly struct Influence
        {
            public readonly int Bone;public readonly Vector3 Point;public readonly float Weight;
            public Influence(int bone,Vector3 point,float weight){Bone=bone;Point=point;Weight=weight;}
            public Vector3 World(Matrix4x4[] matrices) => Weight==0?Vector3.zero:matrices[Bone].MultiplyPoint3x4(Point)*Weight;
        }
        private readonly struct Sample
        {
            public readonly Influence A,B,C,D;
            public Sample(Influence a,Influence b,Influence c,Influence d){A=a;B=b;C=c;D=d;}
            public Vector3 World(Matrix4x4[] matrices) => A.World(matrices)+B.World(matrices)+C.World(matrices)+D.World(matrices);
        }
        private readonly Sample[] samples;
        private readonly Transform[] bones;private readonly Matrix4x4[] matrices;
        private FootSupportEnvelope(Sample[] points,Transform[] source){samples=points;bones=source;matrices=new Matrix4x4[bones.Length];}
        public static FootSupportEnvelope Capture(RigBinding rig,in LimbAnatomy leg)
        {
            var result=new List<Sample>();var source=new List<Transform>();var indices=new Dictionary<Transform,int>();var upper=rig[leg.UpperRole];var end=rig[leg.EndRole];
            var up=rig.Root.up;
            foreach(var skin in rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(skin.sharedMesh==null)continue;
                var mesh=skin.sharedMesh;var vertices=mesh.vertices;var weights=mesh.boneWeights;var poses=mesh.bindposes;var bones=skin.bones;
                if(weights.Length!=vertices.Length||bones.Length==0||poses.Length!=bones.Length)continue;
                bool Own(int index)=>index>=0&&index<bones.Length&&bones[index]!=null&&(bones[index]==upper||bones[index].IsChildOf(upper));
                Influence Read(int index,float weight,Vector3 vertex)
                {if(weight<=0)return default;
                    int cached;if(!indices.TryGetValue(bones[index],out cached)){cached=source.Count;source.Add(bones[index]);indices.Add(bones[index],cached);}
                    return new Influence(cached,poses[index].MultiplyPoint3x4(vertex),weight);}
                for(int i=0;i<vertices.Length;i++)
                {
                    var w=weights[i];float ownership=(Own(w.boneIndex0)?w.weight0:0)+(Own(w.boneIndex1)?w.weight1:0)+(Own(w.boneIndex2)?w.weight2:0)+(Own(w.boneIndex3)?w.weight3:0);
                    if(ownership<.5f)continue;
                    var sample=new Sample(Read(w.boneIndex0,w.weight0,vertices[i]),Read(w.boneIndex1,w.weight1,vertices[i]),Read(w.boneIndex2,w.weight2,vertices[i]),Read(w.boneIndex3,w.weight3,vertices[i]));
                    Vector3 Initial(int index,float weight) => weight<=0?Vector3.zero:bones[index].TransformPoint(poses[index].MultiplyPoint3x4(vertices[i]))*weight;
                    var initial=Initial(w.boneIndex0,w.weight0)+Initial(w.boneIndex1,w.weight1)+Initial(w.boneIndex2,w.weight2)+Initial(w.boneIndex3,w.weight3);
                    if(Vector3.Dot(initial-end.position,up)<=leg.LowerLength*.2f)result.Add(sample);
                }
            }
            return result.Count==0?null:new FootSupportEnvelope(result.ToArray(),source.ToArray());
        }
        public float MinimumHeight(Vector3 origin,Vector3 normal)
        {
            for(int i=0;i<bones.Length;i++)matrices[i]=bones[i].localToWorldMatrix;
            float minimum=float.PositiveInfinity;
            for(int i=0;i<samples.Length;i++)minimum=Mathf.Min(minimum,Vector3.Dot(samples[i].World(matrices)-origin,normal));
            return minimum;
        }
    }
}
