using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Dark Fantasy/UI/Equipment frame")]
    public sealed class EquipmentFrameGraphic : MaskableGraphic
    {
        [SerializeField, Min(.25f)] private float stroke = .5f;
        [SerializeField, Min(0f)] private float ornamentSize = 7f;
        [SerializeField] private bool doubleRule = true;

        public void Configure(Color tint, float width, float ornament, bool innerRule)
        {
            color = tint; stroke = width; ornamentSize = ornament; doubleRule = innerRule;
            raycastTarget = false; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (rect.width < stroke * 2 || rect.height < stroke * 2) return;
            float inset = stroke * .5f;
            var min = rect.min + Vector2.one * inset;
            var max = rect.max - Vector2.one * inset;
            Rectangle(mesh, min, max, color);
            if (doubleRule && Mathf.Min(rect.width, rect.height) > 20)
                Rectangle(mesh, min + Vector2.one * 2, max - Vector2.one * 2, Tint(.42f));
            float size = Mathf.Min(ornamentSize, Mathf.Min(rect.width, rect.height) * .22f);
            if (size <= 0) return;
            Corner(mesh, new Vector2(min.x, max.y), new Vector2(1, -1), size);
            Corner(mesh, max, new Vector2(-1, -1), size);
            Corner(mesh, min, Vector2.one, size);
            Corner(mesh, new Vector2(max.x, min.y), new Vector2(-1, 1), size);
        }

        private Color Tint(float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);
        private void Rectangle(VertexHelper mesh, Vector2 min, Vector2 max, Color tint)
        {
            Line(mesh, min, new Vector2(max.x, min.y), tint);
            Line(mesh, new Vector2(max.x, min.y), max, tint);
            Line(mesh, max, new Vector2(min.x, max.y), tint);
            Line(mesh, new Vector2(min.x, max.y), min, tint);
        }
        private void Corner(VertexHelper mesh, Vector2 origin, Vector2 direction, float size)
        {
            CornerLine(mesh, origin, direction, Vector2.zero, Vector2.one * size);
            CornerLine(mesh, origin, direction, new Vector2(size, 0), new Vector2(2, 2));
            CornerLine(mesh, origin, direction, new Vector2(2, 2), new Vector2(0, size));
            CornerLine(mesh, origin, direction, new Vector2(size * .7f, 2), new Vector2(2, size * .7f));
            CornerLine(mesh, origin, direction, new Vector2(size, size * .55f), Vector2.one * size);
            CornerLine(mesh, origin, direction, Vector2.one * size, new Vector2(size * .55f, size));
        }
        private void CornerLine(VertexHelper mesh, Vector2 origin, Vector2 direction, Vector2 from, Vector2 to)
            => Line(mesh, origin + Vector2.Scale(direction, from), origin + Vector2.Scale(direction, to), color);
        private void Line(VertexHelper mesh, Vector2 from, Vector2 to, Color tint)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < .001f) return;
            var side = new Vector2(-delta.y, delta.x).normalized * stroke * .5f;
            int start = mesh.currentVertCount;
            mesh.AddVert(from - side, tint, Vector2.zero);
            mesh.AddVert(from + side, tint, Vector2.zero);
            mesh.AddVert(to + side, tint, Vector2.zero);
            mesh.AddVert(to - side, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}