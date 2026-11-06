using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UHPA.Editor.Analysis;
namespace UHPA.Tests
{
    public sealed class RigAnalysisTests
    {
        private GameObject root; private Transform bone; private Mesh mesh;
        [SetUp]
        public void Setup()
        {
            root = new GameObject("Generic");
            bone = new GameObject("Centre").transform;
            bone.SetParent(root.transform, false);
            bone.localPosition = Vector3.up;
            mesh = new Mesh();
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1 }, 3).ToArray();
            mesh.bindposes = new[] { bone.worldToLocalMatrix * root.transform.localToWorldMatrix };
            var skin = root.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = new[] { bone };
            skin.rootBone = bone;
        }
        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(mesh);
        }
        [Test]
        public void FirstAnimatedFrameIsNotAssumedBindPose()
        {
            bone.localPosition = Vector3.up * 8;
            var report = RigAnalyzer.Analyze(root);
            Assert.That(report.Bones[0].BindPosition.y, Is.EqualTo(1).Within(.0001f));
            Assert.That(report.Bones[0].GeometrySource, Is.EqualTo("mesh-bind-pose"));
        }
        [Test]
        public void UniformScaleChangesDimensionsNotRoles()
        {
            var a = RigAnalyzer.Analyze(root);
            root.transform.localScale = Vector3.one * 3;
            var b = RigAnalyzer.Analyze(root);
            Assert.That(b.Bones[0].BindPosition.y, Is.EqualTo(a.Bones[0].BindPosition.y * 3).Within(.0001f));
            Assert.That(b.Candidates.Select(c => c.Role), Is.EqualTo(a.Candidates.Select(c => c.Role)));
        }
        [Test]
        public void NegativeOrAmbiguousScaleIsReported()
        {
            bone.localScale = new Vector3(-1, 1, 1);
            Assert.That(RigAnalyzer.Analyze(root).Issues.Any(i => i.Code == "negative-scale"), Is.True);
        }
        [Test]
        public void GenericRigProducesEvidenceWithoutAvatar()
        {
            var report = RigAnalyzer.Analyze(root);
            Assert.That(report.HasHumanoidAvatar, Is.False);
            Assert.That(report.Bones.Count, Is.EqualTo(1));
            Assert.That(report.Fingerprint, Is.Not.Empty);
            Assert.That(report.Bones[0].Path, Is.EqualTo("Centre"));
        }
    }
}
