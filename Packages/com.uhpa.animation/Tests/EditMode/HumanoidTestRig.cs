using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Tests
{
    internal sealed class HumanoidTestRig : IDisposable
    {
        public GameObject Root { get; } = new GameObject("Owned healthy gait test rig");
        public RigDefinition Definition { get; } = ScriptableObject.CreateInstance<RigDefinition>();
        public RigBinding Binding { get; }
        public HumanoidTestRig(float scale = 1)
        {
            Root.transform.SetPositionAndRotation(new Vector3(50, 3, 0), Quaternion.Euler(0, 47, 0));
            Root.transform.localScale = Vector3.one * scale;
            var joints = new Dictionary<BoneRole, Transform>(); int serial = 0;
            void Add(BoneRole role, Vector3 point, BoneRole? parent = null)
            {
                var t = new GameObject("part_" + serial).transform;
                t.SetParent(parent.HasValue ? joints[parent.Value] : Root.transform, false);
                t.position = Root.transform.position + Root.transform.rotation * point;
                t.rotation = Root.transform.rotation * Quaternion.Euler(13 + serial, 21 - serial * 2, 37 + serial * 3);
                joints[role] = t; serial++;
            }
            Add(BoneRole.Hips, Vector3.up);
            Add(BoneRole.Spine, Vector3.up * 1.25f, BoneRole.Hips);
            Add(BoneRole.Head, Vector3.up * 1.8f, BoneRole.Spine);
            foreach (bool left in new[] { true, false })
            {
                float side = left ? -1 : 1;
                var arm = left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm;
                var elbow = left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm;
                var hand = left ? BoneRole.LeftHand : BoneRole.RightHand;
                Add(arm, new Vector3(side * .25f, 1.5f, 0), BoneRole.Spine);
                Add(elbow, new Vector3(side * .5f, 1.25f, .04f), arm);
                Add(hand, new Vector3(side * .7f, 1, .01f), elbow);
                var hip = left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg;
                var knee = left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg;
                var foot = left ? BoneRole.LeftFoot : BoneRole.RightFoot;
                Add(hip, new Vector3(side * .15f, 1, 0), BoneRole.Hips);
                Add(knee, new Vector3(side * .15f, .55f, .04f), hip);
                Add(foot, new Vector3(side * .15f, .1f, 0), knee);
            }
            var mappings = joints.Select(pair =>
            {
                var t = pair.Value;
                Vector3 contact = pair.Key == BoneRole.LeftFoot || pair.Key == BoneRole.RightFoot ? t.InverseTransformVector(Vector3.down * .1f) : Vector3.zero;
                Vector3 axis = t.childCount > 0 ? t.InverseTransformDirection(t.GetChild(0).position - t.position) : Vector3.up;
                return new BoneDefinition(pair.Key, Path(t), t.localPosition, t.localRotation, axis, t.InverseTransformDirection(Root.transform.forward), contact);
            }).ToArray();
            Definition.Configure(mappings, "independent-healthy-unit-fixture");
            if (!RigBinder.TryBind(Root.transform, Definition, out var binding, out var validation))
                throw new InvalidOperationException(string.Join(";", validation.Issues.Select(i => i.Message)));
            Binding = binding;
        }
        private string Path(Transform t)
        {
            var names = new List<string>();
            while (t != Root.transform) { names.Add(t.name); t = t.parent; }
            names.Reverse(); return string.Join("/", names);
        }
        public void Dispose() { UnityEngine.Object.DestroyImmediate(Root); UnityEngine.Object.DestroyImmediate(Definition); }
    }
}
