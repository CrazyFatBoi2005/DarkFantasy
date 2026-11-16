using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentPresentationPoseTests
    {
        [Test] public void FrozenViewIgnoresSubsequentAnimationAndRestoresNestedLiveTransforms()
        {
            var actor = new GameObject("Actor");
            try
            {
                var model = new GameObject("Visual model"); model.transform.SetParent(actor.transform, false);
                model.AddComponent<Animator>();
                var parent = new GameObject("Bone").transform; parent.SetParent(model.transform, false);
                var child = new GameObject("Child bone").transform; child.SetParent(parent, false);
                child.localPosition = Vector3.up;
                var pose = new EquipmentPresentationPose(actor.transform);
                pose.Apply(); pose.Restore();
                parent.localRotation = Quaternion.Euler(20, 40, 10);
                child.localPosition = new Vector3(.2f, 1.4f, .3f); child.localScale = Vector3.one * .7f;
                var liveRotation = parent.localRotation; var livePosition = child.localPosition;
                var liveWorld = child.position;
                pose.Apply();
                Assert.That(Quaternion.Angle(parent.localRotation, Quaternion.identity), Is.LessThan(.001f));
                Assert.That(child.localPosition, Is.EqualTo(Vector3.up));
                Assert.That(child.localScale, Is.EqualTo(Vector3.one));
                pose.Restore();
                Assert.That(Quaternion.Angle(parent.localRotation, liveRotation), Is.LessThan(.001f));
                Assert.That(child.localPosition, Is.EqualTo(livePosition));
                Assert.That(child.localScale, Is.EqualTo(Vector3.one * .7f));
                Assert.That(Vector3.Distance(child.position, liveWorld), Is.LessThan(.00001f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void PresentationNeverFreezesTheActorOrItsController()
        {
            var actor = new GameObject("Actor");
            try
            {
                var model = new GameObject("Visual model"); model.transform.SetParent(actor.transform, false);
                model.AddComponent<Animator>();
                var pose = new EquipmentPresentationPose(actor.transform);
                pose.Apply(); pose.Restore();
                actor.transform.SetPositionAndRotation(new Vector3(5, 2, 8), Quaternion.Euler(0, 70, 0));
                pose.Apply(); pose.Restore();
                Assert.That(actor.transform.position, Is.EqualTo(new Vector3(5, 2, 8)));
                Assert.That(Quaternion.Angle(actor.transform.rotation, Quaternion.Euler(0, 70, 0)), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
        [Test] public void PlayerRootAnimatorDoesNotFreezeItsCameraOrUi()
        {
            var actor = new GameObject("Actor"); actor.AddComponent<Animator>();
            try
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube); visual.transform.SetParent(actor.transform, false);
                var camera = new GameObject("Gameplay camera", typeof(Camera)); camera.transform.SetParent(actor.transform, false);
                var ui = new GameObject("UI", typeof(RectTransform), typeof(Canvas)); ui.transform.SetParent(actor.transform, false);
                var pose = new EquipmentPresentationPose(actor.transform);
                pose.Apply(); pose.Restore();
                camera.transform.localPosition = new Vector3(0, 1.7f, .2f); ui.transform.localPosition = new Vector3(3, 4, 5);
                pose.Apply();
                Assert.That(camera.transform.localPosition, Is.EqualTo(new Vector3(0, 1.7f, .2f)));
                Assert.That(ui.transform.localPosition, Is.EqualTo(new Vector3(3, 4, 5)));
                pose.Restore();
            }
            finally { Object.DestroyImmediate(actor); }
        }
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
