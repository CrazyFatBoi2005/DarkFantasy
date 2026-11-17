using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EquipmentGothicGraphic : MaskableGraphic
    {
        [SerializeField] private bool arch;
        [SerializeField, Min(.25f)] private float stroke = .55f;

        public void Configure(Color tint, bool characterArch)
        {
            color = tint; arch = characterArch; raycastTarget = false; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            if (r.width < 20 || r.height < 40) return;
            if (arch)
            {
                Portal(mesh, r.min + new Vector2(4, 9), r.max - new Vector2(4, 5), 1);
                Portal(mesh, r.min + new Vector2(9, 13), r.max - new Vector2(9, 11), .4f);
                float x = r.center.x;
                Line(mesh, new Vector2(x - 34, r.yMin + 5), new Vector2(x + 34, r.yMin + 5), .65f);
                Line(mesh, new Vector2(x - 20, r.yMin + 2), new Vector2(x + 20, r.yMin + 2), .4f);
                return;
            }
            var min = r.min + new Vector2(5, 33);
            var max = r.max - new Vector2(5, 43);
            Rect(mesh, min, max, .7f);
            Rect(mesh, min + Vector2.one * 3, max - Vector2.one * 3, .25f);
            Corner(mesh, new Vector2(min.x, min.y), Vector2.one);
            Corner(mesh, new Vector2(min.x, max.y), new Vector2(1, -1));
            Corner(mesh, new Vector2(max.x, min.y), new Vector2(-1, 1));
            Corner(mesh, new Vector2(max.x, max.y), -Vector2.one);
        }

        private void Portal(VertexHelper mesh, Vector2 min, Vector2 max, float alpha)
        {
            float center = (min.x + max.x) * .5f;
            float spring = max.y - (max.x - min.x) * .53f;
            Line(mesh, min, new Vector2(min.x, spring), alpha);
            Line(mesh, new Vector2(max.x, min.y), new Vector2(max.x, spring), alpha);
            Curve(mesh, new Vector2(min.x, spring), new Vector2(min.x, max.y - 22), new Vector2(center, max.y), alpha);
            Curve(mesh, new Vector2(max.x, spring), new Vector2(max.x, max.y - 22), new Vector2(center, max.y), alpha);
            foreach (float x in new[] { min.x, max.x })
            {
                Line(mesh, new Vector2(x - 3, spring - 3), new Vector2(x + 3, spring - 3), alpha);
                Line(mesh, new Vector2(x - 3, min.y + 6), new Vector2(x + 3, min.y + 6), alpha);
            }
        }
        private void Corner(VertexHelper mesh, Vector2 origin, Vector2 direction)
        {
            Vector2 P(float x, float y) => origin + Vector2.Scale(new Vector2(x, y), direction);
            Line(mesh, P(0, 18), P(0, 0), 1);
            Line(mesh, P(0, 0), P(18, 0), 1);
            Curve(mesh, P(3, 16), P(4, 4), P(16, 3), 1);
            Curve(mesh, P(4, 22), P(11, 15), P(12, 5), .65f);
            Line(mesh, P(12, 5), P(8, 10), .65f);
        }
        private void Curve(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, float alpha)
        {
            var last = a;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                var point = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
                Line(mesh, last, point, alpha); last = point;
            }
        }
        private void Rect(VertexHelper mesh, Vector2 a, Vector2 b, float alpha)
        {
            Line(mesh, a, new Vector2(b.x, a.y), alpha); Line(mesh, new Vector2(b.x, a.y), b, alpha);
            Line(mesh, b, new Vector2(a.x, b.y), alpha); Line(mesh, new Vector2(a.x, b.y), a, alpha);
        }
        private void Line(VertexHelper mesh, Vector2 a, Vector2 b, float alpha)
        {
            var d = b - a; if (d.sqrMagnitude < .001f) return;
            var side = new Vector2(-d.y, d.x).normalized * stroke * .5f;
            var tint = new Color(color.r, color.g, color.b, color.a * alpha);
            int i = mesh.currentVertCount;
            mesh.AddVert(a - side, tint, Vector2.zero); mesh.AddVert(a + side, tint, Vector2.zero);
            mesh.AddVert(b + side, tint, Vector2.zero); mesh.AddVert(b - side, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2); mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
