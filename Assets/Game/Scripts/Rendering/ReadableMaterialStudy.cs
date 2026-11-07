using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Rendering
{
    [DisallowMultipleComponent]
    public sealed class ReadableMaterialStudy : MonoBehaviour
    {
        public enum Finish { AshStone, PaintedTile, DarkTimber }
        [Serializable] public class Palette
        {
            public Material source, ash, tile, timber;
            public Material For(Finish finish) => finish == Finish.AshStone ? ash : finish == Finish.PaintedTile ? tile : timber;
        }
        [SerializeField] private Finish finish;
        [SerializeField] private Palette[] palette;
        [SerializeField] private ReadableRendererPreview preview;
        [SerializeField] private Light localFill;
        private readonly Dictionary<Renderer, Material[]> originals = new();
        [SerializeField, Range(0,1), Tooltip("Worn plaster on the listed walls. Zero = palette only (B); one = full plaster (C).")]
        private float wallPlaster;
        [SerializeField] private Renderer[] plasterWalls;
        private readonly Dictionary<Material, Material> wallVariants = new();
        private float appliedPlaster = -1;
        private Finish? applied;

        private Material WallVariant(Material source)
        {
            if (!wallVariants.TryGetValue(source, out var clone))
            {
                clone = new Material(source) { name = source.name + " (test wall)", hideFlags = HideFlags.DontSave };
                clone.SetFloat("_PlasterStudy", wallPlaster);
                wallVariants.Add(source, clone);
            }
            return clone;
        }

        private void LateUpdate()
        {
            if (preview == null || !preview.UsesReadableRenderer) { Restore(); return; }
            if (applied != finish) Apply(finish);
            if (appliedPlaster != wallPlaster)
            {
                foreach (var m in wallVariants.Values) m.SetFloat("_PlasterStudy", wallPlaster);
                appliedPlaster = wallPlaster;
            }
        }
        // Also used to capture all finishes without advancing animation, fire or fog.
        public void Apply(Finish next)
        {
            if (palette == null) return;
            if (applied == null)
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    {
                        var slots = renderer.sharedMaterials;
                        if (Array.Exists(slots, m => Array.Exists(palette, p => p.source == m && m != null)))
                            originals[renderer] = slots;
                    }
            foreach (var pair in originals)
            {
                if (!pair.Key) continue;
                var slots = (Material[])pair.Value.Clone();
                bool plaster = next == Finish.PaintedTile && plasterWalls != null && Array.IndexOf(plasterWalls,pair.Key) >= 0;
                for (int i=0; i<slots.Length; i++)
                {
                    var p = Array.Find(palette, rule => slots[i] && slots[i] == rule.source);
                    if (p != null)
                    {
                        var mat = p.For(next);
                        slots[i] = plaster && mat && mat.HasProperty("_PlasterStudy") ? WallVariant(mat) : mat;
                    }
                }
                pair.Key.sharedMaterials = slots;
            }
            if (localFill) localFill.enabled = true;
            finish = next; applied = next;
        }
        public void Restore()
        {
            if (applied == null) return;
            foreach (var pair in originals) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            originals.Clear(); applied = null;
            foreach (var mat in wallVariants.Values) Destroy(mat);
            wallVariants.Clear(); appliedPlaster = -1;
            if (localFill) localFill.enabled = false;
        }
        private void OnDisable() => Restore();
    }
}
