using System;

namespace DarkFantasy.Dialogue
{
    /// <summary>R1: every dialogue is explicitly Solo or Group. Existing content defaults to Solo.</summary>
    public enum DialogueMode : byte { Solo = 0, Group = 1 }

    public static class DialogueModes
    {
        /// <summary>Null/empty parses as Solo (backward compatible); unknown names are rejected.</summary>
        public static bool TryParse(string value, out DialogueMode mode)
        {
            mode = DialogueMode.Solo;
            if (string.IsNullOrWhiteSpace(value)) return true;
            if (string.Equals(value.Trim(), "solo", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(value.Trim(), "group", StringComparison.OrdinalIgnoreCase)) { mode = DialogueMode.Group; return true; }
            return false;
        }
    }

    /// <summary>Player-facing strings in one place (Russian); the core never builds UI text anywhere else.</summary>
    public static class DialogueTexts
    {
        public const string NeedTeam = "Для этого разговора нужна команда";
        public const string SourceBusy = "Этот разговор уже идёт";
        public const string NoDialogue = "Разговор сейчас недоступен";
        public const string TooFar = "Подойдите ближе к собеседнику";
        public const string NotInTeam = "Вы не входите в состав команды";
        public const string Cancelled = "Разговор прерван";
        public const string RosterChanged = "Разговор прерван: состав команды изменился";
        public const string ParticipantLost = "Разговор прерван: участник недоступен";
        public const string SourceLost = "Разговор прерван: собеседник исчез";
        public const string CharismaHint = "Харизма: вес вашего голоса 2 вместо 1";
        public const string FocusInterrupted = "Разговор прерван другим событием";
        public const string TimedOut = "Разговор прерван: вышло время события";
        public static string DiedMidTalk(string name) => "Разговор прерван: " + name + " выбыл(а) из игры";
        public static string CancelledBy(string name) => "Разговор прерван: " + name + " прервал(а) его для всех";
        public static string Dead(string name) => name + " выбыл(а) из игры — пока он не вернётся, разговор не начать";
        public static string TeamIncomplete(int near, int total) => "Соберите всю команду: " + near + "/" + total + " рядом";
        public static string Missing(string names) => "Не хватает: " + names;
        public static string Busy(string name) => name + " уже занят(а) другим разговором";
        public static string Unavailable(string name) => name + " не может участвовать в разговоре";
        public static string Voted(int count, int total) => "Проголосовали " + count + "/" + total;
        public static string Chosen(string text) => "Выбран ответ: " + text;
        /// <summary>Wheel sector label: answer number, short owner name, weight and the Charisma word when the weight is above 1.</summary>
        public static string SectorLabel(int choiceIndex, string owner, int weight)
        {
            string shortName = owner != null && owner.Length > 12 ? owner.Substring(0, 11) + "…" : owner ?? "";
            return "№" + (choiceIndex + 1) + "\n" + shortName + "\nВес " + weight + (weight > 1 ? "\nХаризма" : "");
        }
    }
}
