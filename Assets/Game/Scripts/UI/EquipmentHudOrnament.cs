using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [RequireComponent(typeof(CanvasRenderer)), AddComponentMenu("Dark Fantasy/UI/Equipment ornament")]
    public sealed class EquipmentHudOrnament : MaskableGraphic
    {
        [SerializeField, Min(.25f)] private float stroke = .5f;
        private float axis = 267, offset = 124, cellWidth = 64;
        public void Configure(float center, float columnOffset, float width, Color tint)
        {
            axis = center; offset = columnOffset; cellWidth = width;
            color = tint; raycastTarget = false; SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float leftColumn = axis - offset, rightColumn = axis + offset;
            float left = leftColumn - cellWidth * .5f - 31, right = rightColumn + cellWidth * .5f + 31;
            Rail(mesh, left); Rail(mesh, right);
            for (int row = 0; row < 4; row++)
            {
                float y = 58 + row * 76;
                Diamond(mesh, left, y, 2.5f);
                Line(mesh, left + 3, y, leftColumn - cellWidth * .5f - 5, y, .7f);
                if (row == 3) continue;
                Diamond(mesh, right, y, 2.5f);
                Line(mesh, rightColumn + cellWidth * .5f + 5, y, right - 3, y, .7f);
            }

            Line(mesh, axis - 62, 334, axis - 8, 334, .7f);
            Line(mesh, axis + 8, 334, axis + 62, 334, .7f);
            Line(mesh, axis - 42, 337, axis - 12, 337, .35f);
            Line(mesh, axis + 12, 337, axis + 42, 337, .35f);
            Diamond(mesh, axis, 334, 4);
            Diamond(mesh, axis - 66, 334, 1.5f); Diamond(mesh, axis + 66, 334, 1.5f);
        }
        private void Rail(VertexHelper mesh, float x)
        {
            Line(mesh, x, 18, x, 311, .6f);
            Line(mesh, x - 2, 35, x - 2, 294, .2f);
            Line(mesh, x + 2, 35, x + 2, 294, .2f);
            Diamond(mesh, x, 13, 4); Diamond(mesh, x, 316, 4);
            Line(mesh, x - 5, 24, x + 5, 24, .5f);
            Line(mesh, x - 5, 305, x + 5, 305, .5f);
        }
        private void Diamond(VertexHelper mesh, float x, float y, float radius)
        {
            Line(mesh, x, y - radius, x + radius, y, .8f);
            Line(mesh, x + radius, y, x, y + radius, .8f);
            Line(mesh, x, y + radius, x - radius, y, .8f);
            Line(mesh, x - radius, y, x, y - radius, .8f);
        }
        private void Line(VertexHelper mesh, float x1, float y1, float x2, float y2, float alpha)
        {
            var rect = rectTransform.rect;
            var from = new Vector2(rect.xMin + x1, rect.yMax - y1);
            var to = new Vector2(rect.xMin + x2, rect.yMax - y2);
            var delta = to - from;
            if (delta.sqrMagnitude < .001f) return;
            var side = new Vector2(-delta.y, delta.x).normalized * stroke * .5f;
            Color tint = new Color(color.r, color.g, color.b, color.a * alpha);
            int start = mesh.currentVertCount;
            mesh.AddVert(from - side, tint, Vector2.zero); mesh.AddVert(from + side, tint, Vector2.zero);
            mesh.AddVert(to + side, tint, Vector2.zero); mesh.AddVert(to - side, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}