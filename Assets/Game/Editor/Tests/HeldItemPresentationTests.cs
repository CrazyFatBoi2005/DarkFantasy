using System.Reflection;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class HeldItemPresentationTests
    {
        [Test]
        public void UnknownItemCaptionDoesNotRevealItsAuthoredName()
        {
            var go = new GameObject("Secret object");
            try
            {
                var item = go.AddComponent<HeldItem>();
                var so = new SerializedObject(item); so.FindProperty("displayName").stringValue = "Тестовый предмет"; so.ApplyModifiedPropertiesWithoutUndo();
                var identity = go.AddComponent<Knowledge.ItemIdentity>(); identity.SetKnown(false);
                Assert.That(HeldItemPresentation.CaptionFor(item), Is.EqualTo("Неизвестный предмет"));
                identity.SetKnown(true);
                Assert.That(HeldItemPresentation.CaptionFor(item), Is.EqualTo("Тестовый предмет"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PresentationHasNoGeometryCopiesOrCameraVisibilityOverrides()
        {
            var root = new GameObject("Real carry fixture") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var hands = root.AddComponent<ItemHands>();
                typeof(ItemHands).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hands, null);
                var presentation = root.GetComponent<HeldItemPresentation>();
                Assert.That(presentation, Is.Not.Null);
                Assert.That(root.GetComponentsInChildren<MeshFilter>(true), Is.Empty);
                Assert.That(root.GetComponentsInChildren<SkinnedMeshRenderer>(true), Is.Empty);
                Assert.That(typeof(HeldItemPresentation).GetMethod("BeginCamera", BindingFlags.Instance | BindingFlags.NonPublic), Is.Null);
                Assert.That(typeof(HeldItemPresentation).Assembly.GetType("DarkFantasy.Items.HeldItemHandView"), Is.Null);
                Assert.That(root.GetComponent<ItemCarryPose>(), Is.Not.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
