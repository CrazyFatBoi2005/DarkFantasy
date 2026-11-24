using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Hints
{
    public sealed partial class HintWorldText
    {
        private Mesh keycapMesh;
        private Material keycapMaterial;

        private void UpdateKeycaps()
        {
            var info = tmp.textInfo;
            if (info.linkCount == 0)
            {
                if (keycapMesh != null) keycapMesh.Clear();
                return;
            }

            if (keycapMesh == null)
            {
                var shader = Resources.Load<Shader>("Hints/WorldHintKeycap");
                if (shader == null) return;

                var caps = new GameObject("World hint keycaps");
                caps.transform.SetParent(tmp.transform, false);
                caps.transform.localPosition = new Vector3(0f, 0f, .008f);
                keycapMesh = new Mesh { name = "World hint keycaps" };
                caps.AddComponent<MeshFilter>().sharedMesh = keycapMesh;
                keycapMaterial = new Material(shader) { name = "World hint keycaps" };
                var renderer = caps.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = keycapMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            var vertices = new List<Vector3>(info.linkCount * 4);
            var uv = new List<Vector2>(info.linkCount * 4);
            var sizes = new List<Vector2>(info.linkCount * 4);
            var triangles = new List<int>(info.linkCount * 6);
            for (int i = 0; i < info.linkCount; i++)
            {
                var link = info.linkInfo[i];
                int first = link.linkTextfirstCharacterIndex;
                int end = first + link.linkTextLength;
                while (first < end)
                {
                    int nextLine = first + 1;
                    while (nextLine < end && info.characterInfo[nextLine].lineNumber == info.characterInfo[first].lineNumber)
                        nextLine++;
                    AddKeycap(info, first, nextLine, vertices, uv, sizes, triangles);
                    first = nextLine;
                }
            }

            keycapMesh.Clear();
            keycapMesh.SetVertices(vertices);
            keycapMesh.SetUVs(0, uv);
            keycapMesh.SetUVs(1, sizes);
            keycapMesh.SetTriangles(triangles, 0);
        }

        private static void AddKeycap(TMP_TextInfo info, int first, int end, List<Vector3> vertices,
            List<Vector2> uv, List<Vector2> sizes, List<int> triangles)
        {
            var start = info.characterInfo[first];
            float em = start.ascender - start.descender;
            if (em <= 0f) return;

            float left = start.origin;
            float right = info.characterInfo[end - 1].xAdvance;
            float bottom = start.baseLine - .15f * em;
            float top = start.ascender - .09f * em;
            for (int i = first; i < end; i++)
            {
                var glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;
                left = Mathf.Min(left, glyph.bottomLeft.x);
                right = Mathf.Max(right, glyph.topRight.x);
                bottom = Mathf.Min(bottom, glyph.bottomLeft.y - .07f * em);
                top = Mathf.Max(top, glyph.topRight.y + .11f * em);
            }
            left -= .15f * em;
            right += .13f * em;
            float minWidth = (top - bottom) * .96f;
            float extra = Mathf.Max(0f, minWidth - (right - left)) * .5f;
            left -= extra;
            right += extra;

            int vertex = vertices.Count;
            vertices.Add(new Vector3(left, bottom));
            vertices.Add(new Vector3(right, bottom));
            vertices.Add(new Vector3(right, top));
            vertices.Add(new Vector3(left, top));
            uv.Add(Vector2.zero);
            uv.Add(Vector2.right);
            uv.Add(Vector2.one);
            uv.Add(Vector2.up);
            var aspect = new Vector2((right - left) / (top - bottom), 0f);
            for (int i = 0; i < 4; i++) sizes.Add(aspect);
            triangles.Add(vertex);
            triangles.Add(vertex + 1);
            triangles.Add(vertex + 2);
            triangles.Add(vertex);
            triangles.Add(vertex + 2);
            triangles.Add(vertex + 3);
        }
    }
}
