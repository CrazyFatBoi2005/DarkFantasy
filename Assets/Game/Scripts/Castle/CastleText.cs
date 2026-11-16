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
        public const string DefaultCurrency = "Наставление Некроманта";

        /// <summary>Reward feedback. It deliberately does not say which action was rewarded.</summary>
        public static string Reward(int amount, string currency) => $"+{amount} · {currency}";

        public static string Purchase(PurchaseStatus status)
        {
            switch (status)
            {
                case PurchaseStatus.Ok: return "Куплено.";
                case PurchaseStatus.UnknownOffer: return "Такого предложения нет.";
                case PurchaseStatus.AlreadyOwned: return "Этот предмет у тебя уже есть.";
                case PurchaseStatus.Insufficient: return "Не хватает валюты.";
                case PurchaseStatus.GrantFailed: return "Не удалось выдать предмет, валюта возвращена.";
                default: return "Покупка сейчас недоступна.";
            }
        }

        // ------------------------------------------------------------------ shop

        public const string ShopTitle = "ШАР НЕКРОМАНТА";
        public const string ShopMandatory = "Возьми одну вещь. Без неё не выпущу.";
        /// <summary>After the purchase: how to leave and what comes next. The keys are the real ones (orb menu: Esc; equipment panel: Tab).</summary>
        public static string ShopDone => $"Вещь твоя. Выйди (Esc) и надень её: {CastleControls.Name(CastleControls.EquipmentKey)}.";
        public const string ShopHowToLeave = "Выход из шара: Esc или кнопка внизу. Выбор: стрелки вверх/вниз и Enter, либо мышь.";
        public const string ShopLeaveButton = "Выйти из шара  [Esc]";
        public const string ShopEmpty = "В шаре пока нечего предложить.";

        public static string ShopBalance(string currency, int balance) => $"{currency}: {balance}";
        public static string PriceLine(int price, string currency) => $"Цена: {price} · {currency}";
        public static string SlotLine(string slot) => "Слот: " + slot;
        public static string OwnedMark => "уже есть";
        public static string NeedMore(int missing) => $"нужно ещё {missing}";
        public static string ShortBy(int missing) => $"не хватает {missing}";
        public static string BuyHint(bool owned, bool affordable, int missing)
        {
            if (owned) return "У тебя уже есть этот предмет.";
            if (!affordable) return $"Не хватает {missing}. Валюту дают за дела на тропе и найденные тайники.";
            return "Enter или клик — купить.";
        }

        // ------------------------------------------------------------------ orb

        public const string OrbPrompt = "F — войти в шар некроманта";
        public const string OrbOccupied = "Шар занят другим игроком.";

        // ------------------------------------------------------------------ exit gate and waiting

        /// <summary>Why the exit is closed; <paramref name="label"/> turns a client id into a player name.</summary>
        public static string GateReason(IReadOnlyList<ulong> missingPick, bool dialogueMissing, System.Func<ulong, string> label)
        {
            if (missingPick != null && missingPick.Count > 0)
            {
                var names = new List<string>();
                foreach (ulong id in missingPick) names.Add(label(id));
                return "Выход закрыт: предмет в шаре ещё должен получить " + string.Join(", ", names) + ".";
            }
            return dialogueMissing ? "Выход закрыт: команда должна завершить разговор." : string.Empty;
        }

        /// <summary>The lobby name of a player, "Игрок N" when no name is known (the same source the dialogue uses).</summary>
        public static string PlayerLabel(ulong clientId) => DarkFantasy.Dialogue.DialogueNames.Of(clientId);

        // ------------------------------------------------------------------ return vote

        public const string VoteHint = "Enter — предложить команде вернуться в замок";
        public const string VoteTitle = "ВОЗВРАТ В ЗАМОК";
        public const string VoteAnswer = "Enter — согласен · Backspace — против";
        public const string VoteVoted = "Твой голос принят. Ждём остальных.";
        public const string VoteRejected = "Кто-то против. Вылазка продолжается.";
        public const string VoteExpired = "Голосование закончилось без решения. Вылазка продолжается.";
        public static string VoteProgress(int yes, int total) => $"Согласны: {yes} из {total}";
        public static string VoteMark(string label, bool? vote) => label + (vote == null ? " · ждём" : vote.Value ? " · да" : " · против");
        public const string SortieStatistics = "Падения команды: {0} · возвращения: {1}";

        /// <summary>Every fixed player-facing line, for the hidden-quest test (no task, quest or goal wording).</summary>
        public static IEnumerable<string> AllFixedStrings()
        {
            yield return DefaultCurrency; yield return Reward(1, DefaultCurrency);
            foreach (PurchaseStatus s in System.Enum.GetValues(typeof(PurchaseStatus))) yield return Purchase(s);
            yield return ShopTitle; yield return ShopMandatory; yield return ShopDone; yield return ShopHowToLeave;
            yield return ShopLeaveButton; yield return ShopEmpty; yield return ShopBalance(DefaultCurrency, 1);
            yield return PriceLine(1, DefaultCurrency); yield return SlotLine("Голова"); yield return OwnedMark; yield return ShortBy(1);
            yield return BuyHint(true, true, 0); yield return BuyHint(false, false, 1); yield return BuyHint(false, true, 0);
            yield return OrbPrompt; yield return OrbOccupied;
            yield return GateReason(new ulong[] { 1 }, false, PlayerLabel); yield return GateReason(null, true, PlayerLabel);
            yield return VoteHint; yield return VoteTitle; yield return VoteAnswer; yield return VoteVoted;
            yield return VoteRejected; yield return VoteExpired; yield return VoteProgress(1, 2);
            yield return VoteMark("Игрок 1", null); yield return string.Format(SortieStatistics, 1, 1);
        }
    }
}
