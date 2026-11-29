using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Castle UI text and its formatting arguments. Hidden-quest rule: nothing here names a task, a step or a goal.
    /// The only tutorial feedback is the reward amount; the other lines are about the shop, the team wait and the
    /// return vote.
    /// </summary>
    public static class CastleText
    {
        public static string DefaultCurrency => CastleLocale.Text("hud.currency");

        /// <summary>Reward feedback. It deliberately does not say which action was rewarded.</summary>
        public static string Reward(int amount, string currency) => CastleLocale.Format("hud.reward", amount, currency);

        public static string Purchase(PurchaseStatus status)
        {
            switch (status)
            {
                case PurchaseStatus.Ok: return CastleLocale.Text("purchase.ok");
                case PurchaseStatus.UnknownOffer: return CastleLocale.Text("purchase.unknown");
                case PurchaseStatus.AlreadyOwned: return CastleLocale.Text("purchase.owned");
                case PurchaseStatus.Insufficient: return CastleLocale.Text("purchase.insufficient");
                case PurchaseStatus.GrantFailed: return CastleLocale.Text("purchase.refunded");
                default: return CastleLocale.Text("purchase.unavailable");
            }
        }

        // ------------------------------------------------------------------ shop

        public static string ShopTitle => CastleLocale.Text("shop.legacy.title");
        public static string ShopMandatory => CastleLocale.Text("shop.mandatory");
        /// <summary>After the purchase: how to leave and what comes next. The keys are the real ones (orb menu: Esc; equipment panel: Tab).</summary>
        private static string BackName => DarkFantasy.UI.ControlBindings.Name(DarkFantasy.UI.ControlBindings.Back);
        public static string ShopDone => CastleLocale.Format("shop.done", BackName, CastleControls.Name(CastleControls.EquipmentKey));
        public static string ShopHowToLeave => CastleLocale.Format("shop.navigation", DarkFantasy.UI.ControlBindings.MenuNavigation, DarkFantasy.UI.ControlBindings.Name(DarkFantasy.UI.ControlBindings.MenuConfirm), BackName);
        public static string ShopLeaveButton => CastleLocale.Format("shop.leave.old", BackName);
        public static string ShopEmpty => CastleLocale.Text("shop.empty");

        public static string ShopBalance(string currency, int balance) => CastleLocale.Format("shop.balance", currency, balance);
        public static string PriceLine(int price, string currency) => CastleLocale.Format("shop.price", price, currency);
        public static string SlotLine(string slot) => CastleLocale.Format("shop.slot", slot);
        public static string OwnedMark => CastleLocale.Text("shop.owned.mark");
        public static string NeedMore(int missing) => CastleLocale.Format("shop.need", missing);
        public static string ShortBy(int missing) => CastleLocale.Format("shop.short", missing);
        public static string BuyHint(bool owned, bool affordable, int missing)
        {
            if (owned) return CastleLocale.Text("shop.buy.owned");
            if (!affordable) return CastleLocale.Format("shop.buy.short", missing);
            return CastleLocale.Text("shop.buy.hint");
        }

        // ------------------------------------------------------------------ orb

        public static string OrbPrompt => CastleLocale.Text("orb.prompt");
        public static string OrbOccupied => CastleLocale.Text("orb.occupied");

        // ------------------------------------------------------------------ exit gate and waiting

        /// <summary>Why the exit is closed; <paramref name="label"/> turns a client id into a player name.</summary>
        public static string GateReason(IReadOnlyList<ulong> missingPick, bool dialogueMissing, System.Func<ulong, string> label)
        {
            if (missingPick != null && missingPick.Count > 0)
            {
                var names = new List<string>();
                foreach (ulong id in missingPick) names.Add(label(id));
                return CastleLocale.Format("gate.missing.items", string.Join(", ", names));
            }
            return dialogueMissing ? CastleLocale.Text("gate.missing.dialogue") : string.Empty;
        }

        /// <summary>The lobby name of a player, "Player N" when no name is known (the same source the dialogue uses).</summary>
        public static string PlayerLabel(ulong clientId) => DarkFantasy.Dialogue.DialogueNames.Of(clientId);

        // ------------------------------------------------------------------ return vote

        public static string VoteHint => CastleLocale.Text("vote.hint");
        public static string VoteTitle => CastleLocale.Text("vote.title");
        public static string VoteAnswer => CastleLocale.Text("vote.answer");
        public static string VoteVoted => CastleLocale.Text("vote.voted");
        public static string VoteRejected => CastleLocale.Text("vote.rejected");
        public static string VoteExpired => CastleLocale.Text("vote.expired");
        public static string VoteProgress(int yes, int total) => CastleLocale.Format("vote.progress", yes, total);
        public static string VoteMark(string label, bool? vote) => CastleLocale.Format(vote == null ? "vote.waiting" : vote.Value ? "vote.yes" : "vote.against", label);
        public static string SortieStatistics => CastleLocale.Text("vote.statistics");

        /// <summary>Every fixed player-facing line, for the hidden-quest test (no task, quest or goal wording).</summary>
        public static IEnumerable<string> AllFixedStrings()
        {
            yield return DefaultCurrency; yield return Reward(1, DefaultCurrency);
            foreach (PurchaseStatus s in System.Enum.GetValues(typeof(PurchaseStatus))) yield return Purchase(s);
            yield return ShopTitle; yield return ShopMandatory; yield return ShopDone; yield return ShopHowToLeave;
            yield return ShopLeaveButton; yield return ShopEmpty; yield return ShopBalance(DefaultCurrency, 1);
            yield return PriceLine(1, DefaultCurrency); yield return SlotLine("Head"); yield return OwnedMark; yield return ShortBy(1);
            yield return BuyHint(true, true, 0); yield return BuyHint(false, false, 1); yield return BuyHint(false, true, 0);
            yield return OrbPrompt; yield return OrbOccupied;
            yield return GateReason(new ulong[] { 1 }, false, PlayerLabel); yield return GateReason(null, true, PlayerLabel);
            yield return VoteHint; yield return VoteTitle; yield return VoteAnswer; yield return VoteVoted;
            yield return VoteRejected; yield return VoteExpired; yield return VoteProgress(1, 2);
            yield return VoteMark("Player 1", null); yield return string.Format(SortieStatistics, 1, 1);
        }
    }
}
