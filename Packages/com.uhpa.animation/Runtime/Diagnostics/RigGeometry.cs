using UnityEngine;

namespace UHPA.Diagnostics
{
    public static class RigGeometry
    {
        public static bool TryMeasureWorldBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            var baked = new Mesh { name = "UHPA temporary geometry measurement" };
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMesh == null)
                        continue;
                    baked.Clear();
                    // Renderer bounds contain an animation envelope; baking measures the actual current body.
                    skin.BakeMesh(baked, true);
                    foreach (var vertex in baked.vertices)
                    {
                        var point = skin.transform.TransformPoint(vertex);
                        if (!found)
                        {
                            bounds = new Bounds(point, Vector3.zero);
                            found = true;
                        }
                        else
                            bounds.Encapsulate(point);
                    }
                }
                return found;
            }
            finally
            {
                if (Application.isPlaying)
                    Object.Destroy(baked);
                else
                    Object.DestroyImmediate(baked);
            }
        }
    }
}
