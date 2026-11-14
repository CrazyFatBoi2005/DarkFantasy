using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Immutable tunable numbers of the castle economy, free of UnityEngine so the core is testable.
    /// Every price and reward is a hypothesis until a playtest; they live in <see cref="CastleTuning"/>.
    /// </summary>
    public sealed class CastleRules
    {
        public readonly struct StepRule
        {
            public readonly TutorialStep Step;
            public readonly int Reward;
            /// <summary>Secret rewards are extra; the guaranteed main path never depends on them.</summary>
            public readonly bool Secret;
            /// <summary>Paid after the shop (equip what you bought), so it cannot fund the first purchase.</summary>
            public readonly bool AfterShop;
            public StepRule(TutorialStep step, int reward, bool secret, bool afterShop)
            { Step = step; Reward = reward; Secret = secret; AfterShop = afterShop; }
        }

        public readonly struct Offer
        {
            public readonly ushort ItemId;
            public readonly int Price;
            public Offer(ushort itemId, int price) { ItemId = itemId; Price = price; }
        }

        private readonly StepRule[] steps;
        private readonly Offer[] offers;

        public CastleRules(IEnumerable<StepRule> stepRules, IEnumerable<Offer> shopOffers)
        {
            steps = new List<StepRule>(stepRules ?? throw new ArgumentNullException(nameof(stepRules))).ToArray();
            offers = new List<Offer>(shopOffers ?? throw new ArgumentNullException(nameof(shopOffers))).ToArray();
            var seenSteps = new HashSet<TutorialStep>();
            foreach (var s in steps)
                if (s.Step == TutorialStep.None || s.Reward < 0 || !seenSteps.Add(s.Step))
                    throw new ArgumentException("Step rules need unique non-None steps and non-negative rewards.");
            var seenItems = new HashSet<ushort>();
            foreach (var o in offers)
                if (o.ItemId == 0 || o.Price <= 0 || !seenItems.Add(o.ItemId))
                    throw new ArgumentException("Offers need unique non-zero item ids and positive prices.");
        }

        public IReadOnlyList<StepRule> Steps => steps;
        public IReadOnlyList<Offer> Offers => offers;

        public bool TryStep(TutorialStep step, out StepRule rule)
        {
            foreach (var s in steps) if (s.Step == step) { rule = s; return true; }
            rule = default; return false;
        }
        public int Reward(TutorialStep step) => TryStep(step, out var rule) ? rule.Reward : 0;
        public bool TryOffer(ushort itemId, out Offer offer)
        {
            foreach (var o in offers) if (o.ItemId == itemId) { offer = o; return true; }
            offer = default; return false;
        }

        /// <summary>Currency guaranteed by the main path before the shop (the funds for the first item).</summary>
        public int PreShopMainPathTotal { get { int n = 0; foreach (var s in steps) if (!s.Secret && !s.AfterShop) n += s.Reward; return n; } }
        /// <summary>Everything the main path pays, secrets excluded.</summary>
        public int MainPathTotal { get { int n = 0; foreach (var s in steps) if (!s.Secret) n += s.Reward; return n; } }
        public int SecretTotal { get { int n = 0; foreach (var s in steps) if (s.Secret) n += s.Reward; return n; } }
        /// <summary>Cheapest offer that is not the Charisma amulet: the "starter item" price.</summary>
        public int StarterPrice
        {
            get
            {
                int best = int.MaxValue;
                foreach (var o in offers) if (o.ItemId != CharismaRule.ItemId && o.Price < best) best = o.Price;
                return best == int.MaxValue ? 0 : best;
            }
        }

        /// <summary>
        /// Pre-shop main path currency left when the largest single step cannot be done (for example the
        /// skeleton obstacle is skipped because the player body has no skeleton system). The starter item must
        /// stay affordable in that case, so a missing real system can never strand a player without funds.
        /// </summary>
        public int PreShopMainPathWithoutLargestStep
        {
            get
            {
                int total = 0, largest = 0;
                foreach (var s in steps)
                {
                    if (s.Secret || s.AfterShop) continue;
                    total += s.Reward; if (s.Reward > largest) largest = s.Reward;
                }
                return total - largest;
            }
        }

        /// <summary>Default hypothesis values, also used when no tuning asset is assigned.</summary>
        public static CastleRules Default()
        {
            var stepRules = new[]
            {
                new StepRule(TutorialStep.Jump, 10, false, false),
                new StepRule(TutorialStep.Crouch, 10, false, false),
                new StepRule(TutorialStep.PickupThrow, 15, false, false),
                new StepRule(TutorialStep.Skeleton, 15, false, false),
                new StepRule(TutorialStep.Stealth, 20, false, false),
                new StepRule(TutorialStep.InspectEquip, 15, false, true),
                new StepRule(TutorialStep.Secret, 80, true, false),
            };
            var list = new List<Offer>();
            for (ushort id = 1; id <= 6; id++) list.Add(new Offer(id, 50));
            list.Add(new Offer(CharismaRule.ItemId, 90));
            return new CastleRules(stepRules, list);
        }
    }
}
