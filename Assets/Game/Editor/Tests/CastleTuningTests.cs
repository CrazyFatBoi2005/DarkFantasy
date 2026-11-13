using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class CastleTuningTests
    {
        [Test]
        public void SerializedDefaultsMatchTheCodeDefaults()
        {
            var tuning = ScriptableObject.CreateInstance<CastleTuning>();
            try
            {
                tuning.UpgradeToCurrentLayout();
                var rules = tuning.Rules;
                var expected = CastleRules.Default();
                Assert.AreEqual(expected.Offers.Count, rules.Offers.Count);
                Assert.AreEqual(expected.Steps.Count, rules.Steps.Count);
                Assert.AreEqual(expected.StarterPrice, rules.StarterPrice);
                Assert.AreEqual(expected.PreShopMainPathTotal, rules.PreShopMainPathTotal);
                Assert.AreEqual(expected.SecretTotal, rules.SecretTotal);
                Assert.IsTrue(rules.TryOffer(CharismaRule.ItemId, out var charisma));
                Assert.Greater(charisma.Price, rules.MainPathTotal, "Charisma needs secret currency");
                for (ushort id = 1; id <= 6; id++) Assert.IsTrue(rules.TryOffer(id, out var offer) && offer.Price == rules.StarterPrice);
                Assert.AreEqual(CastleText.DefaultCurrency, tuning.CurrencyName);
                Assert.Greater(tuning.WipeGraceSeconds, 0f);
                Assert.Greater(tuning.LevelRestoreGraceSeconds, tuning.WipeGraceSeconds);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void AnAssetWithTheOldStepNumberingFallsBackToTheDefaults()
        {
            var tuning = ScriptableObject.CreateInstance<CastleTuning>();
            try
            {
                // CreateInstance runs Reset(), which stamps the current layout; an asset saved before the field existed has version 0.
                var so = new UnityEditor.SerializedObject(tuning);
                so.FindProperty("layoutVersion").intValue = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(tuning.IsCurrentLayout);
                var rules = tuning.Rules;
                Assert.IsTrue(rules.TryStep(TutorialStep.Skeleton, out _), "Old numbering would map step 4 to a different quest");
                Assert.AreEqual(CastleRules.Default().PreShopMainPathTotal, rules.PreShopMainPathTotal);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void MissingTuningFallsBackToDefaults()
        {
            Assert.IsNotNull(CastleTuning.RulesOrDefault(null));
        }

        [Test]
        public void TheSavedTuningAssetIsOnTheCurrentLayout()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<CastleTuning>("Assets/Game/Data/Castle/CastleTuning.asset");
            if (asset == null) Assert.Inconclusive("The tuning asset has not been created yet (run the builder).");
            Assert.IsTrue(asset.IsCurrentLayout, "Run Dark Fantasy > Castle > Build Tutorial Lab Scene or the hub install to upgrade it.");
            Assert.GreaterOrEqual(asset.Rules.PreShopMainPathWithoutLargestStep, asset.Rules.StarterPrice);
        }
    }
}
