using UnityEngine;

namespace DarkFantasy.Items
{
    public static class GripSurfacePicker
    {
        // Held colliders are disabled. Pick the visible mesh without changing gameplay physics.
        public static bool Pick(HeldItem item, Ray ray, out Vector3 point)
        {
            point = Vector3.zero; float nearest = float.PositiveInfinity;
            foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh; var renderer = filter.GetComponent<Renderer>();
                if (!mesh || !mesh.isReadable || !renderer || !renderer.enabled || !filter.gameObject.activeInHierarchy) continue;
                if (renderer.sharedMaterial && renderer.sharedMaterial.shader.name.Contains("Billboard")) continue;
                var vertices = mesh.vertices; var triangles = mesh.triangles;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a=filter.transform.TransformPoint(vertices[triangles[i]]);
                    var b=filter.transform.TransformPoint(vertices[triangles[i+1]]);
                    var c=filter.transform.TransformPoint(vertices[triangles[i+2]]);
                    if (RayTriangle(ray,a,b,c,out float distance) && distance < nearest)
                    { nearest=distance; point=item.transform.InverseTransformPoint(ray.GetPoint(distance)); }
                }
            }
            return !float.IsPositiveInfinity(nearest);
        }
        public static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            distance=0;var e1=b-a;var e2=c-a;var cross=Vector3.Cross(ray.direction,e2);
            float det=Vector3.Dot(e1,cross);if(Mathf.Abs(det)<.0000001f)return false;
            float inv=1/det;var delta=ray.origin-a;float u=Vector3.Dot(delta,cross)*inv;if(u<0||u>1)return false;
            var q=Vector3.Cross(delta,e1);float v=Vector3.Dot(ray.direction,q)*inv;if(v<0||u+v>1)return false;
            distance=Vector3.Dot(e2,q)*inv;return distance>=0;
        }
    }
}
