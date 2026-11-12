using System;
using UnityEngine;

namespace DarkFantasy.Paths
{
    /// <summary>Editor authoring source and current result. No runtime grass generation.</summary>
    public sealed class MeadowRouteExclusion : MonoBehaviour
    {
        #if UNITY_EDITOR
        [Serializable]
        public struct Chunk { public MeshFilter target; public Mesh source; public Mesh filtered; }
        [Serializable]
        public struct Decoration { public Renderer target; public bool originallyEnabled; }
        [SerializeField] private Decoration[] decorations = Array.Empty<Decoration>();
        public Decoration[] Decorations => decorations;
        public void SetDecorations(Decoration[] data){decorations=data;}
        [SerializeField] private GroundPathMask ground;
        [SerializeField] private Chunk[] chunks = Array.Empty<Chunk>();
        public GroundPathMask Ground => ground;
        public Chunk[] Chunks => chunks;
        public void Configure(GroundPathMask surface,Chunk[] data){ground=surface;chunks=data;}
        #endif
    }
}
