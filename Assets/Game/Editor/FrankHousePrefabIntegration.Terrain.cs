using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHousePrefabIntegration
    {
        static void CutBasement(GameObject house)
        {
            var ground=GameObject.Find("Relief | Continuous authoritative terrain");
            var filter=ground.GetComponent<MeshFilter>();
            var source=filter.sharedMesh;
            var lo=ground.transform.InverseTransformPoint(house.transform.TransformPoint(new Vector3(-1.80f,0,-4.83f)));
            var hi=ground.transform.InverseTransformPoint(house.transform.TransformPoint(new Vector3(8.95f,0,1.81f)));
            if(Quaternion.Angle(ground.transform.rotation,Quaternion.identity)>.001f)throw new InvalidOperationException("Expected axis-aligned farm terrain.");
            var cut=new Rect(lo.x,lo.z,hi.x-lo.x,hi.z-lo.z);
            var result=CutGround(source,cut);
            string path=Art+"/ConveyorTerrainWithHouseBasement.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved){EditorUtility.CopySerialized(result,saved);Object.DestroyImmediate(result);result=saved;EditorUtility.SetDirty(saved);}
            else AssetDatabase.CreateAsset(result,path);
            filter.sharedMesh=result;ground.GetComponent<MeshCollider>().sharedMesh=result;
        }

        // Partition only triangles that meet the cellar; retain untouched vertex channels and indices elsewhere.
        public static Mesh CutGround(Mesh source,Rect hole)
        {
            var vertices=source.vertices.ToList();
            var channels=new List<Vector4>[8];
            for(int ch=0;ch<8;ch++){channels[ch]=new List<Vector4>();source.GetUVs(ch,channels[ch]);}
            var normals=source.normals.ToList();var tangents=source.tangents.ToList();var colors=source.colors.ToList();
            var submeshes=new List<int>[source.subMeshCount];
            int Intersection(int a,int b,float t)
            {
                int id=vertices.Count;vertices.Add(Vector3.LerpUnclamped(vertices[a],vertices[b],t));
                if(normals.Count>0)normals.Add(Vector3.LerpUnclamped(normals[a],normals[b],t).normalized);
                if(tangents.Count>0)tangents.Add(Vector4.LerpUnclamped(tangents[a],tangents[b],t));
                if(colors.Count>0)colors.Add(Color.LerpUnclamped(colors[a],colors[b],t));
                foreach(var uv in channels)if(uv.Count>0)uv.Add(Vector4.LerpUnclamped(uv[a],uv[b],t));
                return id;
            }
            float Distance(int id,int plane)
            {
                var p=vertices[id];
                return plane==0 ? p.x-hole.xMin : plane==1 ? hole.xMax-p.x : plane==2 ? p.z-hole.yMin : hole.yMax-p.z;
            }
            void Split(List<int> polygon,int plane,out List<int> inside,out List<int> outside)
            {
                inside=new List<int>();outside=new List<int>();
                for(int i=0;i<polygon.Count;i++)
                {
                    int a=polygon[i],b=polygon[(i+1)%polygon.Count];float da=Distance(a,plane),db=Distance(b,plane);
                    if(da>=0)inside.Add(a);else outside.Add(a);
                    if((da<0)!=(db<0)){int v=Intersection(a,b,da/(da-db));inside.Add(v);outside.Add(v);}
                }
            }
            void Triangulate(List<int> polygon,List<int> output)
            {
                for(int i=1;i+1<polygon.Count;i++)
                {
                    var cross=Vector3.Cross(vertices[polygon[i]]-vertices[polygon[0]],vertices[polygon[i+1]]-vertices[polygon[0]]);
                    if(cross.sqrMagnitude<1e-12f)continue;
                    output.Add(polygon[0]);output.Add(polygon[i]);output.Add(polygon[i+1]);
                }
            }
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var output=submeshes[sub]=new List<int>();var triangles=source.GetTriangles(sub);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    if(Enumerable.Range(0,4).Any(plane=>Distance(a,plane)<=0&&Distance(b,plane)<=0&&Distance(c,plane)<=0))
                    {output.Add(a);output.Add(b);output.Add(c);continue;}
                    var remaining=new List<int>{a,b,c};
                    for(int plane=0;plane<4&&remaining.Count>=3;plane++)
                    {Split(remaining,plane,out var inside,out var outside);Triangulate(outside,output);remaining=inside;}
                }
            }
            var result=new Mesh{name=source.name+" | house basement cut",indexFormat=IndexFormat.UInt32};
            result.SetVertices(vertices);if(normals.Count>0)result.SetNormals(normals);if(tangents.Count>0)result.SetTangents(tangents);
            if(colors.Count>0)result.SetColors(colors);
            for(int ch=0;ch<8;ch++)if(channels[ch].Count>0)result.SetUVs(ch,channels[ch]);
            result.subMeshCount=source.subMeshCount;for(int sub=0;sub<submeshes.Length;sub++)result.SetTriangles(submeshes[sub],sub);
            result.RecalculateBounds();return result;
        }
    }
}
