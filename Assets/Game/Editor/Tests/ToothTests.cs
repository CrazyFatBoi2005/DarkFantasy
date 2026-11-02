using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Teeth;
using NUnit.Framework;
using UnityEditor;
using DarkFantasy.EditorTools;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ToothTests
    {
        readonly List<GameObject> objects = new List<GameObject>();
        readonly Vector3 origin = new Vector3(9000f, 9000f, 9000f);
        GameObject Make(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        ToothMouth Mouth(int count)
        {
            var host = Make("Player"); host.transform.position = origin; host.AddComponent<NetworkObject>();
            var mouth = host.AddComponent<ToothMouth>(); var slots = new ToothSocket[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Slot_" + i); go.transform.SetParent(host.transform, false);
                slots[i] = go.AddComponent<ToothSocket>();
            }
            mouth.Configure(Make("Tooth visual"), slots); return mouth;
        }
        ToothPickup Pickup(Vector3 offset)
        {
            var item = Make("World tooth"); item.transform.position = origin + offset;
            item.AddComponent<NetworkObject>(); item.AddComponent<BoxCollider>(); item.AddComponent<HeldItem>();
            return item.AddComponent<ToothPickup>();
        }
        [TearDown] public void Cleanup()
        {
            foreach (var obj in objects) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            objects.Clear();
        }
        [Test] public void PrefabsShareOneClosedTwentyTriangleMeshAndInstalledVisualHasNoPhysics()
        {
            var installed = AssetDatabase.LoadAssetAtPath<GameObject>(ToothSetup.InstalledPrefabPath);
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>(ToothSetup.PickupPrefabPath);
            Assert.That(installed, Is.Not.Null); Assert.That(pickup, Is.Not.Null);
            var mesh = installed.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.triangles.Length / 3, Is.EqualTo(20));
            Assert.That(pickup.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(pickup.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(installed.GetComponent<MeshRenderer>().sharedMaterial));
            Assert.That(installed.GetComponent<Collider>(), Is.Null); Assert.That(installed.GetComponent<Rigidbody>(), Is.Null);
            Assert.That(installed.GetComponent<NetworkObject>(), Is.Null);
            Assert.That(pickup.GetComponent<ToothPickup>(), Is.Not.Null); Assert.That(pickup.GetComponent<NetworkObject>(), Is.Not.Null);
            Assert.That(pickup.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(pickup.GetComponent<Rigidbody>().useGravity, Is.False);
            var triangles = mesh.triangles; var vertices = mesh.vertices;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                Assert.That(Vector3.Dot(normal, (a + b + c) / 3f - Vector3.up * .5f), Is.GreaterThan(0f));
            }
        }
        [Test] public void EmptyStartAndEachAcceptedGrantFillsOnePreviouslyFreeSlot()
        {
            var state = new ToothSlotState(4); Assert.That(state.Mask, Is.Zero);
            Assert.That(state.TryGrant("a", 2, out int first), Is.True); Assert.That(first, Is.EqualTo(2));
            Assert.That(state.TryGrant("b", 2, out int second), Is.True); Assert.That(second, Is.EqualTo(3));
            Assert.That(state.Mask, Is.EqualTo(12UL)); Assert.That(state.FreeCount, Is.EqualTo(2));
        }
        [Test] public void EveryFreeRankSelectsExactlyOneDistinctFreePosition()
        {
            var found = new HashSet<int>();
            for (int rank = 0; rank < 5; rank++)
            {
                var state = new ToothSlotState(6); state.TryGrant("existing", 2, out _);
                Assert.That(state.TryGrant("new", rank, out int slot), Is.True);
                Assert.That(slot, Is.Not.EqualTo(2)); found.Add(slot);
            }
            Assert.That(found.Count, Is.EqualTo(5));
        }
        [Test] public void DuplicateGrantAndFullMouthDoNotOverwriteAnySlot()
        {
            var state = new ToothSlotState(1); Assert.That(state.TryGrant("a", 0, out _), Is.True);
            Assert.That(state.TryGrant("a", 0, out _), Is.False);
            Assert.That(state.TryGrant("b", 0, out _), Is.False); Assert.That(state.Mask, Is.EqualTo(1UL));
        }
        [Test] public void RestoringStateRetainsOccupancyAndDeduplicatesReward()
        {
            var before = new ToothSlotState(64); before.TryGrant("a", 63, out _);
            var after = new ToothSlotState(64); after.Restore(before.Mask, before.CaptureGrants());
            Assert.That(after.Mask, Is.EqualTo(1UL << 63));
            Assert.That(after.TryGrant("a", 0, out _), Is.False);
            Assert.That(after.TryGrant("b", 0, out int slot), Is.True); Assert.That(slot, Is.Zero);
        }
        [Test] public void InvalidMaskOrCapacityIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ToothSlotState(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ToothSlotState(65));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ToothSlotState(4).Restore(16, null));
        }
        [Test] public void DifferentWorldTeethHaveDistinctStableLifetimeRewardTokens()
        {
            var a = Pickup(Vector3.forward); var b = Pickup(Vector3.right);
            Assert.That(a.GrantId, Is.Not.EqualTo(b.GrantId));
            Assert.That(a.GrantId, Is.EqualTo(a.GrantId));
        }
        [Test] public void OfflinePickupInstallsAndConsumesExactlyOnce()
        {
            var mouth = Mouth(2); var tooth = Pickup(Vector3.forward);
            Physics.SyncTransforms(); Assert.That(tooth.Collect(mouth), Is.True);
            Assert.That(mouth.ToothCount, Is.EqualTo(1)); Assert.That(tooth.Consumed, Is.True);
            Assert.That(tooth.gameObject.activeSelf, Is.False); Assert.That(tooth.Collect(mouth), Is.False);
            Assert.That(mouth.ToothCount, Is.EqualTo(1));
        }
        [Test] public void FullMouthLeavesPickupInWorld()
        {
            var mouth = Mouth(1); Assert.That(mouth.TryGrant("first", out _), Is.True);
            var tooth = Pickup(Vector3.forward); Physics.SyncTransforms();
            Assert.That(tooth.Collect(mouth), Is.False); Assert.That(tooth.Consumed, Is.False);
            Assert.That(tooth.gameObject.activeSelf, Is.True);
        }
        [Test] public void RangeAndWallPreventCollectionWithoutConsumingReward()
        {
            var mouth = Mouth(2); var far = Pickup(Vector3.forward * 4f);
            Physics.SyncTransforms(); Assert.That(far.Collect(mouth), Is.False);
            var tooth = Pickup(Vector3.forward * 2f);
            var wall = Make("Wall"); wall.transform.position = origin + Vector3.forward;
            wall.AddComponent<BoxCollider>(); Physics.SyncTransforms();
            Assert.That(tooth.Collect(mouth), Is.False); Assert.That(tooth.Consumed, Is.False);
            Assert.That(mouth.ToothCount, Is.Zero);
        }
        [Test] public void SnapshotUsesStableIdsAndRestoresSameSlotsWithoutRerolling()
        {
            var mouth = Mouth(4); mouth.TryGrant("a", out string id); var snapshot = mouth.CaptureState();
            var restored = Mouth(4); restored.RestoreState(snapshot);
            Assert.That(restored.OccupiedMask, Is.EqualTo(mouth.OccupiedMask));
            Assert.That(restored.CaptureState().occupiedSlots, Is.EquivalentTo(new[] { id }));
            Assert.That(restored.TryGrant("a", out _), Is.False);
        }
        [Test] public void HeadScaleHidesInstalledToothWithoutChangingOccupancy()
        {
            var mouth = Mouth(1); mouth.TryGrant("a", out _);
            var socket = mouth.GetComponentInChildren<ToothSocket>();
            var tooth = socket.transform.GetChild(0); Vector3 before = tooth.lossyScale;
            mouth.transform.localScale = Vector3.one * .0001f;
            Assert.That(tooth.lossyScale.magnitude, Is.LessThan(before.magnitude * .001f));
            Assert.That(mouth.ToothCount, Is.EqualTo(1));
        }
    }
}
