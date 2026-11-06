using System.Collections;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Physics;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Tests
{
    public sealed class PhysicsRigTests
    {
        [Test]
        public void AlreadyDestroyedPhysicalObjectsCanBeDisposed()
        {
            using (var fixture = new TestRigFixture())
            {
                var bridge = PhysicsRigBuilder.Build(fixture.Binding, null);
                Object.DestroyImmediate(bridge.Bodies[0].transform.parent.gameObject);
                Assert.DoesNotThrow(() => bridge.Dispose());
                Assert.That(bridge.WritingPhysicsPose, Is.False);
                Assert.DoesNotThrow(() => bridge.Dispose());
            }
        }
        [UnityTest]
        public IEnumerator PositiveUnityJointRangeAllowsPositiveChildRotation()
        {
            var parent = new GameObject("Joint reference");
            var child = new GameObject("Joint child");
            try
            {
                parent.transform.position = new Vector3(200, 10, 0);
                child.transform.position = parent.transform.position + Vector3.down;
                var fixedBody = parent.AddComponent<Rigidbody>();
                fixedBody.isKinematic = true;
                var moving = child.AddComponent<Rigidbody>();
                moving.useGravity = false;
                moving.solverIterations = 32;
                var joint = child.AddComponent<ConfigurableJoint>();
                joint.connectedBody = fixedBody;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = Vector3.down;
                joint.axis = PhysicsJointCalibration.UnityHingeAxis(Vector3.down, Vector3.forward);
                joint.secondaryAxis = Vector3.up;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = ConfigurableJointMotion.Limited;
                joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Locked;
                joint.lowAngularXLimit = new SoftJointLimit { limit = 0 };
                joint.highAngularXLimit = new SoftJointLimit { limit = 30 };
                yield return new WaitForFixedUpdate();
                moving.rotation = Quaternion.AngleAxis(20, Vector3.right);
                for (int i = 0; i < 10; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(Quaternion.Angle(moving.rotation, Quaternion.AngleAxis(20, Vector3.right)), Is.LessThan(1));
            }
            finally { Object.DestroyImmediate(child); Object.DestroyImmediate(parent); }
        }
        [UnityTest]
        public IEnumerator PositiveCharacterJointRangeAllowsPositiveChildRotation()
        {
            var parent = new GameObject("Joint reference");
            var child = new GameObject("Joint child");
            try
            {
                parent.transform.position = new Vector3(200, 10, 0);
                child.transform.position = parent.transform.position + Vector3.down;
                var fixedBody = parent.AddComponent<Rigidbody>();
                fixedBody.isKinematic = true;
                var moving = child.AddComponent<Rigidbody>();
                moving.useGravity = false;
                moving.solverIterations = 32;
                var joint = child.AddComponent<CharacterJoint>();
                joint.connectedBody = fixedBody;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = Vector3.down;
                joint.axis = PhysicsJointCalibration.UnityHingeAxis(Vector3.down, Vector3.forward);
                joint.swingAxis = Vector3.up;
                joint.lowTwistLimit = new SoftJointLimit { limit = 0 };
                joint.highTwistLimit = new SoftJointLimit { limit = 30 };
                yield return new WaitForFixedUpdate();
                moving.rotation = Quaternion.AngleAxis(20, Vector3.right);
                for (int i = 0; i < 10; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(Quaternion.Angle(moving.rotation, Quaternion.AngleAxis(20, Vector3.right)), Is.LessThan(1));
            }
            finally { Object.DestroyImmediate(child); Object.DestroyImmediate(parent); }
        }
        [Test]
        public void NonReadableHeadGeometryCannotSilentlyUseATinyFallback()
        {
            using (var fixture = new TestRigFixture())
            {
                var mesh = new Mesh();
                try
                {
                    mesh.vertices = new[] { Vector3.up * 1.8f, Vector3.up * 2, Vector3.up * 1.8f + Vector3.right * .2f };
                    mesh.triangles = new[] { 0, 1, 2 };
                    mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1 }, 3).ToArray();
                    mesh.bindposes = new[] { fixture.Binding[BoneRole.Head].worldToLocalMatrix * fixture.Root.transform.localToWorldMatrix };
                    var skin = fixture.Root.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = mesh;
                    skin.bones = new[] { fixture.Binding[BoneRole.Head] };
                    mesh.UploadMeshData(true);
                    Assert.Throws<System.InvalidOperationException>(() => PhysicsRigBuilder.Build(fixture.Binding, null));
                    fixture.Definition.Configure(fixture.Definition.Bones.Select(b => b.Role == BoneRole.Head ?
                        b.WithPhysicsSphere(Vector3.zero, .2f) : b), "synthetic");
                    using (var calibrated = PhysicsRigBuilder.Build(fixture.Binding, null))
                    {
                        var volume = calibrated.ContactColliders(BoneRole.Head).OfType<SphereCollider>().Single();
                        Assert.That(volume.radius, Is.EqualTo(.2f).Within(1e-5));
                    }
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }
        [UnityTest]
        public IEnumerator SelfCollisionExclusionsSurviveStopAndEnter()
        {
            using (var fixture = new TestRigFixture())
            using (var bridge = PhysicsRigBuilder.Build(fixture.Binding, null))
            {
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    bridge.Enter(new BodyState(LimbAvailability.All, HandMask.None, 0), Vector3.zero);
                    yield return new WaitForFixedUpdate();
                    var volumes = bridge.Bodies.SelectMany(b => b.GetComponentsInChildren<Collider>()).ToArray();
                    for (int i = 0; i < volumes.Length; i++)
                        for (int j = i + 1; j < volumes.Length; j++)
                            Assert.That(UnityEngine.Physics.GetIgnoreCollision(volumes[i], volumes[j]), Is.True,
                                volumes[i].transform.parent.name + " / " + volumes[j].transform.parent.name);
                    bridge.Stop();
                }
            }
        }
        [Test]
        public void ScaledVisualRigProducesScaleOnePhysicsBodies()
        {
            using (var fixture = new TestRigFixture(100))
            {
                using (var bridge = PhysicsRigBuilder.Build(fixture.Binding, null))
                {
                    foreach (var body in bridge.Bodies)
                        Assert.That(Vector3.Distance(body.transform.lossyScale, Vector3.one), Is.LessThan(1e-5));
                }
            }
        }
        [Test]
        public void EnterPreservesInitialPose()
        {
            using (var fixture = new TestRigFixture())
            {
                using (var bridge = PhysicsRigBuilder.Build(fixture.Binding, null))
                {
                    var hips = fixture.Binding[BoneRole.Hips].position;
                    bridge.Enter(new BodyState(LimbAvailability.All, HandMask.None, 0), Vector3.zero);
                    bridge.SyncVisualPose();
                    Assert.That(Vector3.Distance(fixture.Binding[BoneRole.Hips].position, hips), Is.LessThan(1e-5));
                }
            }
        }
        [Test]
        public void UnavailableLimbDoesNotRemainRequiredContact()
        {
            using (var fixture = new TestRigFixture())
            {
                using (var bridge = PhysicsRigBuilder.Build(fixture.Binding, null))
                {
                    bridge.Enter(new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1), Vector3.zero);
                    Assert.That(bridge.ContactColliders(BoneRole.LeftLowerLeg).All(c => !c.enabled), Is.True);
                    Assert.That(bridge.ContactColliders(BoneRole.RightLowerLeg).All(c => c.enabled), Is.True);
                }
            }
        }
        [Test]
        public void DisposeRemovesOnlyOwnedObjects()
        {
            var unrelated = new GameObject("Unrelated");
            try
            {
                using (var fixture = new TestRigFixture())
                {
                    var bridge = PhysicsRigBuilder.Build(fixture.Binding, null);
                    bridge.Dispose();
                    Assert.That(unrelated != null, Is.True);
                    Assert.That(fixture.Root != null, Is.True);
                }
            }
            finally { Object.DestroyImmediate(unrelated); }
        }
        [UnityTest]
        public IEnumerator FallCopiesPhysicsPoseWithoutParallelIK()
        {
            var floor = new GameObject("Owned physics floor");
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            using (var fixture = new TestRigFixture())
            using (var bridge = PhysicsRigBuilder.Build(fixture.Binding, null))
            {
                try
                {
                    float start = fixture.Binding[BoneRole.Hips].position.y;
                    bridge.Enter(new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1), Vector3.right * .2f);
                    for (int i = 0; i < Mathf.CeilToInt(2 / Time.fixedDeltaTime); i++)
                    {
                        yield return new WaitForFixedUpdate();
                        bridge.SyncVisualPose();
                    }
                    Assert.That(fixture.Binding[BoneRole.Hips].position.y, Is.LessThan(start - .5f));
                    Assert.That(fixture.Binding[BoneRole.Hips].position.y, Is.GreaterThan(-.1f));
                    Assert.That(bridge.WritingPhysicsPose, Is.True);
                    Assert.That(bridge.CapturePose(), Is.Not.Null);
                }
                finally { Object.DestroyImmediate(floor); }
            }
        }
    }
}
