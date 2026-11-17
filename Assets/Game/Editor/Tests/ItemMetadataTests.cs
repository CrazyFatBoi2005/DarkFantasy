using DarkFantasy.Items;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ItemMetadataTests
    {
        [Test] public void EveryCategoryHasEnglishFallback()
        {
            foreach (ItemCategory category in System.Enum.GetValues(typeof(ItemCategory)))
                StringAssert.IsMatch("^[A-Za-z][A-Za-z ]*$", ItemMetadata.DefaultName(category));
        }
        [Test] public void MigrationFillsMissingMetadataAndIsIdempotent()
        {
            var go = new GameObject("Item_Torch");
            try
            {
                var held = go.AddComponent<HeldItem>();
                Assert.IsTrue(ItemMetadataMigration.Apply(held));
                Assert.AreEqual("Torch", held.DisplayName); Assert.AreEqual(ItemCategory.LightSource, held.Category);
                Assert.IsFalse(ItemMetadataMigration.Apply(held));
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void NewMeshyToothFallbackBecomesToothWithoutChangingAuthoredNames()
        {
            var go = new GameObject("Tooth_05_Pickup(Clone)");
            try
            {
                var held = go.AddComponent<HeldItem>(); var so = new SerializedObject(held);
                so.FindProperty("displayName").stringValue = "Item"; so.FindProperty("itemCategory").intValue = (int)ItemCategory.Miscellaneous; so.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsTrue(ItemMetadataMigration.Apply(held));
                Assert.AreEqual("Tooth", held.DisplayName); Assert.AreEqual(ItemCategory.Material, held.Category);
                Assert.IsFalse(ItemMetadataMigration.Apply(held));
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void MigrationPreservesAuthoredNameCategoryAndQuestId()
        {
            var go = new GameObject("Item_Torch");
            try
            {
                var held = go.AddComponent<HeldItem>();
                var inspectable = go.AddComponent<DarkFantasy.Inspection.InspectableItem>();
                inspectable.Configure("unchanged-quest-id", "Old title", "a", "b", "c");
                var so = new SerializedObject(held); so.FindProperty("displayName").stringValue = "Authored name";
                so.FindProperty("itemCategory").intValue = (int)ItemCategory.Miscellaneous; so.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(ItemMetadataMigration.Apply(held));
                Assert.AreEqual("Authored name", held.DisplayName); Assert.AreEqual(ItemCategory.Miscellaneous, held.Category);
                Assert.AreEqual("Authored name", inspectable.Title); Assert.AreEqual("unchanged-quest-id", inspectable.ItemId);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
