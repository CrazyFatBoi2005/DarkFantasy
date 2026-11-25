using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.Dialogue
{
    [Serializable] public sealed class DialogueCondition
    {
        [SerializeField] private string phase;
        [SerializeField] private string[] flags_none;
        [SerializeField] private string[] flags_all;
        public bool Matches(string currentPhase, ISet<string> flags)
        {
            if (!string.IsNullOrEmpty(phase) && phase != currentPhase) return false;
            foreach (var f in flags_none ?? Array.Empty<string>()) if (flags.Contains(f)) return false;
            foreach (var f in flags_all ?? Array.Empty<string>()) if (!flags.Contains(f)) return false;
            return true;
        }
    }
    [Serializable] public sealed class DialogueEntry
    {
        [SerializeField] private DialogueCondition when;
        [SerializeField] private string node;
        public string Node => node;
        public bool Matches(string phase, ISet<string> flags) => when == null || when.Matches(phase, flags);
    }
    [Serializable] public sealed class DialogueChoice
    {
        [SerializeField] private string id, text, next, effect;
        [SerializeField] private float voice_speed;
        public float VoiceTempo => voice_speed;
        public string Id => id; public string Text => text; public string Next => next;
        /// <summary>Optional scenario effect id. Group runs apply it exactly once when the choice is committed; Solo ignores it.</summary>
        public string Effect => effect;
    }
    [Serializable] public sealed class DialogueNode
    {
        [SerializeField] private string id, speaker, text;
        [SerializeField] private float voice_speed;
        public float VoiceTempo => voice_speed;
        [SerializeField] private string[] on_enter_set_flags, intellect_lines, alternate_texts;
        [SerializeField] private DialogueChoice[] choices;
        public string Id => id; public string Speaker => speaker; public string Text => text;
        public int TextVariantCount => 1 + (alternate_texts?.Length ?? 0);
        public string TextVariant(int index) => index == 0 ? Text : alternate_texts[index - 1];
        internal bool HasValidAlternateTexts => alternate_texts == null ||
            Array.TrueForAll(alternate_texts, line => !string.IsNullOrWhiteSpace(line));
        public bool HasIntellectLines => intellect_lines != null && intellect_lines.Length != 0;
        public string LineForIntellect(int tier) => HasIntellectLines ? intellect_lines[tier] : Text;
        internal bool HasCompleteIntellectLines => !HasIntellectLines ||
            (intellect_lines.Length == 3 && Array.TrueForAll(intellect_lines, line => !string.IsNullOrWhiteSpace(line)));
        public IReadOnlyList<DialogueChoice> Choices => choices ?? Array.Empty<DialogueChoice>();
        public IEnumerable<string> Flags => on_enter_set_flags ?? Array.Empty<string>();
        /// <summary>A node without choices is a closing line: it is spoken and the dialogue ends, nothing is asked.</summary>
        public bool IsTerminal => Choices.Count == 0;
    }
    [Serializable] public sealed class DialogueGraph
    {
        [SerializeField] private DialogueEntry[] entry_rules_first_match;
        [SerializeField] private DialogueNode[] nodes;
        // Optional "mode": "solo" | "group". Missing means Solo, so every existing JSON keeps working.
        [SerializeField] private string mode;
        public DialogueMode Mode => DialogueModes.TryParse(mode, out var parsed) ? parsed : DialogueMode.Solo;
        public static DialogueGraph Parse(string json)
        {
            var graph = JsonUtility.FromJson<DialogueGraph>(json);
            if (graph == null) throw new ArgumentException("Empty dialogue graph");
            graph.Validate(); return graph;
        }
        public DialogueNode Find(string id)
        { foreach (var n in nodes) if (n.Id == id) return n; return null; }
        public DialogueNode Entry(string phase, ISet<string> flags)
        {
            foreach (var e in entry_rules_first_match) if (e.Matches(phase, flags)) return Find(e.Node);
            return null;
        }
        public void Validate()
        {
            if (nodes == null || nodes.Length == 0 || entry_rules_first_match == null || entry_rules_first_match.Length == 0) throw new ArgumentException("Missing nodes or entries");
            if (!DialogueModes.TryParse(mode, out _)) throw new ArgumentException("Unknown dialogue mode: " + mode);
            var ids = new HashSet<string>(); var choices = new HashSet<string>();
            foreach (var n in nodes)
                if (n == null || string.IsNullOrEmpty(n.Id) || n.Id == "END" || !ids.Add(n.Id)) throw new ArgumentException("Invalid/duplicate node");
            foreach (var n in nodes)
            {
                if (!n.HasValidAlternateTexts || (n.TextVariantCount > 1 && Mode != DialogueMode.Solo))
                    throw new ArgumentException("Expected non-empty alternate text on solo node " + n.Id);
                if (!n.HasCompleteIntellectLines || (n.HasIntellectLines && Mode != DialogueMode.Group))
                    throw new ArgumentException("Expected three non-empty intellect lines on group node " + n.Id);
                foreach (var c in n.Choices)
                    if (c == null || string.IsNullOrEmpty(c.Id) || !choices.Add(c.Id) || (c.Next != "END" && !ids.Contains(c.Next))) throw new ArgumentException("Invalid choice in " + n.Id);
            }
            foreach (var e in entry_rules_first_match) if (e == null || !ids.Contains(e.Node)) throw new ArgumentException("Invalid entry");
            foreach (var n in nodes) if (!CanReachEnd(n.Id, new HashSet<string>())) throw new ArgumentException("No exit: " + n.Id);
        }
        private bool CanReachEnd(string id, HashSet<string> visited)
        {
            if (id == "END") return true;
            if (!visited.Add(id)) return false;
            if (Find(id).IsTerminal) return true; // a closing line ends the dialogue by itself
            foreach (var c in Find(id).Choices) if (CanReachEnd(c.Next, visited)) return true;
            return false;
        }
    }
    public sealed class DialogueSession
    {
        private readonly DialogueGraph graph;
        private readonly ISet<string> flags;
        public DialogueNode Current { get; private set; }
        public int Revision { get; private set; }
        public bool Active => Current != null;
        public DialogueSession(DialogueGraph graph, ISet<string> flags) { this.graph = graph; this.flags = flags; }
        public bool Open(string phase) { Close(); Enter(graph.Entry(phase, flags)); return Active; }
        public bool Choose(string choiceId, int expectedRevision)
        {
            if (!Active || Revision != expectedRevision) return false;
            foreach (var c in Current.Choices) if (c.Id == choiceId) { Enter(c.Next == "END" ? null : graph.Find(c.Next)); return true; }
            return false;
        }
        public void Close() { Current = null; Revision++; }
        private void Enter(DialogueNode node)
        { Current = node; Revision++; if (node != null) foreach (var f in node.Flags) flags.Add(f); }
    }
}
