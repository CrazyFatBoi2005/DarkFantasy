using NUnit.Framework;
using UnityEngine;
using DarkFantasy.EditorTools;
namespace DarkFantasy.EditorTests
{
    public sealed class GroundSurfacePartitionTests
    {
        [Test]
        public void RemovesOnlyCoveredAreaAndKeepsColliderReference()
        {
            var source=new Mesh();var go=new GameObject("Partition test");Mesh result=null;
            try
            {
                source.vertices=new[]{new Vector3(-5,0,-5),new Vector3(5,0,-5),new Vector3(-5,0,5),new Vector3(5,0,5)};
                source.triangles=new[]{0,2,1,1,2,3};source.RecalculateBounds();
                var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=source;
                result=GroundSurfacePartition.SubtractXZ(source,Matrix4x4.identity,new[]{new Rect(-2,-2,4,4)});
                go.AddComponent<MeshFilter>().sharedMesh=result;
                Assert.AreSame(source,collider.sharedMesh);Assert.AreEqual(4,source.vertexCount);
                float area=0;var v=result.vertices;var t=result.triangles;
                for(int i=0;i<t.Length;i+=3)
                {
                    Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]];
                    area+=Vector3.Cross(b-a,c-a).magnitude*.5f;
                    Vector3 centre=(a+b+c)/3;
                    Assert.IsFalse(centre.x>-1.9999f&&centre.x<1.9999f&&centre.z>-1.9999f&&centre.z<1.9999f);
                }
                Assert.AreEqual(84,area,.001f);Assert.AreEqual(source.bounds,result.bounds);
            }
            finally{Object.DestroyImmediate(go);Object.DestroyImmediate(source);if(result!=null)Object.DestroyImmediate(result);}
        }
        [Test]
        public void AdjacentWorldFootprintsPartitionTranslatedScaledSourceWithoutRemovingExtraArea()
        {
            var source=new Mesh();Mesh result=null;
            try
            {
                source.vertices=new[]{new Vector3(-5,0,-5),new Vector3(5,0,-5),new Vector3(-5,0,5),new Vector3(5,0,5)};
                source.triangles=new[]{0,2,1,1,2,3};
                var matrix=Matrix4x4.TRS(new Vector3(10,3,-20),Quaternion.identity,new Vector3(2,1,2));
                result=GroundSurfacePartition.SubtractXZ(source,matrix,new[]{new Rect(6,-24,4,8),new Rect(10,-24,4,8)});
                float worldArea=0;var v=result.vertices;var t=result.triangles;
                for(int j=0;j<t.Length;j+=3)
                {
                    Vector3 a=matrix.MultiplyPoint3x4(v[t[j]]),b=matrix.MultiplyPoint3x4(v[t[j+1]]),c=matrix.MultiplyPoint3x4(v[t[j+2]]);
                    worldArea+=Vector3.Cross(b-a,c-a).magnitude*.5f;
                    var centre=(a+b+c)/3;
                    Assert.IsFalse(centre.x>6.0001f&&centre.x<13.9999f&&centre.z>-23.9999f&&centre.z<-16.0001f);
                }
                Assert.AreEqual(336,worldArea,.01f);
            }
            finally{Object.DestroyImmediate(source);if(result!=null)Object.DestroyImmediate(result);}
        }
    }
}
