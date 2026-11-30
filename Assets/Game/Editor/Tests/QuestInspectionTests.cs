using System.Reflection;
using DarkFantasy.Castle;
using DarkFantasy.Inspection;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class QuestInspectionTests
    {
        [Test]
        public void CopyRequiresIssueAndNeverDuplicatesOrRerollsThought()
        {
            var copy = new QuestCopy();
            Assert.IsNull(copy.Read(4)); Assert.IsFalse(copy.Interpreted);
            Assert.IsTrue(copy.Issue()); Assert.IsFalse(copy.Issue());
            string first = copy.Read(-1);
            Assert.AreEqual(first, copy.Read(4)); Assert.AreEqual(-1, copy.IntelligenceAtReading);
        }
        [Test]
        public void PersonalCopiesDoNotShareInterpretationOrOwnership()
        {
            var low = new QuestCopy(); var high = new QuestCopy();
            low.Issue(); Assert.IsFalse(high.Owned); high.Issue();
            Assert.AreNotEqual(low.Read(-1), high.Read(4));
            Assert.AreNotEqual(QuestCopy.Thought(1), QuestCopy.Thought(4));
        }
        [Test]
        public void CastleInspectionUsesTheDisplayVolumeAndHonorsItsAvailability()
        {
            var player = new GameObject("Inspection eye");
            var shelf = new GameObject("Tutorial display");
            try
            {
                var origin = new Vector3(10000f, 10000f, 10000f);
                player.transform.position = origin;
                var camera = player.AddComponent<Camera>();
                var inspection = player.AddComponent<ItemInspectionInput>();
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ItemHands).GetField("lens", fields).SetValue(player.GetComponent<ItemHands>(), camera);
                typeof(ItemInspectionInput).GetMethod("Awake", fields).Invoke(inspection, null);

                shelf.transform.position = origin + Vector3.forward * 1.5f;
                var item = shelf.AddComponent<InspectableItem>();
                var display = shelf.AddComponent<TutorialItemDisplay>();
                var pick = shelf.AddComponent<BoxCollider>();
                pick.center = Vector3.right * .5f;
                pick.size = Vector3.one * .3f;
                pick.isTrigger = true;
                var serialized = new SerializedObject(display);
                serialized.FindProperty("pick").objectReferenceValue = pick;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var pedestal = new GameObject("Solid pedestal", typeof(BoxCollider));
                pedestal.transform.SetParent(shelf.transform, false);
                pedestal.transform.localPosition = Vector3.right;
                pedestal.GetComponent<BoxCollider>().size = Vector3.one * .25f;
                var volume = InteractionVolume.Ensure(item, item.InteractionSurface);
                volume.Shape.center = Vector3.zero;
                Physics.SyncTransforms();

                Assert.That(inspection.Target(), Is.SameAs(item));

                player.transform.position = origin + Vector3.right;
                Physics.SyncTransforms();
                Assert.That(inspection.Target(), Is.Null, "The solid pedestal must not open the item viewer");

                player.transform.position = origin;
                pick.enabled = false;
                Physics.SyncTransforms();
                Assert.That(inspection.Target(), Is.Null, "A display awaiting a purchase must not open inspection");
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(shelf);
            }
        }

        [Test]
        public void DoorConditionsRejectWrongItemsAndPreventDuplicateTransfers()
        {
            var state = new ItemExchangeState("seal"); state.CanIssue = false;
            Assert.IsFalse(state.TryIssue()); state.CanIssue = true;
            Assert.IsTrue(state.TryIssue()); Assert.IsFalse(state.TryIssue());
            Assert.IsFalse(state.TryReceive("seal")); state.CanReceive = true;
            Assert.IsFalse(state.TryReceive("wrong")); Assert.IsFalse(state.TryReceive(null));
            Assert.IsFalse(state.Received); Assert.IsTrue(state.TryReceive("seal"));
            Assert.IsFalse(state.TryReceive("seal"));
        }
    }
}
