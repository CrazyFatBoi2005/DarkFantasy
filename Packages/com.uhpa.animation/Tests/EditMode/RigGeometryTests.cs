using NUnit.Framework;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class RigGeometryTests
    {
        [TestCase(1f)]
        [TestCase(100f)]
        public void AnimationBoundsDoNotInflateTheMeasuredBody(float scale)
        {
            var root = new GameObject("Geometry measurement");
            var bone = new GameObject("Bone").transform;
            bone.SetParent(root.transform, false);
            root.transform.localScale = Vector3.one * scale;
            var mesh = new Mesh();
            try
            {
                mesh.vertices = new[] { Vector3.up, Vector3.up * 2, Vector3.right + Vector3.up };
                mesh.triangles = new[] { 0, 1, 2 };
                mesh.boneWeights = new[]
                {
                    new BoneWeight { boneIndex0 = 0, weight0 = 1 },
                    new BoneWeight { boneIndex0 = 0, weight0 = 1 },
                    new BoneWeight { boneIndex0 = 0, weight0 = 1 }
                };
                mesh.bindposes = new[] { Matrix4x4.identity };
                var skin = root.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = new[] { bone };
                skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 1000);
                Assert.That(RigGeometry.TryMeasureWorldBounds(root.transform, out var bounds), Is.True);
                Assert.That(bounds.size.y, Is.EqualTo(scale).Within(1e-3));
                Assert.That(skin.localBounds.size.y, Is.EqualTo(1000));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(mesh); }
        }
    }
}
