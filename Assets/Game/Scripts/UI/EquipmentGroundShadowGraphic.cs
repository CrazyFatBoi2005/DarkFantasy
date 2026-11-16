using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    // A UI-only contact cue grounds the isolated portrait without changing world geometry or lights.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EquipmentGroundShadowGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); raycastTarget = false;
            var rect = rectTransform.rect;
            mesh.AddVert(rect.center, new Color(0, 0, 0, .48f), Vector2.zero);
            const int sides = 24;
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    var point = rect.center + Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), rect.size * (ring == 1 ? .24f : .5f));
                    mesh.AddVert(point, new Color(0, 0, 0, ring == 1 ? .27f : 0), Vector2.zero);
                }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                mesh.AddTriangle(0, 1 + i, 1 + next);
                mesh.AddTriangle(1 + i, 1 + sides + i, 1 + sides + next);
                mesh.AddTriangle(1 + i, 1 + sides + next, 1 + next);
            }
        }
    }
}
