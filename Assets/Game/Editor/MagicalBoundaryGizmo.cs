using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    internal static class MagicalBoundaryGizmo
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected | GizmoType.Pickable)]
        private static void DrawWall(MagicalBoundaryContact wall, GizmoType gizmoType)
        {
            if (Camera.current == null || Camera.current.cameraType != CameraType.SceneView) return;
            if (!wall.TryGetComponent<BoxCollider>(out var box) || !box.enabled) return;

            var previousDepthTest = Handles.zTest;
            try
            {
                // Scene dressing can hide an invisible boundary from the level editor.
                Handles.zTest = CompareFunction.Always;
                using (new Handles.DrawingScope(Color.cyan, box.transform.localToWorldMatrix))
                    Handles.DrawWireCube(box.center, box.size);
            }
            finally
            {
                Handles.zTest = previousDepthTest;
            }
        }
    }
}
