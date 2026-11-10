using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DarkFantasy
{
    public sealed class MagicalGlyphLabel : MonoBehaviour
    {
        [Serializable] public struct Glyph
        { public string character; public Mesh mesh; public float advance, minY, maxY; }
        [SerializeField] private Glyph[] library;
        [SerializeField] private Material face, sides;
        [SerializeField, Min(.1f)] private float width = 3.25f;
        [SerializeField, Min(.1f), Tooltip("Maximum occupied height inside the magical arrow.")] private float heightLimit = .82f;
        [SerializeField] private string text;
        [SerializeField] private string unsupportedCharacters;
        public string UnsupportedCharacters => unsupportedCharacters;
        public string Text => text;
        public void Configure(Glyph[] glyphs, Material faceMaterial, Material sideMaterial, float targetWidth, string label)
        { library = glyphs; face = faceMaterial; sides = sideMaterial; width = Mathf.Max(.1f, targetWidth); text = null; SetText(label); }
        public void SetText(string value)
        {
            value = value ?? string.Empty;
            if (text == value && (value.Length == 0 || transform.childCount > 0)) return;
            text = value;
            if (library == null || library.Length == 0) { unsupportedCharacters = text; return; }
            var lookup = library.Where(g => !string.IsNullOrEmpty(g.character)).ToDictionary(g => g.character[0]);
            string normalized = text.Trim().Replace('\u2019', '\'').Replace('\u2018', '\'');
            unsupportedCharacters = new string(normalized.Where(c => c != ' ' && !lookup.ContainsKey(c)).Distinct().ToArray());
            var entries = new List<Glyph?>(); float span = 0, minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            foreach (char c in normalized)
            {
                if (c == ' ') { entries.Add(null); span += .25f; continue; }
                if (!lookup.TryGetValue(c, out var glyph) && !lookup.TryGetValue('?', out glyph)) continue;
                entries.Add(glyph); span += glyph.advance; minY = Mathf.Min(minY, glyph.minY); maxY = Mathf.Max(maxY, glyph.maxY);
            }
            if (entries.Count > 0 && entries[entries.Count - 1].HasValue) span = Mathf.Max(0, span - .024f);
            // Own only generated children; disabling immediately prevents one-frame duplicate renderers during play.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject; child.SetActive(false);
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            var moving = new List<Transform>();
            float scale = span > 0 ? width / span : 1;
            if (!float.IsInfinity(minY) && maxY > minY) scale = Mathf.Min(scale, heightLimit / (maxY - minY));
            float cursor = -span * scale * .5f;
            float middle = float.IsInfinity(minY) ? 0 : (minY + maxY) * .5f;
            foreach (var entry in entries)
            {
                if (!entry.HasValue) { cursor += .25f * scale; continue; }
                var glyph = entry.Value;
                var go = new GameObject("Glyph " + glyph.character); go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(cursor + (glyph.advance - .024f) * scale * .5f, -middle * scale, 0);
                go.transform.localScale = new Vector3(scale, scale, 1);
                go.AddComponent<MeshFilter>().sharedMesh = glyph.mesh;
                var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = new[] { face, sides };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                moving.Add(go.transform); cursor += glyph.advance * scale;
            }
            var motion = GetComponent<MagicalGlyphMotion>(); if (motion == null) motion = gameObject.AddComponent<MagicalGlyphMotion>();
            motion.Configure(moving.ToArray());
        }
    }
}
