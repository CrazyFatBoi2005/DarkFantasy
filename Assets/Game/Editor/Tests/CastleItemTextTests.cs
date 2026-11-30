using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>The shop describes items from their real stats and effects, using the castle's English copy.</summary>
    public class CastleItemTextTests
    {
        private static EquipmentDefinition Make(ushort id, string name, EquipmentSlot slot, int intelligence, int charisma)
        {
            var definition = ScriptableObject.CreateInstance<EquipmentDefinition>();
            var so = new SerializedObject(definition);
            so.FindProperty("id").intValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("slot").enumValueIndex = (int)slot;
            so.FindProperty("modifiers").FindPropertyRelative("intelligence").intValue = intelligence;
            so.FindProperty("modifiers").FindPropertyRelative("charisma").intValue = charisma;
            so.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        [Test]
        public void StatsAreDescribedInPlainEnglishWithTheSlot()
        {
            var item = Make(1, "Scholar's Hat", EquipmentSlot.Head, 2, -1);
            try
            {
                var info = CastleItemText.Describe(item, 1);
                Assert.AreEqual("Scholar's Hat", info.Name);
                Assert.AreEqual("Head", info.Slot);
                StringAssert.Contains("Intelligence +2", info.Effects);
                StringAssert.Contains("Charisma −1", info.Effects);
            }
            finally { Object.DestroyImmediate(item); }
        }

        [Test]
        public void AnItemWithoutPropertiesSaysSoAndAMissingOneIsHandled()
        {
            var plain = Make(2, "Plain Belt", EquipmentSlot.Waist, 0, 0);
            try
            {
                Assert.AreEqual("No special properties.", CastleItemText.Describe(plain, 2).Effects);
                Assert.AreEqual("Waist", CastleItemText.Describe(plain, 2).Slot);
            }
            finally { Object.DestroyImmediate(plain); }
            var missing = CastleItemText.Describe(null, 9);
            StringAssert.Contains("9", missing.Name);
        }

        [Test]
        public void TheCharismaAmuletExplainsItsVoteWeight()
        {
            var amulet = Make(CharismaRule.ItemId, "Charisma Amulet", EquipmentSlot.Neck, 0, 0);
            try { StringAssert.Contains("weight of your vote", CastleItemText.Describe(amulet, CharismaRule.ItemId).Effects); }
            finally { Object.DestroyImmediate(amulet); }
        }

        [Test]
        public void EverySlotAndStatHasAnEnglishName()
        {
            for (int i = 0; i < EquipmentRules.SlotCount; i++) Assert.AreNotEqual("—", CastleItemText.SlotName((EquipmentSlot)i));
            for (int i = 0; i < 6; i++) Assert.IsFalse(string.IsNullOrEmpty(CastleItemText.StatName((Characteristic)i)));
        }

        [TestCase("ScholarHat", "Reading +2")]
        [TestCase("CursedBelt", "Disadvantage on reading checks")]
        [TestCase("ScribeBelt", "Advantage on reading checks")]
        public void SharedShopEffectsUseEnglishCopy(string itemAsset, string expectedEffect)
        {
            var item = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>($"Assets/Game/Data/Equipment/{itemAsset}.asset");
            Assert.IsNotNull(item);
            StringAssert.Contains(expectedEffect, CastleItemText.Describe(item, item.Id).Effects);
            StringAssert.DoesNotMatch("[\\u0400-\\u04ff]", item.EffectAt(0).Description);
        }

        [Test]
        public void TheProjectFontCoversTheCastleStringsOrTheFallbackIsUsed()
        {
            var project = Resources.Load<Font>("Fonts/DepartureMono-Regular");
            if (project == null) Assert.Inconclusive("The project font asset is not in this checkout.");
            bool covers = CastleUiFont.Covers(project, new System.Collections.Generic.List<string>(CastleText.AllFixedStrings()), out char missing);
            if (!covers) Debug.Log($"[Castle] The project font misses '{missing}' (U+{(int)missing:X4}); the shop menu uses the fallback font. This is the intended behaviour.");
            Assert.IsNotNull(CastleUiFont.Resolve(), "A font is always resolved");
        }
    }
}
