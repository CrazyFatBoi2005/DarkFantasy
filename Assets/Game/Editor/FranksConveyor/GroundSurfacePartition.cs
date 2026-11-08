using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
    /// <summary>Subtract authored skin footprints from a retained renderer, without touching its collider mesh.</summary>
    public static class GroundSurfacePartition
    {
        public static readonly Rect[] OwnedFootprints = {
            new Rect(-29, -108, 58, 108 - 89.36f),
            new Rect(-32, -89.36f, 64, 89.36f - 34),
            new Rect(-32, -34, 64, 31)
        };
        struct Vertex
        {
            public Vector3 world;
            public Vector2 uv, route;
            public static Vertex Between(Vertex a, Vertex b, float t) => new Vertex {
                world = Vector3.LerpUnclamped(a.world,b.world,t),
                uv = Vector2.LerpUnclamped(a.uv,b.uv,t), route = Vector2.LerpUnclamped(a.route,b.route,t)
            };
        }
        public static Mesh SubtractXZ(Mesh source, Matrix4x4 localToWorld, Rect[] footprints)
        {
            if(source==null)throw new ArgumentNullException(nameof(source));
            var input=source.vertices;var uv=source.uv;var route=source.uv2;var triangles=source.triangles;
            var output=new List<Vector3>();var outputUV=new List<Vector2>();var outputRoute=new List<Vector2>();var indices=new List<int>();
            Matrix4x4 inverse=localToWorld.inverse;
            for(int i=0;i<triangles.Length;i+=3)
            {
                var polygon=new List<Vertex>();
                for(int j=0;j<3;j++){int n=triangles[i+j];polygon.Add(new Vertex{world=localToWorld.MultiplyPoint3x4(input[n]),uv=uv.Length==input.Length?uv[n]:Vector2.zero,route=route.Length==input.Length?route[n]:Vector2.zero});}
                var fragments=new List<List<Vertex>>{polygon};
                foreach(Rect rectangle in footprints)
                {
                    var next=new List<List<Vertex>>();
                    foreach(var fragment in fragments)SubtractRectangle(fragment,rectangle,next);
                    fragments=next;if(fragments.Count==0)break;
                }
                foreach(var fragment in fragments)
                {
                    for(int j=1;j<fragment.Count-1;j++)
                    {
                        var a=fragment[0];var b=fragment[j];var c=fragment[j+1];
                        if(Vector3.Cross(b.world-a.world,c.world-a.world).sqrMagnitude<1e-12f)continue;
                        int start=output.Count;
                        foreach(var v in new[]{a,b,c}){output.Add(inverse.MultiplyPoint3x4(v.world));outputUV.Add(v.uv);outputRoute.Add(v.route);}
                        indices.Add(start);indices.Add(start+1);indices.Add(start+2);
                    }
                }
            }
            var mesh=new Mesh{name=source.name+" exterior only"};
            if(output.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(output);mesh.SetUVs(0,outputUV);mesh.SetUVs(1,outputRoute);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static void SubtractRectangle(List<Vertex> polygon,Rect rect,List<List<Vertex>> outside)
        {
            var remaining=polygon;
            for(int plane=0;plane<4&&remaining.Count>=3;plane++)
            {
                var fragment=Clip(remaining,rect,plane,false);if(fragment.Count>=3)outside.Add(fragment);
                remaining=Clip(remaining,rect,plane,true);
            }
            // The remaining polygon lies inside all four planes and is the redundant covered area.
        }
        static float Distance(Vertex v,Rect rect,int plane)
        {
            switch(plane){case 0:return v.world.x-rect.xMin;case 1:return rect.xMax-v.world.x;case 2:return v.world.z-rect.yMin;default:return rect.yMax-v.world.z;}
        }
        static List<Vertex> Clip(List<Vertex> input,Rect rect,int plane,bool keepInside)
        {
            var output=new List<Vertex>();if(input.Count==0)return output;
            Vertex previous=input[input.Count-1];float pd=Distance(previous,rect,plane);bool pin=keepInside?pd>=0:pd<=0;
            foreach(var current in input)
            {
                float cd=Distance(current,rect,plane);bool cin=keepInside?cd>=0:cd<=0;
                if(cin!=pin)output.Add(Vertex.Between(previous,current,pd/(pd-cd)));
                if(cin)output.Add(current);
                previous=current;pd=cd;pin=cin;
            }
            return output;
        }
    }
}
