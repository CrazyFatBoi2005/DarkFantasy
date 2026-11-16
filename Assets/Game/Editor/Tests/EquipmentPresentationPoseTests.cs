using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentPresentationPoseTests
    {
        [Test] public void EnlargingTheRasterKeepsLogicalZoomAndFrozenGeometry()
        {
            var actor = new GameObject("Overscan actor");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(actor.transform, false); body.transform.localScale = new Vector3(.6f, 2, .4f);
            EquipmentCharacterPreview preview = null;
            try
            {
                preview = new EquipmentCharacterPreview(actor.transform, new[] { body.GetComponent<Renderer>() }, 256);
                preview.Render(null, false, 1, .08f);
                float zoom = preview.Camera.orthographicSize;
                var bounds = preview.BodyBounds;
                preview.SetViewportAspect(2);
                preview.Render(null, false, 1, .08f);
                Assert.That(preview.Texture.width, Is.EqualTo(preview.Texture.height * 2));
                Assert.That(preview.Camera.aspect, Is.EqualTo(2));
                Assert.That(preview.Camera.orthographicSize, Is.EqualTo(zoom).Within(.0001f));
                Assert.That(preview.BodyBounds, Is.EqualTo(bounds));
                Assert.That(preview.VisualRoot.gameObject.activeSelf, Is.False);
            }
            finally { preview?.Dispose(); Object.DestroyImmediate(actor); }
        }
        [Test] public void PortraitCopiesOnlyVisualDataAndNeverChangesTheSourcePose()
        {
            var actor = new GameObject("Source actor");
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.transform.SetParent(actor.transform, false); mesh.transform.localPosition = Vector3.up;
            mesh.transform.localScale = new Vector3(.6f, 2, .4f);
            actor.AddComponent<Animator>(); actor.AddComponent<CharacterController>();
            var sourcePosition = mesh.transform.localPosition; var sourceScale = mesh.transform.localScale;
            EquipmentCharacterPreview preview = null;
            try
            {
                preview = new EquipmentCharacterPreview(actor.transform, new[] { mesh.GetComponent<Renderer>() }, 256);
                Assert.That(preview.VisualRoot.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
                Assert.That(preview.VisualRoot.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(preview.VisualRoot.GetComponentsInChildren<Animator>(true), Is.Empty);
                Assert.That(preview.VisualRoot.gameObject.activeSelf, Is.False);
                var originalBounds = preview.BodyBounds;
                mesh.transform.localPosition += Vector3.one * 15;
                actor.transform.position = new Vector3(50, 20, -90);
                preview.Render(null, false, .1f, .08f);
                Assert.That(preview.BodyBounds, Is.EqualTo(originalBounds), "Live animation/position must not resize frozen geometry.");
                Assert.That(mesh.transform.localPosition, Is.EqualTo(sourcePosition + Vector3.one * 15));
                Assert.That(mesh.transform.localScale, Is.EqualTo(sourceScale));
                Assert.That(actor.transform.position, Is.EqualTo(new Vector3(50, 20, -90)));
                Assert.That(preview.VisualRoot.gameObject.activeSelf, Is.False, "No replica can leak into a subsequent world/thumbnail draw.");
                Assert.That(originalBounds.size.y, Is.EqualTo(2).Within(.01f));
                var renderer = preview.VisualRoot.GetComponentInChildren<MeshRenderer>(true);
                Assert.That(renderer.sharedMaterials[0], Is.SameAs(mesh.GetComponent<MeshRenderer>().sharedMaterials[0]));
                Assert.That(renderer.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh.GetComponent<MeshFilter>().sharedMesh));
                var top = preview.Camera.WorldToViewportPoint(originalBounds.max);
                var bottom = preview.Camera.WorldToViewportPoint(originalBounds.min);
                Assert.That(Mathf.Abs(top.y - bottom.y), Is.InRange(.80f, .86f));
            }
            finally { preview?.Dispose(); Object.DestroyImmediate(actor); }
        }
        [Test] public void ImportedSkinScaleIsAppliedOnceAndUnusedPartVerticesDoNotResizeThePortrait()
        {
            var actor = new GameObject("Imported scale actor");
            var scaled = new GameObject("Importer x100"); scaled.transform.SetParent(actor.transform, false); scaled.transform.localScale = Vector3.one * 100;
            var bone = new GameObject("Skin bone"); bone.transform.SetParent(scaled.transform, false);
            var skin = scaled.AddComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-.005f, 0, 0), new Vector3(.005f, 0, 0), new Vector3(0, .01f, 0), Vector3.one * 50 };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.boneWeights = new[] { Weight(), Weight(), Weight(), Weight() };
            mesh.bindposes = new[] { bone.transform.worldToLocalMatrix * scaled.transform.localToWorldMatrix };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); skin.sharedMesh = mesh; skin.bones = new[] { bone.transform }; skin.rootBone = bone.transform;
            EquipmentCharacterPreview preview = null;
            try
            {
                preview = new EquipmentCharacterPreview(actor.transform, new[] { skin }, 256);
                Assert.That(preview.BodyBounds.size.y, Is.EqualTo(1).Within(.01f));
                Assert.That(preview.BodyBounds.size.x, Is.EqualTo(1).Within(.01f));
                Assert.That(scaled.transform.localScale, Is.EqualTo(Vector3.one * 100));
            }
            finally { preview?.Dispose(); Object.DestroyImmediate(actor); Object.DestroyImmediate(mesh); }
        }
        private static BoneWeight Weight() => new BoneWeight { boneIndex0 = 0, weight0 = 1 };
        [Test] public void RotatedScaledFramingBoundsContainEveryOriginalCorner()
        {
            var bounds = new Bounds(new Vector3(.1f, 1, -.2f), new Vector3(.5f, 2, .7f));
            var matrix = Matrix4x4.TRS(new Vector3(4, 2, 9), Quaternion.Euler(5, 37, 11), new Vector3(.8f, 1.2f, 1.1f));
            var transformed = EquipmentWorldView.TransformBounds(bounds, matrix);
            transformed.Expand(.0001f);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        Assert.That(transformed.Contains(matrix.MultiplyPoint3x4(bounds.center
                            + Vector3.Scale(bounds.extents, new Vector3(x, y, z)))), Is.True);
        }
    }
}
