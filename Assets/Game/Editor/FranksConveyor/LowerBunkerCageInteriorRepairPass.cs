using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Repairs the audited Cage asset's obstructed +Z interior without changing its imported source.</summary>
    public static class LowerBunkerCageInteriorRepairPass
    {
        private const string Generated = "Assets/Game/Art/LowerBunkerAccents/Generated";
        private const string Output = "output/franks-lower-accents";

        private struct Vertex
        {
            internal Vector3 p,n;
            internal Vector4 tangent;
            internal Vector2 uv;
            internal static Vertex Mix(Vertex a, Vertex b, float t) => new Vertex
            {
                p=Vector3.LerpUnclamped(a.p,b.p,t), n=Vector3.LerpUnclamped(a.n,b.n,t).normalized,
                tangent=Vector4.LerpUnclamped(a.tangent,b.tangent,t), uv=Vector2.LerpUnclamped(a.uv,b.uv,t)
            };
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Repair imported cage interior")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use stable Edit Mode.");
            string sourcePath = Generated + "/Cage.asset";
            string prefabPath = Generated + "/Cage.prefab";
            string repairPath = Generated + "/CageInteriorRepair.asset";
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(sourcePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/Cage.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Black_iron.mat");
            if (!source || !source.isReadable || !prefab || !atlas || !iron || source.subMeshCount != 1)
                throw new InvalidOperationException("Import the original readable Cage and atlas first.");
            var size = source.bounds.size;
            if (Vector3.Distance(size,new Vector3(.980f,1f,.950f)) > .05f)
                throw new InvalidOperationException("Cage shape differs from the audited source; do not apply the fixed interior envelope.");
            var before = CountDepthHits(source);
            if (before < 20) throw new InvalidOperationException($"The audited internal sheet was not present ({before} early samples).");

            var repaired = Build(source, out int clipped);
            int after = CountDepthHits(repaired);
            if (after != 0)
            {
                Object.DestroyImmediate(repaired);
                throw new InvalidOperationException($"Interior repair still blocks {after} deep central samples.");
            }

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(repairPath);
            if (existing)
            {
                EditorUtility.CopySerialized(repaired,existing);
                Object.DestroyImmediate(repaired);
                repaired = existing;
                EditorUtility.SetDirty(repaired);
            }
            else AssetDatabase.CreateAsset(repaired,repairPath);

            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                contents.GetComponent<MeshFilter>().sharedMesh = repaired;
                contents.GetComponent<MeshRenderer>().sharedMaterials = new[] { atlas,iron };
                if (!PrefabUtility.SaveAsPrefabAsset(contents,prefabPath))
                    throw new IOException("Could not save repaired Cage prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"/cage-repair.txt",
                $"Source remains {sourcePath}. Repaired prefab uses {repairPath}.\n" +
                $"Clipped source triangles intersecting the interior={clipped}; shell triangles={repaired.GetIndexCount(0)/3}; matte lining triangles={repaired.GetIndexCount(1)/3}.\n" +
                $"Rays stopped before the original rear wall at 88% cage depth: before={before}/63, after={after}/63. +Z front preserved.\n" +
                "Native image review pending. ImportAll refreshes the original prefab; run this repair after reimporting Cage.\n");
            Debug.Log("[DarkFantasy] Cleared cage interior; see " + Output + "/cage-repair.txt.");
        }

        private static Mesh Build(Mesh source,out int clipped)
        {
            var positions=source.vertices;
            var normals=source.normals;
            var tangents=source.tangents;
            var tex=source.uv;
            var input=source.GetTriangles(0);
            var vertices=new List<Vertex>();
            var shell=new List<int>();
            var lining=new List<int>();
            var min=new Vector3(-.321f,.087f,-.371f);
            var max=new Vector3(.321f,.804f,.378f);
            Vertex At(int i) => new Vertex {p=positions[i], n=normals[i], tangent=tangents.Length==positions.Length?tangents[i]:new Vector4(1,0,0,1), uv=tex[i]};
            void Polygon(IReadOnlyList<Vertex> polygon,List<int> slot)
            {
                if(polygon.Count<3)return;
                int start=vertices.Count;
                vertices.AddRange(polygon);
                for(int j=1;j+1<polygon.Count;j++)
                {
                    if(Vector3.Cross(polygon[j].p-polygon[0].p,polygon[j+1].p-polygon[0].p).sqrMagnitude<1e-13f)continue;
                    slot.Add(start);slot.Add(start+j);slot.Add(start+j+1);
                }
            }
            clipped=0;
            for(int i=0;i<input.Length;i+=3)
            {
                var a=At(input[i]);var b=At(input[i+1]);var c=At(input[i+2]);
                var poly=new List<Vertex>{a,b,c};
                Vector3 lo=Vector3.Min(a.p,Vector3.Min(b.p,c.p));
                Vector3 hi=Vector3.Max(a.p,Vector3.Max(b.p,c.p));
                if(lo.x>=max.x||hi.x<=min.x||lo.y>=max.y||hi.y<=min.y||lo.z>=max.z||hi.z<=min.z)
                {Polygon(poly,shell);continue;}
                var outside=new List<List<Vertex>>(6);
                for(int plane=0;plane<6&&poly.Count>0;plane++)
                {
                    int axis=plane/2;
                    bool low=plane%2==0;
                    float edge=low?min[axis]:max[axis];
                    Cut(poly,axis,edge,low,out var inner,out var outer);
                    if(outer.Count>=3)outside.Add(outer);
                    poly=inner;
                }
                if(poly.Count<3){Polygon(new[]{a,b,c},shell);continue;}
                clipped++;
                foreach(var part in outside)Polygon(part,shell);
            }

            // The new faces are fully behind the existing front rails and use a separate matte material.
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                Vector3 n=Vector3.Cross(b-a,c-a).normalized;
                Vector3 tangent=(b-a).normalized;
                Vertex Make(Vector3 p,Vector2 uv) => new Vertex{p=p,n=n,tangent=new Vector4(tangent.x,tangent.y,tangent.z,1),uv=uv};
                Polygon(new[]{Make(a,Vector2.zero),Make(b,Vector2.right),Make(c,Vector2.one),Make(d,Vector2.up)},lining);
            }
            const float x=.322f, y0=.086f, y1=.806f, back=-.377f, front=.377f;
            Quad(new Vector3(-x,y0,back),new Vector3(x,y0,back),new Vector3(x,y1,back),new Vector3(-x,y1,back));
            Quad(new Vector3(-x,y0,front),new Vector3(-x,y0,back),new Vector3(-x,y1,back),new Vector3(-x,y1,front));
            Quad(new Vector3(x,y0,back),new Vector3(x,y0,front),new Vector3(x,y1,front),new Vector3(x,y1,back));
            Quad(new Vector3(-x,y0,back),new Vector3(-x,y0,front),new Vector3(x,y0,front),new Vector3(x,y0,back));
            Quad(new Vector3(-x,y1,front),new Vector3(-x,y1,back),new Vector3(x,y1,back),new Vector3(x,y1,front));

            var mesh=new Mesh {name="Cage | original exterior and clear lined interior",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(vertices.Select(v=>v.p).ToList());
            mesh.SetNormals(vertices.Select(v=>v.n).ToList());
            mesh.SetTangents(vertices.Select(v=>v.tangent).ToList());
            mesh.SetUVs(0,vertices.Select(v=>v.uv).ToList());
            mesh.subMeshCount=2;
            mesh.SetTriangles(shell,0,false);
            mesh.SetTriangles(lining,1,false);
            mesh.bounds=source.bounds;
            return mesh;
        }

        private static void Cut(List<Vertex> input,int axis,float edge,bool low,out List<Vertex> inner,out List<Vertex> outer)
        {
            inner=new List<Vertex>();outer=new List<Vertex>();
            for(int i=0;i<input.Count;i++)
            {
                var a=input[i];var b=input[(i+1)%input.Count];
                float da=(a.p[axis]-edge)*(low?1:-1),db=(b.p[axis]-edge)*(low?1:-1);
                if(da>=0)inner.Add(a);else outer.Add(a);
                if((da>=0)==(db>=0))continue;
                var crossing=Vertex.Mix(a,b,da/(da-db));
                inner.Add(crossing);outer.Add(crossing);
            }
        }

        private static int CountDepthHits(Mesh mesh)
        {
            var v=mesh.vertices;
            var triangles=mesh.triangles;
            int blocked=0;
            float near=mesh.bounds.max.z, far=near-mesh.bounds.size.z*.88f;
            for(int row=0;row<7;row++)
            for(int col=0;col<9;col++)
            {
                float x=Mathf.Lerp(-.25f,.25f,col/8f),y=Mathf.Lerp(.20f,.669f,row/6f);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var a=v[triangles[i]];var u=v[triangles[i+1]]-a;var w=v[triangles[i+2]]-a;
                    float det=u.x*w.y-u.y*w.x;
                    if(Mathf.Abs(det)<1e-8f)continue;
                    float dx=x-a.x,dy=y-a.y;
                    float f=(dx*w.y-dy*w.x)/det,g=(u.x*dy-u.y*dx)/det;
                    if(f<0||g<0||f+g>1)continue;
                    float z=a.z+f*u.z+g*w.z;
                    if(z<far||z>near+.001f)continue;
                    blocked++;
                    break;
                }
            }
            return blocked;
        }
    }
}
