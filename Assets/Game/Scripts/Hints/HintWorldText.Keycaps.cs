using System;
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
        private Vector3[] keycapOffsets = Array.Empty<Vector3>();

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

                var caps = DarkFantasy.UI.UiPrefabLibrary.InstantiateObject("WorldKeycaps",tmp.transform);
                caps.name = "World hint keycaps";
                caps.transform.localPosition = new Vector3(0f, 0f, .008f);
                keycapMesh = new Mesh { name = "World hint keycaps" };
                caps.GetComponent<MeshFilter>().sharedMesh = keycapMesh;
                keycapMaterial = new Material(shader) { name = "World hint keycaps" };
                var renderer = caps.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = keycapMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            var vertices = new List<Vector3>(info.linkCount * 4);
            var uv = new List<Vector2>(info.linkCount * 4);
            var sizes = new List<Vector2>(info.linkCount * 4);
            var triangles = new List<int>(info.linkCount * 6);
            if (keycapOffsets.Length < info.characterCount) Array.Resize(ref keycapOffsets, info.characterCount);
            Array.Clear(keycapOffsets, 0, info.characterCount);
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
            if (ApplyGlyphOffsets(info, Time.unscaledTime, Phase != HintTextPhase.Hidden))
                tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        private void AddKeycap(TMP_TextInfo info, int first, int end, List<Vector3> vertices,
            List<Vector2> uv, List<Vector2> sizes, List<int> triangles)
        {
            var start = info.characterInfo[first];
            float em = start.ascender - start.descender;
            if (em <= 0f) return;

            float left = start.origin;
            float right = info.characterInfo[end - 1].xAdvance;
            float bottom = start.baseLine - .15f * em;
            float top = start.ascender - .09f * em;
            var glyphMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var glyphMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = first; i < end; i++)
            {
                var glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;
                glyphMin = Vector2.Min(glyphMin, glyph.bottomLeft);
                glyphMax = Vector2.Max(glyphMax, glyph.topRight);
            }
            if (glyphMin.x > glyphMax.x) return;
            left = Mathf.Min(left, glyphMin.x) - .15f * em;
            right = Mathf.Max(right, glyphMax.x) + .13f * em;
            bottom = Mathf.Min(bottom, glyphMin.y - .07f * em);
            top = Mathf.Max(top, glyphMax.y + .11f * em);
            float minWidth = (top - bottom) * .96f;
            float extra = Mathf.Max(0f, minWidth - (right - left)) * .5f;
            left -= extra;
            right += extra;

            // Keep the caps on the text line and center the visible label inside each one.
            // A baseline alone places short symbols, such as arrows, noticeably too low.
            Vector2 offset = (new Vector2(left + right, bottom + top) - glyphMin - glyphMax) * .5f;
            for (int i = first; i < end; i++) keycapOffsets[i] = offset;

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
