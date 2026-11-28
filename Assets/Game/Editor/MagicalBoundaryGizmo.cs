using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    internal static class MagicalBoundaryGizmo
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected | GizmoType.Pickable)]
        private static void DrawWall(MagicalBoundaryContact wall, GizmoType gizmoType)
        {
            if (Camera.current == null || Camera.current.cameraType != CameraType.SceneView) return;
            if (!wall.TryGetComponent<BoxCollider>(out var box) || !box.enabled) return;

            var previousMatrix = Gizmos.matrix;
            var previousColor = Gizmos.color;
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }
    }
}
