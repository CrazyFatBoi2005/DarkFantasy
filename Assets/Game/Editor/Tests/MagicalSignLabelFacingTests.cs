using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTests
{
    public sealed class MagicalSignLabelFacingTests
    {
        private GameObject root;
        private Transform heading, carrier;
        private MagicalSignLabelFacing facing;
        private Camera first, second;
        private Quaternion originalCarrier, originalHeading;

        [SetUp] public void SetUp()
        {
            root = new GameObject("Label facing test");
            heading = new GameObject("Arrow heading").transform;
            heading.SetParent(root.transform, false);
            heading.rotation = Quaternion.Euler(0, 63, 0);
            carrier = new GameObject("Labels only").transform;
            carrier.SetParent(heading, false);
            carrier.localRotation = Quaternion.Euler(0, 17, 0);
            facing = root.AddComponent<MagicalSignLabelFacing>();
            facing.Configure(carrier);
            first = new GameObject("First camera").AddComponent<Camera>();
            second = new GameObject("Second camera").AddComponent<Camera>();
            first.enabled = second.enabled = false;
            first.transform.position = new Vector3(8, 3, 0);
            second.transform.position = new Vector3(0, 2, -9);
            originalCarrier = carrier.localRotation;
            originalHeading = heading.rotation;
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(first.gameObject);
            Object.DestroyImmediate(second.gameObject);
        }

        [Test] public void PerspectiveFacesCameraWithTextMinusZAndStaysUpright()
        {
            Assert.IsTrue(MagicalSignLabelFacing.TryGetFacingRotation(Vector3.zero, first, out var q));
            Assert.Greater(Vector3.Dot(q * Vector3.back, Vector3.right), .9999f);
            Assert.Greater(Vector3.Dot(q * Vector3.up, Vector3.up), .9999f);
        }

        [Test] public void OrthographicUsesViewDirectionRatherThanCameraLocation()
        {
            first.orthographic = true;
            first.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Assert.IsTrue(MagicalSignLabelFacing.TryGetFacingRotation(Vector3.zero, first, out var q));
            Assert.Greater(Vector3.Dot(q * Vector3.back, Vector3.back), .9999f);
        }

        [Test] public void CameraDirectlyAboveOrMissingDoesNotInventFacing()
        {
            first.transform.position = Vector3.up * 10;
            Assert.IsFalse(MagicalSignLabelFacing.TryGetFacingRotation(Vector3.zero, first, out _));
            Assert.IsFalse(MagicalSignLabelFacing.TryGetFacingRotation(Vector3.zero, null, out _));
            CameraCallback("BeginCamera", first);
            AssertRotation(originalCarrier, carrier.localRotation);
            CameraCallback("EndCamera", first);
        }

        [Test] public void TwoSequentialCamerasRestoreCarrierWithoutRotatingArrow()
        {
            foreach (var camera in new[] { first, second })
            {
                CameraCallback("BeginCamera", camera);
                var direction = camera.transform.position - carrier.position;
                direction.y = 0;
                Assert.Greater(Vector3.Dot(-carrier.forward, direction.normalized), .9999f);
                AssertRotation(originalHeading, heading.rotation);
                CameraCallback("EndCamera", camera);
                AssertRotation(originalCarrier, carrier.localRotation);
                AssertRotation(originalHeading, heading.rotation);
            }
        }

        [Test] public void NestedCameraRestoresOuterCameraThenAuthoredPose()
        {
            CameraCallback("BeginCamera", first);
            var outer = carrier.localRotation;
            CameraCallback("BeginCamera", second);
            CameraCallback("EndCamera", second);
            AssertRotation(outer, carrier.localRotation);
            CameraCallback("EndCamera", first);
            AssertRotation(originalCarrier, carrier.localRotation);
            AssertRotation(originalHeading, heading.rotation);
        }

        [Test] public void NestedContextUnwindsInterruptedInnerRenderButPreservesOuter()
        {
            ContextCallback("BeginContext");
            CameraCallback("BeginCamera", first);
            var outer = carrier.localRotation;
            ContextCallback("BeginContext");
            CameraCallback("BeginCamera", second);
            ContextCallback("EndContext");
            AssertRotation(outer, carrier.localRotation);
            ContextCallback("EndContext");
            AssertRotation(originalCarrier, carrier.localRotation);
            AssertRotation(originalHeading, heading.rotation);
        }

        [Test] public void DisableDuringRenderRestoresAuthoredPose()
        {
            CameraCallback("BeginCamera", first);
            CameraCallback("BeginCamera", second);
            facing.enabled = false;
            AssertRotation(originalCarrier, carrier.localRotation);
            AssertRotation(originalHeading, heading.rotation);
        }

        // Invoke the actual registered handlers without rendering or mutating the active scene.
        private void CameraCallback(string method, Camera camera)
        {
            typeof(MagicalSignLabelFacing).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(facing, new object[] { default(ScriptableRenderContext), camera });
        }
        private void ContextCallback(string method)
        {
            typeof(MagicalSignLabelFacing).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(facing, new object[] { default(ScriptableRenderContext), new List<Camera> { first, second } });
        }
        private static void AssertRotation(Quaternion expected, Quaternion actual)
        {
            Assert.Less(Quaternion.Angle(expected, actual), .01f);
        }
    }
}
