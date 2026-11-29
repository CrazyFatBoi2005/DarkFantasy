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
        public const string NeedTeam = "This conversation requires a party";
        public const string SourceBusy = "This conversation is already in progress";
        public const string NoDialogue = "This conversation is unavailable";
        public const string TooFar = "Move closer to the speaker";
        public const string NotInTeam = "You are not in this party";
        public const string Cancelled = "Conversation cancelled";
        public const string RosterChanged = "Conversation cancelled: party changed";
        public const string ParticipantLost = "Conversation cancelled: participant unavailable";
        public const string SourceLost = "Conversation cancelled: speaker disappeared";
        public const string CharismaHint = "Charisma: your vote counts twice";
        public const string FocusInterrupted = "Conversation interrupted by another event";
        public const string TimedOut = "Conversation cancelled: event timed out";
        public static string DiedMidTalk(string name) => "Conversation cancelled: " + name + " left play";
        public static string CancelledBy(string name) => "Conversation cancelled: " + name + " cancelled it for everyone";
        public static string Dead(string name) => name + " left play — wait for them to return before starting";
        public static string TeamIncomplete(int near, int total) => "Gather the whole party: " + near + "/" + total + " nearby";
        public static string Missing(string names) => "Waiting for: " + names;
        public static string Busy(string name) => name + " is already in another conversation";
        public static string Unavailable(string name) => name + " cannot join this conversation";
        public static string Voted(int count, int total) => "Votes: " + count + "/" + total;
        public static string Chosen(string text) => "Chosen answer: " + text;
        /// <summary>Two lines only; clipping respects surrogate pairs and combining marks.</summary>
        public static string CompactSectorLabel(int choiceIndex, string owner, int weight)
        {
            owner = owner ?? string.Empty;
            var elements = System.Globalization.StringInfo.ParseCombiningCharacters(owner);
            if (elements.Length > 10) owner = owner.Substring(0, elements[9]) + "…";
            return "№" + (choiceIndex + 1) + "\n" + owner + " ×" + weight;
        }
        /// <summary>Wheel sector label: answer number, short owner name (with "×2" for a Charisma holder) and the number of votes.</summary>
        public static string SectorLabel(int choiceIndex, string owner, int weight)
        {
            string shortName = owner != null && owner.Length > 12 ? owner.Substring(0, 11) + "…" : owner ?? "";
            return "№" + (choiceIndex + 1) + "\n" + shortName + (weight > 1 ? " ×" + weight : "") + "\nvotes: " + weight;
        }
    }
}
