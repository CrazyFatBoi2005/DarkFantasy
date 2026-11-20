using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ControlHintArt : MaskableGraphic
    {
        private bool microphone, muted;

        public void Configure(bool isMicrophone, bool isMuted = false)
        {
            if (microphone == isMicrophone && muted == isMuted) return;
            microphone = isMicrophone; muted = isMuted;
            SetVerticesDirty();
        }

        // Temporary icons use the shared HUD's tint and integer pixel scale.
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (microphone)
            {
                Line(mesh, new Vector2(13, 3), new Vector2(13, 15), 6f);
                Line(mesh, new Vector2(6, 11), new Vector2(6, 18));
                Line(mesh, new Vector2(20, 11), new Vector2(20, 18));
                Line(mesh, new Vector2(6, 18), new Vector2(20, 18));
                Line(mesh, new Vector2(13, 18), new Vector2(13, 23));
                Line(mesh, new Vector2(8, 23), new Vector2(18, 23));
                if (muted) Line(mesh, new Vector2(3, 24), new Vector2(23, 2));
            }
            else
            {
                Line(mesh, new Vector2(3, 5), new Vector2(10, 2));
                Line(mesh, new Vector2(10, 2), new Vector2(17, 5));
                Line(mesh, new Vector2(17, 5), new Vector2(24, 2));
                Line(mesh, new Vector2(3, 23), new Vector2(10, 20));
                Line(mesh, new Vector2(10, 20), new Vector2(17, 23));
                Line(mesh, new Vector2(17, 23), new Vector2(24, 20));
                Line(mesh, new Vector2(3, 5), new Vector2(3, 23));
                Line(mesh, new Vector2(10, 2), new Vector2(10, 20));
                Line(mesh, new Vector2(17, 5), new Vector2(17, 23));
                Line(mesh, new Vector2(24, 2), new Vector2(24, 20));
            }
        }

        private void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width = 1.5f)
        {
            var rect = rectTransform.rect;
            from = new Vector2(rect.xMin + from.x * rect.width / 26f, rect.yMax - from.y * rect.height / 26f);
            to = new Vector2(rect.xMin + to.x * rect.width / 26f, rect.yMax - to.y * rect.height / 26f);
            Vector2 delta = to - from;
            var side = new Vector2(-delta.y, delta.x).normalized * width * rect.width / 52f;
            int start = mesh.currentVertCount;
            mesh.AddVert(from - side, color, Vector2.zero);
            mesh.AddVert(from + side, color, Vector2.zero);
            mesh.AddVert(to + side, color, Vector2.zero);
            mesh.AddVert(to - side, color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
