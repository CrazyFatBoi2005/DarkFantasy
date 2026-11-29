using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Player-facing Russian strings in one place. Hidden-quest rule: nothing here names a task, a step or a goal.
    /// The only tutorial feedback is the reward amount; the other lines are about the shop, the team wait and the
    /// return vote.
    /// </summary>
    public static class CastleText
    {
        public const string DefaultCurrency = "Necromancer's Favor";

        /// <summary>Reward feedback. It deliberately does not say which action was rewarded.</summary>
        public static string Reward(int amount, string currency) => $"+{amount} · {currency}";

        public static string Purchase(PurchaseStatus status)
        {
            switch (status)
            {
                case PurchaseStatus.Ok: return "Bought.";
                case PurchaseStatus.UnknownOffer: return "There is no such offer.";
                case PurchaseStatus.AlreadyOwned: return "You already have this item.";
                case PurchaseStatus.Insufficient: return "Not enough favor.";
                case PurchaseStatus.GrantFailed: return "The item could not be given. Your favor is refunded.";
                default: return "Buying is not available now.";
            }
        }

        // ------------------------------------------------------------------ shop

        public const string ShopTitle = "NECROMANCER'S ORB";
        public const string ShopMandatory = "Choose one item. I will not let you out without it.";
        /// <summary>After the purchase: how to leave and what comes next. The keys are the real ones (orb menu: Esc; equipment panel: Tab).</summary>
        private static string BackName => DarkFantasy.UI.ControlBindings.Name(DarkFantasy.UI.ControlBindings.Back);
        public static string ShopDone => $"The item is yours. Leave the orb ({BackName}) and equip it ({CastleControls.Name(CastleControls.EquipmentKey)}).";
        public static string ShopHowToLeave => $"Choose: {DarkFantasy.UI.ControlBindings.MenuNavigation} and {DarkFantasy.UI.ControlBindings.Name(DarkFantasy.UI.ControlBindings.MenuConfirm)}, or the mouse. Leave: {BackName} or the button below.";
        public static string ShopLeaveButton => "Leave  ·  " + BackName;
        public const string ShopEmpty = "The orb has nothing to offer yet.";

        public static string ShopBalance(string currency, int balance) => $"{currency}: {balance}";
        public static string PriceLine(int price, string currency) => $"Price: {price} · {currency}";
        public static string SlotLine(string slot) => "Slot: " + slot;
        public static string OwnedMark => "owned";
        public static string NeedMore(int missing) => $"need {missing} more";
        public static string ShortBy(int missing) => $"short by {missing}";
        public static string BuyHint(bool owned, bool affordable, int missing)
        {
            if (owned) return "You already have this item.";
            if (!affordable) return $"You are {missing} short. I give favor for distance covered and for hidden caches.";
            return "Buy: Enter or click";
        }

        // ------------------------------------------------------------------ orb

        public const string OrbPrompt = "Enter the orb: F";
        public const string OrbOccupied = "Another player is in the orb.";

        // ------------------------------------------------------------------ exit gate and waiting

        /// <summary>Why the exit is closed; <paramref name="label"/> turns a client id into a player name.</summary>
        public static string GateReason(IReadOnlyList<ulong> missingPick, bool dialogueMissing, System.Func<ulong, string> label)
        {
            if (missingPick != null && missingPick.Count > 0)
            {
                var names = new List<string>();
                foreach (ulong id in missingPick) names.Add(label(id));
                return "The exit is closed. Still to take an item from the orb: " + string.Join(", ", names) + ".";
            }
            return dialogueMissing ? "The exit is closed. The team must finish the talk." : string.Empty;
        }

        /// <summary>The lobby name of a player, "Player N" when no name is known (the same source the dialogue uses).</summary>
        public static string PlayerLabel(ulong clientId) => DarkFantasy.Dialogue.DialogueNames.Of(clientId);

        // ------------------------------------------------------------------ return vote

        public const string VoteHint = "Propose a return to the castle: Enter";
        public const string VoteTitle = "RETURN TO THE CASTLE";
        public const string VoteAnswer = "Agree: Enter   ·   Against: Backspace";
        public const string VoteVoted = "Your vote is counted. Waiting for the others.";
        public const string VoteRejected = "Someone is against. The sortie goes on.";
        public const string VoteExpired = "The vote ended with no decision. The sortie goes on.";
        public static string VoteProgress(int yes, int total) => $"Agree: {yes} of {total}";
        public static string VoteMark(string label, bool? vote) => label + (vote == null ? " · waiting" : vote.Value ? " · yes" : " · against");
        public const string SortieStatistics = "Team falls: {0} · returns: {1}";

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
