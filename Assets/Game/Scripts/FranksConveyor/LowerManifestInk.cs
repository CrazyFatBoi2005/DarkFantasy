using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.FranksConveyor
{
    internal sealed class LowerManifestInk : Text
    {
        private Vector2 topLeft, topRight, bottomLeft, bottomRight;

        internal void SetCorners(Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight)
        {
            if (this.topLeft == topLeft && this.topRight == topRight &&
                this.bottomLeft == bottomLeft && this.bottomRight == bottomRight) return;
            this.topLeft = topLeft;
            this.topRight = topRight;
            this.bottomLeft = bottomLeft;
            this.bottomRight = bottomRight;
            // Stable reference area for font shaping and wrapping, independent of the projected trapezoid.
            rectTransform.sizeDelta = new Vector2(630, 84);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            base.OnPopulateMesh(toFill);
            UIVertex vertex = default;
            Rect source = rectTransform.rect;
            for (int i = 0; i < toFill.currentVertCount; i++)
            {
                toFill.PopulateUIVertex(ref vertex, i);
                float x = Mathf.InverseLerp(source.xMin, source.xMax, vertex.position.x);
                float y = Mathf.InverseLerp(source.yMax, source.yMin, vertex.position.y);
                vertex.position = Vector2.Lerp(Vector2.Lerp(topLeft, topRight, x), Vector2.Lerp(bottomLeft, bottomRight, x), y);
                toFill.SetUIVertex(vertex, i);
            }
        }
    }
}
