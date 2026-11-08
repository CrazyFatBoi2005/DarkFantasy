using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace DarkFantasy.EditorTests
{
    public sealed class LanternBodySwingTests
    {
        [TestCase("Candle", true)]
        [TestCase("RingLantern", true)]
        [TestCase("Torch", true)]
        [TestCase("Candle", false)]
        [TestCase("RingLantern", false)]
        [TestCase("Torch", false)]
        public void LightSourceGripFollowsMovingHandAndReleases(string id, bool useAuthoredProfile)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/" + id + "/" + id + "_Fitting.prefab");
            Assert.That(prefab, Is.Not.Null);
            var prop = Object.Instantiate(prefab);
            var socket = new GameObject("Light source grip fixture");
            prop.hideFlags = socket.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var item = prop.GetComponent<HeldItem>();
                Assert.That(item, Is.Not.Null);
                var profile = item.GripProfile;
                Assert.That(profile, Is.Not.Null, "Light sources retain their authored workshop grip.");
                if (!useAuthoredProfile) item.SetGripProfile(null);
                item.AttachTo(socket.transform);
                socket.transform.SetPositionAndRotation(new Vector3(2, 3, 4), Quaternion.Euler(25, 110, 7));
                if (useAuthoredProfile)
                {
                    // Workshop poses deliberately offset the item from the wrist/socket origin.
                    Assert.That(Vector3.Distance(prop.transform.position, socket.transform.TransformPoint(profile.ItemPosition)), Is.LessThan(.0001f));
                    Assert.That(Quaternion.Angle(prop.transform.rotation, socket.transform.rotation * profile.ItemRotation), Is.LessThan(.001f));
                }
                else
                {
                    Assert.That(Vector3.Distance(item.Grip.position, socket.transform.position), Is.LessThan(.0001f));
                    Assert.That(Quaternion.Angle(item.Grip.rotation, socket.transform.rotation), Is.LessThan(.001f));
                }
                Assert.That(prop.GetComponent<Rigidbody>().isKinematic, Is.True);
                item.Release(Vector3.zero);
                Assert.That(prop.GetComponent<Rigidbody>().isKinematic, Is.False);
                Assert.That(prop.GetComponent<Collider>().enabled, Is.True);
            }
            finally { Object.DestroyImmediate(prop); Object.DestroyImmediate(socket); }
        }

        [Test]
        public void SwingSettlesAndNeverExceedsLimit()
        {
            Vector2 angle = Vector2.zero, velocity = Vector2.zero;
            for (int i = 0; i < 120; i++)
            {
                LanternBodySwing.Step(ref angle, ref velocity, new Vector2(90, 90), 1.8f, .32f, 32, 1f / 60);
                Assert.That(angle.magnitude, Is.LessThanOrEqualTo(32.001f));
            }
            for (int i = 0; i < 600; i++) LanternBodySwing.Step(ref angle, ref velocity, Vector2.zero, 1.8f, .32f, 32, 1f / 60);
            Assert.That(angle.magnitude, Is.LessThan(.01f));
        }

        [Test]
        public void SwingAgreesAcrossFrameRates()
        {
            Vector2 slow = Vector2.zero, fast = Vector2.zero, a = Vector2.zero, b = Vector2.zero;
            for (int i = 0; i < 30; i++) LanternBodySwing.Step(ref slow, ref a, new Vector2(10, -5), 1.8f, .32f, 32, 1f / 30);
            for (int i = 0; i < 120; i++) LanternBodySwing.Step(ref fast, ref b, new Vector2(10, -5), 1.8f, .32f, 32, 1f / 120);
            Assert.That(Vector2.Distance(slow, fast), Is.LessThan(.03f));
        }
    }
}
