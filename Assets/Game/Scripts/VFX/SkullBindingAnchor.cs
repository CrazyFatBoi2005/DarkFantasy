using UnityEngine;

namespace DarkFantasy.VFX
{
    public static class SkullBindingAnchor
    {
        // Intersect the actual cranium, never the combined skull/jaw bounding-box floor.
        // Called only when the visible skull renderer changes; stored in skull-local space afterward.
        public static Vector3 ResolveLocal(Renderer skull, Vector3 spine, Vector3 backward)
        {
            Vector3 inside=skull.bounds.center+backward.normalized*skull.bounds.extents.magnitude*.18f;
            inside.y-=skull.bounds.extents.y*.18f;
            var filter=skull.GetComponent<MeshFilter>();
            var mesh=filter?filter.sharedMesh:null;
            if(!mesh||!mesh.isReadable)return skull.transform.InverseTransformPoint(inside);
            Vector3 start=skull.transform.InverseTransformPoint(spine);
            Vector3 end=skull.transform.InverseTransformPoint(inside);
            Vector3 ray=end-start;
            var vertices=mesh.vertices;var triangles=mesh.triangles;
            float closest=float.PositiveInfinity;
            for(int i=0;i<triangles.Length;i+=3)
            {
                Vector3 a=vertices[triangles[i]],e1=vertices[triangles[i+1]]-a,e2=vertices[triangles[i+2]]-a;
                Vector3 p=Vector3.Cross(ray,e2);float determinant=Vector3.Dot(e1,p);
                if(Mathf.Abs(determinant)<1e-8f)continue;
                float inverse=1/determinant;Vector3 t=start-a;
                float u=Vector3.Dot(t,p)*inverse;if(u<0||u>1)continue;
                Vector3 q=Vector3.Cross(t,e1);float v=Vector3.Dot(ray,q)*inverse;if(v<0||u+v>1)continue;
                float distance=Vector3.Dot(e2,q)*inverse;
                if(distance>=0&&distance<=1&&distance<closest)closest=distance;
            }
            if(float.IsPositiveInfinity(closest))return end;
            Vector3 surface=skull.transform.TransformPoint(start+ray*closest);
            // Small inset prevents a daylight gap when the endpoint is filtered or the skull turns.
            return skull.transform.InverseTransformPoint(surface+(inside-spine).normalized*.012f);
        }
    }
}
