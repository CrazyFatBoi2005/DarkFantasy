using System;
using NUnit.Framework;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    public sealed class BatchedPhysicsSupportQueryTests
    {
        private static readonly Vector3 Origin = new Vector3(50, 0, 0);

        private static SupportProbeRequest Request(Vector3 point, int scenario = 0)
        {
            return new SupportProbeRequest(point + Vector3.up * (scenario == 3 ? .2f : 1f), point,
                Quaternion.identity, scenario == 7 ? Vector3.down * .1f : Vector3.zero,
                Vector3.up, 1, 1, 0, scenario == 3 ? .3f : 1.5f, scenario == 2 ? 15 : 30);
        }

        private sealed class Fixture : IDisposable
        {
            public readonly GameObject Root = new GameObject("Owned batched support fixture");
            public Fixture() { Root.transform.position = Origin; }
            public BoxCollider Box(Vector3 local, Vector3 size, Transform parent = null)
            {
                var go = new GameObject("Owned query geometry");
                go.transform.SetParent(parent == null ? Root.transform : parent, false);
                go.transform.localPosition = local;
                var collider = go.AddComponent<BoxCollider>();
                collider.size = size;
                return collider;
            }
            public void Dispose() { UnityEngine.Object.DestroyImmediate(Root); }
        }

        private static Transform PlatformOwner(Collider collider)
        {
            var marker = collider.GetComponentInParent<LabSurfaceIdentity>();
            return marker == null ? collider.transform : marker.transform;
        }

        // Mirrors PhysicsSupportQueryTests: flat, nearest, steep, unreachable, missing,
        // obstructed origin, triggers/self, tilted sole, layer mask, invalid request, saturation.
        [TestCase(0, SupportProbeFailure.None)]
        [TestCase(1, SupportProbeFailure.None)]
        [TestCase(2, SupportProbeFailure.TooSteep)]
        [TestCase(3, SupportProbeFailure.OutOfReach)]
        [TestCase(4, SupportProbeFailure.NoSurface)]
        [TestCase(5, SupportProbeFailure.OriginObstructed)]
        [TestCase(6, SupportProbeFailure.None)]
        [TestCase(7, SupportProbeFailure.None)]
        [TestCase(8, SupportProbeFailure.None)]
        [TestCase(9, SupportProbeFailure.InvalidRequest)]
        [TestCase(10, SupportProbeFailure.BufferFull)]
        [TestCase(11, SupportProbeFailure.None)]
        public void ThreeOwnersTwoFeetMatchLegacyAndCompatibilityAdapter(int scenario, SupportProbeFailure expected)
        {
            using (var fixture = new Fixture())
            using (var resolver = new PhysicsSupportFrameResolver(PlatformOwner))
            using (var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene,
                maxHits: scenario == 10 ? 2 : 4, resolver: resolver,
                layerMask: scenario == 8 ? 1 << 30 : UnityEngine.Physics.DefaultRaycastLayers))
            {
                if (scenario != 4)
                {
                    var floor = fixture.Box(Vector3.down * .1f, new Vector3(12, .2f, 4));
                    if (scenario == 7) floor.transform.rotation = Quaternion.Euler(0, 0, 20);
                    if (scenario == 8) floor.gameObject.layer = 30;
                }
                if (scenario == 1 || scenario == 2 || scenario == 3 || scenario == 8 || scenario == 10)
                {
                    var blocker = fixture.Box(Vector3.up * (scenario == 3 ? .6f : .4f), new Vector3(12, .1f, 4));
                    if (scenario == 2) blocker.transform.rotation = Quaternion.Euler(0, 0, 35);
                }
                if (scenario == 5) fixture.Box(Vector3.up, new Vector3(12, .2f, 4));
                var tokens = new int[3];
                var adapters = new BatchedSupportQuery[3];
                var legacy = new LabPhysicsSupportQuery[3];
                var requests = new SupportProbeRequest[6];
                var reference = new SupportProbeResult[6];
                var immediate = new SupportProbeResult[6];
                try
                {
                    for (int owner = 0; owner < 3; owner++)
                    {
                        var actor = new GameObject("Owned actor");
                        actor.transform.SetParent(fixture.Root.transform, false);
                        var own = fixture.Box(Vector3.up * (scenario == 11 ? 1f : .7f), new Vector3(2, .15f, 2), actor.transform);
                        // Owners share these rays but each has a separate ignore set. Other bodies' colliders
                        // stay out of the ray, including the case where the ray starts inside its own body.
                        own.transform.localPosition += Vector3.forward * (owner * .8f);
                        own.size = new Vector3(2, .15f, .6f);
                        if (scenario != 6 && scenario != 11) own.enabled = false;
                        if (scenario == 6)
                        {
                            var trigger = fixture.Box(new Vector3(0, .85f, owner * .8f), new Vector3(2, .1f, .6f));
                            trigger.isTrigger = true;
                        }
                        var ignored = new Collider[] { own };
                        tokens[owner] = batch.RegisterOwner(ignored);
                        adapters[owner] = new BatchedSupportQuery(batch, ignored);
                        legacy[owner] = new LabPhysicsSupportQuery(actor.transform, scenario == 10 ? 2 : 32,
                            layerMask: scenario == 8 ? 1 << 30 : UnityEngine.Physics.DefaultRaycastLayers);
                        for (int foot = 0; foot < 2; foot++)
                        {
                            int index = owner * 2 + foot;
                            // At x=0 all tilted patches are below the ray origin.
                            var point = Origin + new Vector3(foot * .1f, 0, owner * .8f);
                            requests[index] = scenario == 9 ? default : Request(point, scenario);
                        }
                    }
                    UnityEngine.Physics.SyncTransforms();
                    for (int i = 0; i < 6; i++)
                    {
                        reference[i] = legacy[i / 2].Probe(requests[i]);
                        immediate[i] = adapters[i / 2].Probe(requests[i]);
                        Assert.That(reference[i].Failure, Is.EqualTo(expected), "Legacy fixture must exercise the intended rule.");
                        AssertEquivalent(reference[i], immediate[i], false);
                    }
                    batch.Clear();
                    for (int i = 0; i < 6; i++) Assert.That(batch.Add(tokens[i / 2], requests[i]), Is.EqualTo(i));
                    batch.Schedule();
                    batch.Complete();
                    for (int i = 0; i < 6; i++)
                    {
                        var result = batch.GetResult(i);
                        AssertEquivalent(reference[i], result, false);
                        AssertEquivalent(immediate[i], result, true);
                    }
                    batch.Clear();
                }
                finally
                {
                    batch.Clear();
                    for (int i = 0; i < 3; i++)
                    {
                        adapters[i]?.Dispose();
                        legacy[i]?.Dispose();
                    }
                }
            }
        }

        private static void AssertEquivalent(SupportProbeResult expected, SupportProbeResult actual, bool sharedIdentity)
        {
            Assert.That(actual.Failure, Is.EqualTo(expected.Failure));
            if (!expected.Succeeded) return;
            // Independent registries deliberately mint different numeric IDs (also a legacy invariant).
            if (sharedIdentity) Assert.That(actual.Hit.Frame.Id, Is.EqualTo(expected.Hit.Frame.Id));
            Assert.That(actual.Hit.Frame.Revision, Is.EqualTo(expected.Hit.Frame.Revision));
            Assert.That(Vector3.Distance(actual.Hit.Frame.Pose.position, expected.Hit.Frame.Pose.position), Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(actual.Hit.Frame.Pose.rotation, expected.Hit.Frame.Pose.rotation), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(actual.Hit.Point, expected.Hit.Point), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(actual.Hit.Normal, expected.Hit.Normal), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(actual.JointPose.position, expected.JointPose.position), Is.LessThan(1e-5f));
        }

        [Test]
        public void PlatformIdentityPoseAndGeometryRevisionMatchLegacyAtThreeTimesteps()
        {
            foreach (float dt in new[] { 1f / 30, 1f / 60, 1f / 120 })
            using (var fixture = new Fixture())
            using (var resolver = new PhysicsSupportFrameResolver(PlatformOwner))
            using (var registry = new LabSupportFrameRegistry())
            using (var legacy = new LabPhysicsSupportQuery(registry: registry))
            using (var batch = new UHPASurfaceQueryBatch(UnityEngine.Physics.defaultPhysicsScene, resolver: resolver))
            using (var adapter = new BatchedSupportQuery(batch))
            {
                var owners = new[] { batch.RegisterOwner(null), batch.RegisterOwner(null), batch.RegisterOwner(null) };
                fixture.Root.AddComponent<LabSurfaceIdentity>().Initialize("Owned batched platform");
                var floor = fixture.Box(Vector3.down * .1f, new Vector3(4, .2f, 4));
                UnityEngine.Physics.SyncTransforms();
                var first = adapter.Probe(Request(Origin));
                var oldFirst = legacy.Probe(Request(Origin));
                Assert.That(first.Succeeded, Is.True);
                AssertEquivalent(oldFirst, first, false);
                Assert.That(SupportAnchor.TryCapture(first.Hit.Frame, first.ContactPose, first.Hit.Normal,
                    new SupportMotionLimits(.2f, 30, 30, Vector3.up), out var anchor, out _), Is.True);
                for (int i = 1; i <= Mathf.CeilToInt(1 / dt); i++)
                {
                    fixture.Root.transform.SetPositionAndRotation(Origin + Vector3.forward * (i * dt * .1f), Quaternion.Euler(0, i * dt * 20, 0));
                    UnityEngine.Physics.SyncTransforms();
                    var point = fixture.Root.transform.position;
                    var current = adapter.Probe(Request(point));
                    AssertEquivalent(legacy.Probe(Request(point)), current, false);
                    Assert.That(current.Hit.Frame.Id, Is.EqualTo(first.Hit.Frame.Id));
                    Assert.That(current.Hit.Frame.Revision, Is.EqualTo(first.Hit.Frame.Revision));
                    Assert.That(anchor.Resolve(adapter, dt).Succeeded, Is.True);
                    batch.Clear();
                    for (int probe = 0; probe < 6; probe++) batch.Add(owners[probe / 2], Request(point));
                    batch.Schedule();
                    batch.Complete();
                    for (int probe = 0; probe < 6; probe++) AssertEquivalent(current, batch.GetResult(probe), true);
                    batch.Clear();
                }
                floor.transform.localPosition += Vector3.right * .01f;
                AssertRevisionMatch(adapter, legacy, first.Hit.Frame.Id, oldFirst.Hit.Frame.Id, 2);
                for (int i = 1; i <= 8; i++)
                {
                    floor.transform.localScale = new Vector3(1 + i * .000025f, 1, 1);
                    adapter.TryGetFrame(first.Hit.Frame.Id, out _);
                    legacy.TryGetFrame(oldFirst.Hit.Frame.Id, out _);
                }
                adapter.TryGetFrame(first.Hit.Frame.Id, out var scaled);
                Assert.That(scaled.Revision, Is.GreaterThan(2));
                resolver.Invalidate(floor);
                registry.Invalidate(floor);
                AssertRevisionMatch(adapter, legacy, first.Hit.Frame.Id, oldFirst.Hit.Frame.Id, scaled.Revision + 1);
                floor.enabled = false;
                Assert.That(adapter.TryGetFrame(first.Hit.Frame.Id, out _), Is.False);
                Assert.That(legacy.TryGetFrame(oldFirst.Hit.Frame.Id, out _), Is.False);
                floor.enabled = true;
                AssertRevisionMatch(adapter, legacy, first.Hit.Frame.Id, oldFirst.Hit.Frame.Id, scaled.Revision + 2);
                UnityEngine.Object.DestroyImmediate(floor.gameObject);
                Assert.That(adapter.TryGetFrame(first.Hit.Frame.Id, out _), Is.False);
                fixture.Box(Vector3.down * .1f, new Vector3(4, .2f, 4));
                UnityEngine.Physics.SyncTransforms();
                var replacement = adapter.Probe(Request(fixture.Root.transform.position));
                Assert.That(replacement.Succeeded, Is.True);
                Assert.That(replacement.Hit.Frame.Id, Is.Not.EqualTo(first.Hit.Frame.Id));
            }
        }

        private static void AssertRevisionMatch(ISupportFrameSource current, ISupportFrameSource legacy, ulong id, ulong oldId, uint revision)
        {
            Assert.That(current.TryGetFrame(id, out var frame), Is.True);
            Assert.That(legacy.TryGetFrame(oldId, out var oldFrame), Is.True);
            Assert.That(frame.Revision, Is.EqualTo(revision));
            Assert.That(frame.Revision, Is.EqualTo(oldFrame.Revision));
        }
    }
}
