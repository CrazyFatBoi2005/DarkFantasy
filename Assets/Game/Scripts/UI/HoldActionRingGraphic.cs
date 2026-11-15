using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    public sealed class HoldActionRingGraphic : MaskableGraphic
    {
        private const int Segments = 96;
        private static readonly Color Bone = new Color(241f / 255f, 230f / 255f, 204f / 255f);
        private HoldActionState state;
        private float radius, thickness;

        public void Present(HoldActionState value, float newRadius, float newThickness)
        {
            if (state.Ready == value.Ready && state.Progress == value.Progress &&
                state.Completed == value.Completed && radius == newRadius && thickness == newThickness) return;
            state = value; radius = newRadius; thickness = newThickness;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var track = Bone;
            track.a = state.Ready ? .50f : .22f;
            for (int i = 0; i < Segments; i++)
            {
                if (state.Ready || i % 8 < 4) AddArc(mesh, i, i + 1f, track);
                float filled = state.Progress * Segments;
                if ((state.Ready || state.Completed) && filled > i)
                {
                    var ink = Bone; ink.a = .95f;
                    AddArc(mesh, i, Mathf.Min(i + 1f, filled), ink);
                }
            }
        }

        private void AddArc(VertexHelper mesh, float from, float to, Color ink)
        {
            float a = (90f - from * 360f / Segments) * Mathf.Deg2Rad;
            float b = (90f - to * 360f / Segments) * Mathf.Deg2Rad;
            var start = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var end = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
            float inner = Mathf.Max(0f, radius - thickness * .5f), outer = radius + thickness * .5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start * inner, ink, Vector2.zero);
            mesh.AddVert(start * outer, ink, Vector2.zero);
            mesh.AddVert(end * outer, ink, Vector2.zero);
            mesh.AddVert(end * inner, ink, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
