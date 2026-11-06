using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Tests
{
    internal sealed class TestRigFixture : IDisposable
    {
        public GameObject Root { get; } = new GameObject("Owned UHPA synthetic rig");
        public RigDefinition Definition { get; } = ScriptableObject.CreateInstance<RigDefinition>();
        public RigBinding Binding
        {
            get;
        }
        public TestRigFixture(float scale = 1)
        {
            Root.transform.position = new Vector3(50, 3, 0);
            Root.transform.localScale = Vector3.one * scale;
            var joints = new Dictionary<BoneRole, Transform>();
            void Add(BoneRole role, Vector3 point, BoneRole? parent = null)
            {
                var t = new GameObject(role.ToString()).transform;
                t.SetParent(parent.HasValue ? joints[parent.Value] : Root.transform, false);
                t.position = Root.transform.position + point;
                t.rotation = Quaternion.Euler(13, 21, 37);
                joints[role] = t;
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
            Definition.Configure(joints.Select(p => new BoneDefinition(p.Key, Path(p.Value), p.Value.localPosition, p.Value.localRotation)), "synthetic");
            if (!RigBinder.TryBind(Root.transform, Definition, out var binding, out var report))
                throw new InvalidOperationException(string.Join(";", report.Issues.Select(i => i.Message)));
            Binding = binding;
        }
        private string Path(Transform t)
        {
            var names = new List<string>();
            while (t != Root.transform)
            {
                names.Add(t.name);
                t = t.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }
        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(Root);
            UnityEngine.Object.DestroyImmediate(Definition);
        }
    }
}
