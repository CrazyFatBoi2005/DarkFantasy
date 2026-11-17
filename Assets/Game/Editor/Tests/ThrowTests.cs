using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.Characters;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ThrowTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly Vector3 origin = new Vector3(7000f, 7000f, 7000f);
        private ItemHands hands;
        private HeldItem item;
        private Rigidbody body;
        private HeroStats stats;
        private Transform socket;

        private static void Set(object owner, string name, object value) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
        private static object Get(object owner, string name) => owner.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
        private static void Call(object owner, string name) => owner.GetType()
            .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);

        private GameObject Make(string name, Vector3 offset)
        {
            var obj = new GameObject(name);
            obj.transform.position = origin + offset;
            objects.Add(obj);
            return obj;
        }

        [SetUp]
        public void Setup()
        {
            var player = Make("Throw tester", Vector3.zero);
            player.SetActive(false);
            stats = player.AddComponent<HeroStats>();
            socket = Make("Socket", Vector3.zero).transform;
            socket.SetParent(player.transform);
            Camera eye = Make("Eye", Vector3.zero).AddComponent<Camera>();
            eye.transform.SetParent(player.transform);
            hands = player.AddComponent<ItemHands>();
            Set(hands, "rightSocket", socket);
            Set(hands, "lens", eye);
            Set(hands, "heroStats", stats);
            Set(hands, "reachSeconds", 0f);
            // Numerical fixture independent of the 12 m/s gameplay default.
            Set(hands, "throwSpeed", 6f);
            var prop = Make("Throwable", Vector3.forward);
            prop.AddComponent<BoxCollider>().size = Vector3.one * .1f;
            body = prop.AddComponent<Rigidbody>();
            body.useGravity = true;
            body.linearDamping = 0f;
            item = prop.AddComponent<HeldItem>();
            player.SetActive(true);
            Physics.SyncTransforms();
            Assert.That(hands.TryTake(), Is.True);
        }

        [TearDown]
        public void Cleanup()
        {
            // Destroy the prop first so it can restore ignored collisions while the owner exists.
            if (item != null) Object.DestroyImmediate(item.gameObject);
            foreach (var obj in objects) if (obj != null) Object.DestroyImmediate(obj);
            objects.Clear();
        }

        [TestCase(0f, .3f)]
        [TestCase(.4f, .65f)]
        [TestCase(.8f, 1f)]
        [TestCase(1.2f, .65f)]
        [TestCase(1.6f, .3f)]
        [TestCase(2.4f, 1f)]
        public void PowerWaveHasExpectedPhase(float seconds, float expected) =>
            Assert.That(ThrowMath.PowerFraction(seconds, 1.6f), Is.EqualTo(expected).Within(.0001f));

        [Test]
        public void BulkyBoxPreviewFitsThroughLowOpeningButHitsTheLintelWhenAimedTooHigh()
        {
            var prop = Make("Bulky box", Vector3.zero);
            var shape = prop.AddComponent<BoxCollider>();
            shape.size = new Vector3(.82f,.90f,1.18f);
            shape.enabled = false;
            prop.AddComponent<Rigidbody>().isKinematic = true;
            var bulky = prop.AddComponent<HeldItem>();
            Set(bulky,"handCount",2);
            Set(bulky,"bulkyThrowable",true);
            foreach (float side in new[] { -1f,1f })
                Make("Window surround",new Vector3(0,side*1.175f,2f))
                    .AddComponent<BoxCollider>().size = new Vector3(3f,1f,.15f);

            var trajectory = new ThrowTrajectory();
            var launch = new ThrowLaunch(origin,Vector3.forward*6f,Vector3.zero,0f,.85f);
            Assert.That(trajectory.Trace(launch,hands.transform,null,.02f,.75f).HasHit,Is.True);
            Assert.That(trajectory.Trace(launch,hands.transform,bulky.transform,.02f,.75f).HasHit,Is.False);
            var high = new ThrowLaunch(origin+Vector3.up*.30f,launch.Velocity,Vector3.zero,0f,.85f);
            Assert.That(trajectory.Trace(high,hands.transform,bulky.transform,.02f,.75f).HasHit,Is.True);
        }

        [Test]
        public void WaveStaysWithinNormalisedRange()
        {
            for (int i = 0; i < 10000; i++)
                Assert.That(ThrowMath.PowerFraction(i * .013f, 1.6f), Is.InRange(.3f, 1f));
        }

        [Test]
        public void StrengthScalesPreviewAndReleasedVelocity()
        {
            stats.StrengthMultiplier = 2f;
            Assert.That(hands.MaximumThrowSpeed, Is.EqualTo(12f));
            Assert.That(hands.TryGetThrowLaunch(.75f, out ThrowLaunch launch), Is.True);
            Assert.That(launch.Velocity.magnitude, Is.EqualTo(9f).Within(.001f));
            Call(hands, "BeginPress");
            Assert.That(hands.TryGetThrowLaunch(ThrowMath.PowerFraction(.8f, 1.6f), out launch), Is.True);
            Set(hands, "releaseItem", item);
            Set(hands, "releaseHoldSeconds", .8f);
            Call(hands, "ResolveRelease");
            Assert.That((body.linearVelocity - launch.Velocity).magnitude, Is.LessThan(.001f));
            Assert.That(body.isKinematic, Is.False);
            Assert.That(hands.Held, Is.Null);
            Assert.That(hands.IsChargingThrow, Is.False);
        }

        [Test]
        public void ElevatedThrowKeepsCameraOriginAndReleaseMatchesPrediction()
        {
            Set(hands, "throwElevationDegrees", 0f);
            Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch direct), Is.True);
            Set(hands, "throwElevationDegrees", 15f);
            Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch elevated), Is.True);
            Assert.That(Vector3.Distance(direct.Origin, elevated.Origin), Is.LessThan(.0001f));
            Assert.That(Vector3.Angle(direct.Velocity, elevated.Velocity), Is.EqualTo(15f).Within(.01f));
            Assert.That(elevated.Velocity.y, Is.GreaterThan(direct.Velocity.y));
            Assert.That(hands.Throw(), Is.True);
            Assert.That(Vector3.Distance(item.GetComponent<Rigidbody>().linearVelocity, elevated.Velocity), Is.LessThan(.001f));
        }

        [Test]
        public void ActiveViewOverridesStaleAssignedCameraAndFollowsPitch()
        {
            Camera stale = (Camera)Get(hands, "lens");
            stale.transform.rotation = Quaternion.Euler(65f, 0f, 0f);
            Camera view = Make("Active view", Vector3.zero).AddComponent<Camera>();
            view.transform.SetParent(hands.transform);
            view.tag = "MainCamera";
            var previousMains = new List<Camera>();
            foreach (Camera other in Camera.allCameras)
                if (other != view && other.CompareTag("MainCamera"))
                { previousMains.Add(other); other.enabled = false; }
            try
            {
                foreach (float pitch in new[] { -60f, 0f, 60f })
                {
                    view.transform.rotation = Quaternion.Euler(pitch, 35f, 0f);
                    Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch launch), Is.True);
                    Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
                    Vector3 expected = Quaternion.AngleAxis(-15f, view.cameraToWorldMatrix.MultiplyVector(Vector3.right).normalized) * ray.direction;
                    Assert.That(Vector3.Dot(launch.Velocity.normalized, expected), Is.GreaterThan(.999f));
                    Assert.That(Vector3.Angle(launch.Velocity, ray.direction), Is.EqualTo(15f).Within(.01f));
                    var trace = new ThrowTrajectory();
                    ThrowImpact impact = trace.Trace(launch, hands.transform, item.transform, .02f, .12f);
                    Assert.That(impact.HasHit, Is.False);
                    if (pitch < 0f) Assert.That(trace.Points[1].y, Is.GreaterThan(launch.Origin.y));
                }
            }
            finally
            {
                foreach (Camera other in previousMains) if (other != null) other.enabled = true;
            }
        }

        [Test]
        public void StartingParkedItemRegainsCollisionOnRelease()
        {
            var prop = Make("Parked lamp", Vector3.forward);
            var collider = prop.AddComponent<BoxCollider>();
            collider.enabled = false;
            var rigidbody = prop.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            var parked = prop.AddComponent<HeldItem>();
            parked.AttachTo(socket);
            parked.Release(Vector3.forward * 6f);
            Assert.That(collider.enabled, Is.True, "ParkPhysics disables colliders only while carried.");
            Assert.That(rigidbody.isKinematic, Is.False);
        }

        [Test]
        public void LaunchOriginFollowsMovedHandWithoutPhysicsSync()
        {
            bool previous = Physics.autoSyncTransforms;
            Physics.autoSyncTransforms = false;
            try
            {
                socket.position += Vector3.up * 2f;
                item.TryGetThrowLaunch(Vector3.forward * 6f, out ThrowLaunch launch);
                Vector3 actualCentre = body.transform.TransformPoint(body.centerOfMass);
                Assert.That((launch.Origin - actualCentre).magnitude, Is.LessThan(.001f));
            }
            finally { Physics.autoSyncTransforms = previous; }
        }

        [Test]
        public void NegativeStrengthCannotThrowBackwards()
        {
            stats.StrengthMultiplier = -5f;
            Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch launch), Is.True);
            Assert.That(launch.Velocity, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void PreviewAndReleaseShareVisibleCameraOrigin()
        {
            body.centerOfMass = new Vector3(.03f, .02f, 0f);
            Camera camera = (Camera)Get(hands, "lens");
            camera.transform.rotation = Quaternion.Euler(-35f, 40f, 0f);
            Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch launch), Is.True);
            Vector3 local = camera.transform.InverseTransformPoint(launch.Origin);
            Assert.That(local.x, Is.EqualTo(.18f).Within(.002f));
            Assert.That(local.y, Is.EqualTo(-.12f).Within(.002f));
            Assert.That(local.z, Is.GreaterThan(camera.nearClipPlane));
            Assert.That(hands.Throw(), Is.True);
            Vector3 actual = body.transform.TransformPoint(body.centerOfMass);
            Assert.That((actual - launch.Origin).magnitude, Is.LessThan(.002f));
            Assert.That((body.linearVelocity - launch.Velocity).magnitude, Is.LessThan(.001f));
        }

        [Test]
        public void NewPlayerMaximumSpeedIsTwelve()
        {
            var player = Make("New hero", Vector3.zero);
            player.SetActive(false);
            Assert.That(player.AddComponent<ItemHands>().MaximumThrowSpeed, Is.EqualTo(12f));
        }

        [Test]
        public void CameraOffsetCannotTeleportItemThroughThinWall()
        {
            Make("Thin wall", Vector3.forward * .25f).AddComponent<BoxCollider>().size = new Vector3(4f, 4f, .02f);
            Physics.SyncTransforms();
            Assert.That(hands.TryGetThrowLaunch(1f, out ThrowLaunch launch), Is.True);
            Assert.That(launch.Origin.z + launch.Radius, Is.LessThan(origin.z + .24f));
            Assert.That(hands.Throw(), Is.True);
            Assert.That((body.transform.TransformPoint(body.centerOfMass) - launch.Origin).magnitude, Is.LessThan(.002f));
        }

        [Test]
        public void BlockedEyeRefusesThrowAndKeepsItemHeld()
        {
            Assert.That(hands.TryGetThrowLaunch(1f, out _), Is.True);
            Make("Overlapping wall", Vector3.zero).AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            Assert.That(hands.TryGetThrowLaunch(1f, out _), Is.False);
            Assert.That(hands.Throw(), Is.False);
            Assert.That(hands.Held, Is.SameAs(item));
            Assert.That(item.IsHeld, Is.True);
        }

        [Test]
        public void PlacingStillUsesHandPosition()
        {
            Vector3 before = item.transform.position;
            Assert.That(hands.Place(), Is.True);
            Assert.That((item.transform.position - before).magnitude, Is.LessThan(.001f));
        }

        [Test]
        public void ZeroPowerStillFallsUnderGravity()
        {
            hands.TryGetThrowLaunch(0f, out ThrowLaunch launch);
            var trace = new ThrowTrajectory();
            ThrowImpact result = trace.Trace(launch, hands.transform, item.transform, .02f, 1f);
            Assert.That(result.HasHit, Is.False);
            Assert.That(trace.Points[result.PointCount - 1].y, Is.LessThan(launch.Origin.y - 4f));
        }

        [Test]
        public void StopsAtFirstWallAndReportsContactSurface()
        {
            Make("Near wall", Vector3.forward).AddComponent<BoxCollider>().size = new Vector3(4f, 4f, .1f);
            Make("Far wall", Vector3.forward * 2f).AddComponent<BoxCollider>().size = new Vector3(4f, 4f, .1f);
            Physics.SyncTransforms();
            var trace = new ThrowTrajectory();
            var launch = new ThrowLaunch(origin, Vector3.forward * 6f, Vector3.zero, 0f, .1f);
            ThrowImpact hit = trace.Trace(launch, hands.transform, item.transform, .02f, 1f);
            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.Point.z - origin.z, Is.EqualTo(.95f).Within(.02f));
            Assert.That(trace.Points[hit.PointCount - 1].z - origin.z, Is.EqualTo(.85f).Within(.02f));
            Assert.That(Vector3.Dot(hit.Normal, Vector3.back), Is.GreaterThan(.99f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DetectsMovedDynamicObjectsAndCharactersWithoutPhysicsStep(bool character)
        {
            GameObject obstacle = Make("Moving obstacle", Vector3.right * 10f);
            if (character) obstacle.AddComponent<CharacterController>();
            else
            {
                obstacle.AddComponent<BoxCollider>();
                obstacle.AddComponent<Rigidbody>().useGravity = false;
            }
            Physics.SyncTransforms();
            obstacle.transform.position = origin + Vector3.forward;
            var trace = new ThrowTrajectory();
            var launch = new ThrowLaunch(origin, Vector3.forward * 6f, Vector3.zero, 0f, .1f);
            ThrowImpact hit = trace.Trace(launch, hands.transform, item.transform, .02f, 1f);
            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.Point.z - origin.z, Is.LessThan(1.1f));
            obstacle.transform.position = origin + Vector3.right * 10f;
            Assert.That(trace.Trace(launch, hands.transform, item.transform, .02f, 1f).HasHit, Is.False);
        }

        [Test]
        public void DetectsInitialOverlap()
        {
            Make("Overlapping wall", Vector3.zero).AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            var trace = new ThrowTrajectory();
            ThrowImpact hit = trace.Trace(new ThrowLaunch(origin, Vector3.forward, Vector3.zero, 0f, .1f),
                hands.transform, item.transform, .02f, 1f);
            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.PointCount, Is.EqualTo(1));
        }

        [Test]
        public void IgnoresTriggersAndOwner()
        {
            var ownerCollider = Make("Owner collider", Vector3.zero);
            ownerCollider.transform.SetParent(hands.transform);
            ownerCollider.AddComponent<SphereCollider>();
            var trigger = Make("Trigger", Vector3.forward).AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            Physics.SyncTransforms();
            var trace = new ThrowTrajectory();
            ThrowImpact hit = trace.Trace(new ThrowLaunch(origin, Vector3.forward * 4f, Vector3.zero, 0f, .1f),
                hands.transform, item.transform, .02f, 1f);
            Assert.That(hit.HasHit, Is.False);
            Assert.That(trace.Points[hit.PointCount - 1].z - origin.z, Is.GreaterThan(3.9f));
        }

        [Test]
        public void TraceIsBoundedEvenForHugeHorizon()
        {
            var trace = new ThrowTrajectory();
            ThrowImpact hit = trace.Trace(new ThrowLaunch(origin, Vector3.forward, Vector3.zero, 0f, .1f),
                hands.transform, item.transform, .02f, 1000f);
            Assert.That(hit.PointCount, Is.EqualTo(ThrowTrajectory.MaxSegments + 1));
        }

        [Test]
        public void CancellationKeepsItemInHand()
        {
            Call(hands, "BeginPress");
            Assert.That(hands.IsChargingThrow, Is.True);
            Call(hands, "CancelCharge");
            Assert.That(hands.IsChargingThrow, Is.False);
            Assert.That(hands.Held, Is.SameAs(item));
            Assert.That(item.IsHeld, Is.True);
        }

        [TestCase(.1f, 0f)]
        [TestCase(.8f, 6f)]
        public void ReleaseDistinguishesTapAndHold(float seconds, float expectedSpeed)
        {
            Call(hands, "BeginPress");
            Set(hands, "releaseItem", item);
            Set(hands, "releaseHoldSeconds", seconds);
            Call(hands, "ResolveRelease");
            Assert.That(hands.Held, Is.Null);
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(expectedSpeed).Within(.001f));
        }

        [Test]
        public void StartingEmptyDoesNotThrowItemAcquiredDuringPress()
        {
            hands.Place();
            Call(hands, "BeginPress");
            item.AttachTo(socket);
            Set(hands, "held", item);
            Set(hands, "releaseHoldSeconds", .8f);
            Call(hands, "ResolveRelease");
            Assert.That(hands.Held, Is.SameAs(item));
        }

        [Test]
        public void OwnerCollisionIsRestoredAfterLeavingBody()
        {
            // Re-attach with the owner collider present so the guard can cache its pairs.
            hands.Place();
            var owner = hands.gameObject.AddComponent<SphereCollider>();
            owner.radius = .4f;
            item.AttachTo(socket);
            Set(hands, "held", item);
            var collider = item.GetComponent<Collider>();
            hands.Throw();
            Assert.That(Physics.GetIgnoreCollision(collider, owner), Is.True);
            item.transform.position = origin + Vector3.forward * 2f;
            Physics.SyncTransforms();
            Call(item, "FixedUpdate");
            Assert.That(Physics.GetIgnoreCollision(collider, owner), Is.False);
        }

        [Test]
        public void WarmTrajectoryTraceDoesNotAllocateManagedMemory()
        {
            var trace = new ThrowTrajectory();
            var launch = new ThrowLaunch(origin, Vector3.forward * 6f, Physics.gravity, .1f, .1f);
            for (int i = 0; i < 10; i++)
            {
                trace.Trace(launch, hands.transform, item.transform, .02f, 3f);
                hands.TryGetThrowLaunch(1f, out _);
            }
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                trace.Trace(launch, hands.transform, item.transform, .02f, 3f);
                hands.TryGetThrowLaunch(1f, out _);
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.EqualTo(0));
        }

        [Test]
        public void RenderResourcesAreSharedAndReleased()
        {
            Material material = Resources.Load<Material>("ThrowPreview");
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo("DarkFantasy/ThrowPreview"));
            Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False);
            var preview = new ThrowPreview(hands.transform, 0);
            preview.Trajectory.Points[0] = origin;
            preview.Trajectory.Points[1] = origin + Vector3.forward;
            preview.Show(new ThrowImpact(2, true, origin + Vector3.forward, Vector3.back));
            Assert.That(preview.IsVisible, Is.True);
            var renderers = hands.GetComponentsInChildren<LineRenderer>();
            Assert.That(renderers.Length, Is.EqualTo(2));
            foreach (var renderer in renderers) Assert.That(renderer.sharedMaterial, Is.SameAs(material));
            preview.Hide();
            Assert.That(preview.IsVisible, Is.False);
            preview.Dispose();
            Assert.That(hands.GetComponentsInChildren<LineRenderer>(true), Is.Empty);
        }
    }
}
