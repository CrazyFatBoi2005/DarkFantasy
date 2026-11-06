using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;
namespace UHPA.Anatomy
{
    public sealed class RigBinding
    {
        private readonly ReadOnlyDictionary<BoneRole, Transform> bones;
        public Transform Root
        {
            get;
        }
        public RigDefinition Definition
        {
            get;
        }
        public IReadOnlyDictionary<BoneRole, Transform> Bones => bones;
        public Transform this[BoneRole role] => bones.TryGetValue(role, out var value) ? value : null;
        public float Height
        {
            get;
        }
        public RigBinding(Transform root, RigDefinition definition, Dictionary<BoneRole, Transform> resolved)
        {
            Root = root;
            Definition = definition;
            bones = new ReadOnlyDictionary<BoneRole, Transform>(resolved);
            var points = resolved.Values.Select(t => root.InverseTransformDirection(t.position - root.position)).ToArray();
            Height = points.Length == 0 ? 0 : points.Max(p => p.y) - points.Min(p => p.y);
        }
        public float SegmentLength(BoneRole a, BoneRole b) => Vector3.Distance(this[a].position, this[b].position);
    }
}
