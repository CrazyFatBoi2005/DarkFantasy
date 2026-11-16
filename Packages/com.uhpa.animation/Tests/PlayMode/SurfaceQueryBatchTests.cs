using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Tests
{
    public sealed class SurfaceQueryBatchTests
    {
        private static SupportProbeRequest Request(Vector3 point) => new SupportProbeRequest(
            point + Vector3.up, point, Quaternion.identity, Vector3.zero, Vector3.up, 1, 1, 0, 1.5f, 30);

        private static bool RunFrame(UHPASurfaceQueryBatch batch, int[] owners, SupportProbeRequest[] requests, ulong supportId)
        {
            batch.Clear();
            for (int i = 0; i < requests.Length; i++) batch.Add(owners[i / 2], requests[i]);
            batch.Schedule();
            batch.Complete();
            bool valid = true;
            for (int i = 0; i < requests.Length; i++)
            {
                var result = batch.GetResult(i);
                valid &= result.Succeeded && result.Hit.Frame.Id == supportId && result.Hit.Frame.Revision == 1 &&
                    Vector3.Distance(result.Hit.Point, requests[i].Candidate) < 1e-5f;
            }
            return valid;
        }

        [UnityTest]
        public IEnumerator HorizontalLineAboveTheStepLimitMissesAnEqualHeightBoxAndHitsAHighOne()
        {
            const float leg = .7501692f;
            var obstacle = new GameObject("Exact line threshold regression");
            var collider = obstacle.AddComponent<BoxCollider>();
            obstacle.transform.position = new Vector3(1000f, .25f * leg, 1001f);
            collider.size = new Vector3(2f * leg, .5f * leg, .25f * leg);
            Vector3 origin = new Vector3(1000f, (.5f + .002f) * leg, 1000f);
            try
            {
                UnityEngine.Physics.SyncTransforms();
                var physicsScene = UnityEngine.Physics.defaultPhysicsScene;
                using (var batch = new UHPASurfaceQueryBatch(physicsScene, 1))
                {
                    int owner = batch.RegisterOwner(Array.Empty<Collider>());
                    var request = new SupportProbeRequest(origin, origin, Quaternion.identity,
                        Vector3.zero, Vector3.back, 0f, 2f * leg, 0f, 4f * leg, 45f);
                    Assert.That(physicsScene.Raycast(origin, Vector3.forward, out _, 2f * leg,
                        ~0, QueryTriggerInteraction.Ignore), Is.False, "Independent line oracle must miss the equal-height box.");
                    int slot = batch.Add(owner, request);
                    batch.Schedule(); batch.Complete();
                    Assert.That(batch.GetResult(slot).Succeeded, Is.False, "A line above a .5 L top cannot report its vertical face.");
                    collider.size = new Vector3(2f * leg, .7f * leg, .25f * leg);
                    obstacle.transform.position = new Vector3(1000f, .35f * leg, 1001f);
                    UnityEngine.Physics.SyncTransforms();
                    batch.Clear(); slot = batch.Add(owner, request);
                    batch.Schedule(); batch.Complete();
                    var hit = batch.GetResult(slot);
                    Assert.That(hit.Succeeded, Is.True, hit.Failure.ToString());
                    Assert.That(Vector3.Dot(hit.Hit.Normal, Vector3.back), Is.GreaterThan(.99f));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(obstacle); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FiftyFourOwnersTwoFeetHaveZeroManagedAllocationsForOneHundredWarmFrames()
        {
            var floor = new GameObject("Owned 54-body batch floor");
            try
            {
                floor.transform.position = new Vector3(1000, -.1f, 0);
                floor.AddComponent<BoxCollider>().size = new Vector3(30, .2f, 30);
                UnityEngine.Physics.SyncTransforms();
                using (var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene, 108))
                {
                    var owners = new int[54];
                    var requests = new SupportProbeRequest[108];
                    for (int owner = 0; owner < owners.Length; owner++)
                    {
                        owners[owner] = batch.RegisterOwner(Array.Empty<Collider>());
                        for (int foot = 0; foot < 2; foot++)
                            requests[owner * 2 + foot] = Request(new Vector3(1000 + owner % 9 + foot * .2f, 0, owner / 9));
                    }
                    batch.Add(owners[0], requests[0]);
                    batch.Schedule();
                    batch.Complete();
                    var first = batch.GetResult(0);
                    Assert.That(first.Succeeded, Is.True, first.Failure.ToString());
                    for (int i = 0; i < 30; i++) Assert.That(RunFrame(batch, owners, requests, first.Hit.Frame.Id), Is.True);
                    yield return null;

                    var options = ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
                    using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GC.Alloc", 1, options))
                    {
                        Assert.That(recorder.Valid, Is.True, "Cannot claim zero allocations without a working recorder.");
                        recorder.Stop();
                        recorder.Reset();
                        recorder.Start();
                        var calibration = new byte[1024];
                        GC.KeepAlive(calibration);
                        recorder.Stop();
                        Assert.That(recorder.Count, Is.GreaterThan(0), "Recorder must detect a known allocation.");
                        Assert.That(recorder.GetSample(0).Count, Is.GreaterThan(0));
                        bool correct = true;
                        long allocations = 0;
                        for (int frame = 0; frame < 100; frame++)
                        {
                            recorder.Reset();
                            recorder.Start();
                            correct &= RunFrame(batch, owners, requests, first.Hit.Frame.Id);
                            recorder.Stop();
                            if (recorder.Count > 0) allocations += recorder.GetSample(0).Count;
                            // NUnit and coroutine scheduling sit outside the measured region.
                            yield return null;
                        }
                        Assert.That(correct, Is.True);
                        Assert.That(allocations, Is.Zero, "Warmed collect/schedule/complete/parse path must not allocate.");
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(floor); }
        }

        [Test]
        public void LifecycleRejectsPrematureReadsAndOwnerRemovalAndReusesSlotsWithoutStaleHits()
        {
            var floor = new GameObject("Owned batch lifecycle floor");
            try
            {
                floor.transform.position = new Vector3(1000, -.1f, 0);
                floor.AddComponent<BoxCollider>().size = new Vector3(4, .2f, 4);
                UnityEngine.Physics.SyncTransforms();
                var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene, 1);
                try
                {
                    int owner = batch.RegisterOwner(null);
                    var request = Request(new Vector3(1000, 0, 0));
                    batch.Add(owner, request);
                    Assert.Throws<InvalidOperationException>(() => batch.GetResult(0));
                    batch.Schedule();
                    Assert.Throws<InvalidOperationException>(() => batch.UnregisterOwner(owner));
                    Assert.Throws<InvalidOperationException>(() => batch.Schedule());
                    batch.Complete();
                    Assert.That(batch.GetResult(0).Succeeded, Is.True);
                    batch.Clear();
                    floor.GetComponent<Collider>().enabled = false;
                    UnityEngine.Physics.SyncTransforms();
                    batch.Add(owner, request);
                    batch.Schedule();
                    batch.Complete();
                    Assert.That(batch.GetResult(0).Failure, Is.EqualTo(SupportProbeFailure.NoSurface));
                    batch.Clear();
                    batch.UnregisterOwner(owner);
                    Assert.Throws<ArgumentException>(() => batch.Add(owner, request));
                    batch.Dispose();
                    batch.Dispose();
                    Assert.Throws<ObjectDisposedException>(() => batch.Clear());
                }
                finally { batch.Dispose(); }
            }
            finally { UnityEngine.Object.DestroyImmediate(floor); }
        }

        [Test]
        public void IgnoredCapsuleDoesNotReplaceTheFloor()
        {
            var floor = new GameObject("Crawl floor");
            var actor = new GameObject("Overlapping player capsule");
            try
            {
                var point = new Vector3(1000f, 0f, 0f);
                floor.transform.position = point - Vector3.up * .1f;
                floor.AddComponent<BoxCollider>().size = new Vector3(4f, .2f, 4f);
                actor.transform.position = point + Vector3.up * .4f;
                var capsule = actor.AddComponent<CharacterController>();
                capsule.height = .8f;
                capsule.radius = .2f;
                UnityEngine.Physics.SyncTransforms();

                using var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene,
                    ignoreCollider: hit => hit is CharacterController);
                int owner = batch.RegisterOwner(null);
                int slot = batch.Add(owner, Request(point));
                batch.Schedule();
                batch.Complete();
                var result = batch.GetResult(slot);
                Assert.That(result.Succeeded, Is.True, result.Failure.ToString());
                Assert.That(result.Hit.Point.y, Is.EqualTo(point.y).Within(1e-4f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
                UnityEngine.Object.DestroyImmediate(floor);
            }
        }

        [Test]
        public void UsesTheSuppliedLocalPhysicsScene()
        {
            var scene = SceneManager.CreateScene("Owned surface batch local physics", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var floor = new GameObject("Owned local physics floor");
            SceneManager.MoveGameObjectToScene(floor, scene);
            try
            {
                floor.transform.position = new Vector3(1000, -.1f, 0);
                floor.AddComponent<BoxCollider>().size = new Vector3(4, .2f, 4);
                UnityEngine.Physics.SyncTransforms();
                using (var batch = new UHPASurfaceQueryBatch(scene.GetPhysicsScene()))
                {
                    int owner = batch.RegisterOwner(null);
                    batch.Add(owner, Request(new Vector3(1000, 0, 0)));
                    batch.Schedule();
                    batch.Complete();
                    Assert.That(batch.GetResult(0).Succeeded, Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(floor);
                SceneManager.UnloadSceneAsync(scene);
            }
        }

        [Test]
        public void GrowthPreservesCollectedRequestsAndDoesNotShrink()
        {
            using (var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene, 1))
            {
                int owner = batch.RegisterOwner(null);
                batch.Add(owner, default);
                LogAssert.Expect(LogType.Warning, "UHPA surface query capacity grew. Pre-size the shared batch to avoid frame allocations.");
                batch.Add(owner, default);
                batch.Add(owner, default);
                batch.Schedule();
                batch.Complete();
                for (int i = 0; i < 3; i++) Assert.That(batch.GetResult(i).Failure, Is.EqualTo(SupportProbeFailure.InvalidRequest));
                int capacity = batch.Capacity;
                batch.Clear();
                Assert.That(batch.Capacity, Is.EqualTo(capacity));
                batch.Schedule();
                batch.Complete();
                Assert.That(batch.Count, Is.Zero);
            }
        }
    }
}
