using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class PlacementPhysicsTests
    {
        [Test]
        public void AimedFurnitureSlopeAndRotatedFacesWorkButWallsAndUnstableTiltsDoNot()
        {
            var owner = new GameObject("Placement owner");
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var support = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var eye = new GameObject("Placement eye").AddComponent<Camera>();
            var material = new PhysicsMaterial("Support friction") { staticFriction = 1f, dynamicFriction = 1f };
            HeavyPlacement preview = null;
            try
            {
                Vector3 origin = new Vector3(200f, 20f, 200f);
                owner.transform.position = origin;
                prop.transform.position = origin + Vector3.right * 10f;
                prop.transform.localScale = new Vector3(.4f, .3f, .5f);
                prop.AddComponent<Rigidbody>();
                var item = prop.AddComponent<HeldItem>();
                eye.transform.position = origin + Vector3.up * 1.5f;
                support.transform.position = origin + Vector3.forward * 1.3f + Vector3.up * .6f;
                support.transform.localScale = new Vector3(.3f, .2f, .4f);
                support.GetComponent<Collider>().sharedMaterial = material;
                Vector3 top = support.transform.position + Vector3.up * .1f;
                eye.transform.LookAt(top);
                preview = new HeavyPlacement(owner.transform, 0);
                Physics.SyncTransforms();
                Assert.That(preview.Find(item, eye, 3f, out _, out Quaternion yaw, out _, out _,
                    new Vector3(0f, 38f, 0f)), Is.True, "A smaller tabletop can support the COM without every corner.");
                Assert.That(preview.Find(item, eye, 3f, out _, out _, out _, out _,
                    new Vector3(90f, 0f, 0f)), Is.True, "Another box face can rest on the table.");
                Assert.That(preview.Find(item, eye, 3f, out _, out _, out _, out _,
                    new Vector3(18f, 0f, 0f)), Is.False, "A box balanced on an edge must not appear stable.");
                support.transform.localScale = new Vector3(1f, .2f, 1f);
                support.transform.rotation = Quaternion.AngleAxis(20f, Vector3.right);
                Vector3 normal = support.transform.up;
                top = support.transform.position + normal * .1f;
                eye.transform.LookAt(top); Physics.SyncTransforms();
                Assert.That(preview.Find(item, eye, 3f, out _, out Quaternion slope, out _, out _), Is.True);
                Assert.That(Vector3.Dot(slope * Vector3.up, normal), Is.GreaterThan(.999f));
                var dynamicSupport = support.AddComponent<Rigidbody>();
                dynamicSupport.isKinematic = false;
                Physics.SyncTransforms();
                Assert.That(preview.Find(item, eye, 3f, out _, out _, out _, out _), Is.True,
                    "A dynamic physical support is checked at its current pose.");
                support.transform.rotation = Quaternion.identity;
                support.transform.localScale = new Vector3(1f, 2f, .1f);
                eye.transform.LookAt(support.transform.position); Physics.SyncTransforms();
                Assert.That(preview.Find(item, eye, 3f, out _, out _, out _, out _), Is.False, "Walls are not support.");
                support.SetActive(false); Physics.SyncTransforms();
                Assert.That(preview.Find(item, eye, 3f, out _, out _, out _, out _), Is.False, "No placement through missing support.");
            }
            finally
            {
                if (preview != null) preview.Dispose();
                Object.DestroyImmediate(owner); Object.DestroyImmediate(prop);
                Object.DestroyImmediate(support); Object.DestroyImmediate(eye.gameObject); Object.DestroyImmediate(material);
            }
        }
    }
}