using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>One serialized table for every castle price, reward and timing (hypotheses, not balance).</summary>
    [CreateAssetMenu(menuName = "Dark Fantasy/Castle/Tuning", fileName = "CastleTuning")]
    public sealed class CastleTuning : ScriptableObject
    {
        /// <summary>Bump when the step list changes meaning. An asset with an older version falls back to the defaults.</summary>
        public const int CurrentLayoutVersion = 2;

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

        // 0 = an asset saved before the field existed (old step numbering): treated as stale and replaced by the defaults.
        [SerializeField, HideInInspector] private int layoutVersion;
        [SerializeField, Tooltip("Working name, not final.")] private string currencyName;
        [SerializeField] private StepEntry[] steps =
        {
            new StepEntry { step = TutorialStep.Jump, reward = 10 },
            new StepEntry { step = TutorialStep.Crouch, reward = 10 },
            new StepEntry { step = TutorialStep.PickupThrow, reward = 15 },
            new StepEntry { step = TutorialStep.Skeleton, reward = 15 },
            new StepEntry { step = TutorialStep.Stealth, reward = 20 },
            new StepEntry { step = TutorialStep.InspectEquip, reward = 15, afterShop = true },
            new StepEntry { step = TutorialStep.Secret, reward = 80, secret = true },
        };
        [SerializeField] private OfferEntry[] offers =
        {
            new OfferEntry { itemId = 1, price = 50 }, new OfferEntry { itemId = 2, price = 50 },
            new OfferEntry { itemId = 3, price = 50 }, new OfferEntry { itemId = 4, price = 50 },
            new OfferEntry { itemId = 5, price = 50 }, new OfferEntry { itemId = 6, price = 50 },
            new OfferEntry { itemId = CharismaRule.ItemId, price = 90 },
        };
        [SerializeField, Min(.2f), Tooltip("Seconds the skeleton takes to be pulled into the orb.")] private float pullSeconds = .8f;
        [SerializeField, Min(.5f), Tooltip("Seconds every connected player must be dead before the team counts as wiped.")] private float wipeGraceSeconds = 1.5f;
        [SerializeField, Min(1f), Tooltip("If the level has its own checkpoints but never restores the world after a wipe, the castle falls back to the hub after this many seconds.")]
        private float levelRestoreGraceSeconds = 8f;

        private CastleRules cached;
        public string CurrencyName => string.IsNullOrWhiteSpace(currencyName) || currencyName == "Necromancer's Favor" ? CastleText.DefaultCurrency : currencyName;
        public float PullSeconds => pullSeconds;
        public float WipeGraceSeconds => wipeGraceSeconds;
        public float LevelRestoreGraceSeconds => levelRestoreGraceSeconds;
        public bool IsCurrentLayout => layoutVersion == CurrentLayoutVersion;
        public CastleRules Rules => cached ?? (cached = Build());
        private void OnEnable() => cached = null;
        private void OnValidate() => cached = null;
        // Called by the editor for a fresh asset (CreateAssetMenu), which gets the current numbering.
        private void Reset() { layoutVersion = CurrentLayoutVersion; cached = null; }

        /// <summary>Editor: bring an old asset to the current defaults (step list and prices), keeping the currency name.</summary>
        public void UpgradeToCurrentLayout()
        {
            var fresh = CreateInstance<CastleTuning>();
            try { steps = fresh.steps; offers = fresh.offers; pullSeconds = fresh.pullSeconds; wipeGraceSeconds = fresh.wipeGraceSeconds; levelRestoreGraceSeconds = fresh.levelRestoreGraceSeconds; }
            finally { DestroyImmediate(fresh); }
            layoutVersion = CurrentLayoutVersion; cached = null;
        }

        private CastleRules Build()
        {
            // An asset saved before the step list changed would map old numbers onto new steps: use the defaults instead.
            if (layoutVersion != CurrentLayoutVersion) return CastleRules.Default();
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
