using DarkFantasy.FranksConveyor;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class InteractionVolumeTests
    {
        private static bool IsItem(Collider collider) => collider.GetComponentInParent<HeldItem>();

        [Test]
        public void AimAndSolidUseIndependentShapesAndWallsStillBlock()
        {
            var item = new GameObject("Item");
            var wall = new GameObject("Wall");
            try
            {
                var solid = item.AddComponent<BoxCollider>();
                var owner = item.AddComponent<HeldItem>();
                item.transform.position = new Vector3(9300f, 9300f, 9302f);
                var volume = InteractionVolume.Ensure(owner, solid);
                volume.Shape.size = new Vector3(2, 1, 1);
                var edge = new Ray(new Vector3(9300.8f, 9300f, 9300f), Vector3.forward);
                Physics.SyncTransforms();

                Assert.That(Physics.Raycast(edge, 3f, ~0, QueryTriggerInteraction.Ignore), Is.False);
                Assert.That(Physics.Raycast(edge, 3f), Is.False, "Ordinary queries must not hit the interaction volume.");
                Assert.That(InteractionAim.TryHit(edge, 3f, null, IsItem, out var hit), Is.True);
                Assert.That(hit.collider, Is.SameAs(volume.Shape));
                Assert.That(InteractionAim.PhysicalSurface(hit.collider), Is.SameAs(solid));

                var blocker = wall.AddComponent<BoxCollider>();
                wall.transform.position = new Vector3(9300f, 9300f, 9301f);
                blocker.size = Vector3.one * 2f;
                Physics.SyncTransforms();
                Assert.That(InteractionAim.TryHit(edge, 3f, null, IsItem, out _), Is.False, "A solid wall blocks the volume.");
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void NarrowAuthoredVolumeDoesNotFallBackToTheSolid()
        {
            var item = new GameObject("Item");
            try
            {
                item.transform.position = new Vector3(9310f, 9310f, 9312f);
                var solid = item.AddComponent<BoxCollider>();
                var owner = item.AddComponent<HeldItem>();
                InteractionVolume.Ensure(owner, solid).Shape.size = Vector3.one * .2f;
                var ray = new Ray(new Vector3(9310.4f, 9310f, 9310f), Vector3.forward);
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(ray, 3f, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(InteractionAim.TryHit(ray, 3f, null, IsItem, out _), Is.False);
            }
            finally { Object.DestroyImmediate(item); }
        }

        [Test]
        public void FarmLanternPrefabHasEditableAimColliderBesideUnchangedSolidCollider()
        {
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
            var body = lantern.GetComponent<BoxCollider>();
            var volume = lantern.GetComponentInChildren<InteractionVolume>(true);
            Assert.That(volume, Is.Not.Null);
            Assert.That(volume.PhysicalCollider, Is.SameAs(body));
            Assert.That(volume.Shape.isTrigger, Is.True);
            Assert.That(body.isTrigger, Is.False);
            Assert.That(body.size.y, Is.EqualTo(.35f).Within(.001f));
            Assert.That(volume.Shape.size.x, Is.GreaterThan(body.size.x + .2f));
            Assert.That(volume.Shape.size.y, Is.GreaterThan(body.size.y + .15f));
        }

        [Test]
        public void FarmLanternCanBePickedUpOutsideItsPhysicalBody()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
            var lantern = (GameObject)PrefabUtility.InstantiatePrefab(source);
            var player = new GameObject("Pickup player");
            try
            {
                var origin = new Vector3(9350f, 9350f, 9350f);
                lantern.transform.SetPositionAndRotation(origin + Vector3.forward * 1.35f, Quaternion.identity);
                var eye = new GameObject("Eye").AddComponent<Camera>();
                eye.transform.SetParent(player.transform);
                eye.transform.SetPositionAndRotation(origin + Vector3.right * .18f + Vector3.up * .24f, Quaternion.identity);
                var socket = new GameObject("Socket").transform;
                socket.SetParent(player.transform);
                var hands = player.AddComponent<ItemHands>();
                var data = new SerializedObject(hands);
                data.FindProperty("rightSocket").objectReferenceValue = socket;
                data.FindProperty("lens").objectReferenceValue = eye;
                data.FindProperty("reachSeconds").floatValue = 0f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var body = lantern.GetComponent<BoxCollider>();
                var ray = new Ray(eye.transform.position, eye.transform.forward);
                Physics.SyncTransforms();

                Assert.That(body.Raycast(ray, out _, 2f), Is.False);
                Assert.That(hands.GetPickupTarget(), Is.SameAs(lantern.GetComponent<HeldItem>()));
                Assert.That(hands.TryTake(), Is.True);
                Assert.That(hands.Held, Is.SameAs(lantern.GetComponent<HeldItem>()));
                Assert.That(lantern.GetComponentInChildren<InteractionVolume>().Shape.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(lantern);
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void FarmControlUsesAimVolumeWhenPhysicalShapeIsMissed()
        {
            var player = new GameObject("Player");
            var button = new GameObject("Button");
            try
            {
                player.transform.position = new Vector3(9320f, 9320f, 9320f);
                button.transform.position = player.transform.position + Vector3.forward * 2f + Vector3.up * 1.2f;
                var interaction = button.AddComponent<ConveyorInteraction>();
                var physical = button.AddComponent<BoxCollider>();
                physical.size = Vector3.one * .2f;
                InteractionVolume.Ensure(interaction, physical).Shape.size = Vector3.one * .7f;
                var actor = player.AddComponent<ConveyorPlayerInteraction>();
                var ray = new Ray(player.transform.position + Vector3.up * 1.2f + Vector3.right * .25f, Vector3.forward);
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(ray, 3f, ~0, QueryTriggerInteraction.Ignore), Is.False);
                Assert.That(actor.PickTarget(ray), Is.SameAs(interaction));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(button);
            }
        }
    }
}
