using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EquipmentBackdropGraphic : MaskableGraphic
    {
        [SerializeField, Range(0, 1)] private float center = .35f;
        [SerializeField, Range(0, 1)] private float edgeOpacity = .78f;
        private float bottom = .1f, top = .9f;
        public void SetFrame(float value, float lower, float upper)
        {
            value = Mathf.Clamp01(value);
            lower = Mathf.Clamp(lower, 0, .45f); upper = Mathf.Clamp(upper, .55f, 1);
            if (Mathf.Abs(value - center) < .0001f && Mathf.Abs(lower - bottom) < .0001f && Mathf.Abs(upper - top) < .0001f) return;
            center = value; bottom = lower; top = upper; SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); raycastTarget = false;
            var r = rectTransform.rect;
            const int columns = 64, rows = 12;
            for (int y = 0; y <= rows + 2; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns;
                    float v = y == 0 ? 0 : y == rows + 2 ? 1 : Mathf.Lerp(bottom, top, (y - 1) / (float)rows);
                    float horizontal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.065f, .27f, Mathf.Abs(u - center)));
                    float vertical = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .5f, Mathf.Abs(Mathf.InverseLerp(bottom, top, v) - .5f)));
                    float alpha = Mathf.Lerp(.04f, edgeOpacity, Mathf.Max(horizontal, vertical * .7f));
                    if (y <= 1 || y >= rows + 1) alpha = 1;
                    mesh.AddVert(new Vector2(Mathf.Lerp(r.xMin, r.xMax, u), Mathf.Lerp(r.yMin, r.yMax, v)),
                        new Color(.018f, .021f, .028f, alpha), Vector2.zero);
                }
            for (int y = 0; y < rows + 2; y++)
                for (int x = 0; x < columns; x++)
                {
                    int i = y * (columns + 1) + x;
                    mesh.AddTriangle(i, i + columns + 1, i + 1);
                    mesh.AddTriangle(i + 1, i + columns + 1, i + columns + 2);
                }
        }
    }
}
