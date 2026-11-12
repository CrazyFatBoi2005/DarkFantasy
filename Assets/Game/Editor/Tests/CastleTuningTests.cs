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
                var rules = tuning.Rules;
                var expected = CastleRules.Default();
                Assert.AreEqual(expected.Offers.Count, rules.Offers.Count);
                Assert.AreEqual(expected.StarterPrice, rules.StarterPrice);
                Assert.AreEqual(expected.PreShopMainPathTotal, rules.PreShopMainPathTotal);
                Assert.AreEqual(expected.SecretTotal, rules.SecretTotal);
                Assert.IsTrue(rules.TryOffer(CharismaRule.ItemId, out var charisma));
                Assert.Greater(charisma.Price, rules.MainPathTotal, "Charisma needs secret currency");
                for (ushort id = 1; id <= 6; id++) Assert.IsTrue(rules.TryOffer(id, out var offer) && offer.Price == rules.StarterPrice);
                Assert.AreEqual("Наставление Некроманта", tuning.CurrencyName);
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void MissingTuningFallsBackToDefaults()
        {
            Assert.IsNotNull(CastleTuning.RulesOrDefault(null));
        }
    }
}
