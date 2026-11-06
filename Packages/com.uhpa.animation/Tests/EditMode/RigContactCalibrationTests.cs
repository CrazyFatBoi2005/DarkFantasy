using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class RigContactCalibrationTests
    {
        [TestCase(1f)]
        [TestCase(100f)]
        public void ReadOnlyGeometryProducesACachedHeadWithoutChangingTheSource(float scale)
        {
            var root = new GameObject("Read-only calibration fixture");
            var profile = ScriptableObject.CreateInstance<RigDefinition>();
            var mesh = new Mesh();
            try
            {
                var bones = new Dictionary<BoneRole, Transform>();
                foreach (var role in new[] { BoneRole.Hips, BoneRole.Spine, BoneRole.Head, BoneRole.LeftFoot, BoneRole.RightFoot })
                {
                    var bone = new GameObject(role.ToString()).transform;
                    bone.SetParent(root.transform, false);
                    bone.localPosition = Vector3.up * (role == BoneRole.Head ? 1.8f : role == BoneRole.Spine ? 1.2f : role == BoneRole.Hips ? 1 : .1f);
                    bones[role] = bone;
                }
                mesh.vertices = new[] { Vector3.up * 1.8f, Vector3.up * 2.1f, Vector3.up * 1.8f + Vector3.right * .2f };
                mesh.triangles = new[] { 0, 1, 2 };
                mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1 }, 3).ToArray();
                mesh.bindposes = new[] { bones[BoneRole.Head].worldToLocalMatrix * root.transform.localToWorldMatrix };
                var skin = root.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = new[] { bones[BoneRole.Head] };
                profile.Configure(bones.Select(b => new BoneDefinition(b.Key, b.Key.ToString(), b.Value.localPosition, b.Value.localRotation)), "test");
                root.transform.localScale = Vector3.one * scale;
                mesh.UploadMeshData(true);
                var result = RigContactCalibration.Calibrate(new RigBinding(root.transform, profile, bones));
                Assert.That(result.Success, Is.True);
                Assert.That(result.Bones.Single(b => b.Role == BoneRole.Head).PhysicsRadius, Is.InRange(.1f, .3f));
                Assert.That(profile.Bones.Single(b => b.Role == BoneRole.Head).PhysicsRadius, Is.Zero);
                Assert.That(mesh.isReadable, Is.False);
                Assert.That(result.HeadSource, Does.Contain("region"));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(profile); Object.DestroyImmediate(mesh); }
        }
    }
}
