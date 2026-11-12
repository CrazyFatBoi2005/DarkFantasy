using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>One serialized table for every castle price and reward (hypotheses, not balance).</summary>
    [CreateAssetMenu(menuName = "Dark Fantasy/Castle/Tuning", fileName = "CastleTuning")]
    public sealed class CastleTuning : ScriptableObject
    {
        [Serializable] public struct StepEntry
        {
            public TutorialStep step;
            [Min(0)] public int reward;
            [Tooltip("Extra currency from a secret; never required by the main path.")] public bool secret;
            [Tooltip("Paid after the shop, so it cannot fund the first purchase.")] public bool afterShop;
        }
        [Serializable] public struct OfferEntry
        {
            [Tooltip("Stable id from the equipment catalog.")] public ushort itemId;
            [Min(1)] public int price;
        }

        [SerializeField, Tooltip("Working name, not final.")] private string currencyName = "Наставление Некроманта";
        [SerializeField] private StepEntry[] steps =
        {
            new StepEntry { step = TutorialStep.MoveJumpCrouch, reward = 20 },
            new StepEntry { step = TutorialStep.PickupThrow, reward = 20 },
            new StepEntry { step = TutorialStep.StealthPass, reward = 20 },
            new StepEntry { step = TutorialStep.InspectEquip, reward = 20, afterShop = true },
            new StepEntry { step = TutorialStep.Secret, reward = 80, secret = true },
        };
        [SerializeField] private OfferEntry[] offers =
        {
            new OfferEntry { itemId = 1, price = 50 }, new OfferEntry { itemId = 2, price = 50 },
            new OfferEntry { itemId = 3, price = 50 }, new OfferEntry { itemId = 4, price = 50 },
            new OfferEntry { itemId = 5, price = 50 }, new OfferEntry { itemId = 6, price = 50 },
            new OfferEntry { itemId = CharismaRule.ItemId, price = 90 },
        };
        [SerializeField, Min(.2f), Tooltip("Seconds the skeleton takes to be pulled into the orb.")] private float pullSeconds = .6f;

        private CastleRules cached;
        public string CurrencyName => string.IsNullOrWhiteSpace(currencyName) ? "Наставление Некроманта" : currencyName;
        public float PullSeconds => pullSeconds;
        public CastleRules Rules => cached ?? (cached = Build());
        private void OnEnable() => cached = null;
        private void OnValidate() => cached = null;

        private CastleRules Build()
        {
            var stepRules = new List<CastleRules.StepRule>();
            foreach (var s in steps) stepRules.Add(new CastleRules.StepRule(s.step, s.reward, s.secret, s.afterShop));
            var shopOffers = new List<CastleRules.Offer>();
            foreach (var o in offers) shopOffers.Add(new CastleRules.Offer(o.itemId, o.price));
            return new CastleRules(stepRules, shopOffers);
        }

        /// <summary>Safe accessor: falls back to defaults when the asset is missing or invalid.</summary>
        public static CastleRules RulesOrDefault(CastleTuning tuning)
        {
            if (tuning == null) return CastleRules.Default();
            try { return tuning.Rules; }
            catch (ArgumentException e) { Debug.LogError("[Castle] Invalid CastleTuning, using defaults: " + e.Message); return CastleRules.Default(); }
        }
    }
}
