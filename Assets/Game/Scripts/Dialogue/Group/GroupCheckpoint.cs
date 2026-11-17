using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// A committed answer. It is written the moment the last vote arrives (before any wheel animation) and keeps
    /// the weights that were used, so replay after a cancel can never re-roll or re-weigh the result.
    /// </summary>
    public sealed class GroupCheckpoint
    {
        public string PlaythroughId, DialogueId, NodeId, ChoiceId;
        public ulong SpeakerClientId;
        public bool Unanimous;
        public int WinningUnit;
        public ulong[] VoterIds = Array.Empty<ulong>();
        public int[] Weights = Array.Empty<int>();
        public string[] VoterChoiceIds = Array.Empty<string>();
        public bool EffectApplied;
        internal GroupCheckpoint Copy() => (GroupCheckpoint)MemberwiseClone();
    }

    /// <summary>Server-side store keyed by (playthrough, dialogue, node). Lives as long as its owner; not persisted.</summary>
    public sealed class GroupCheckpointStore
    {
        private readonly Dictionary<(string, string, string), GroupCheckpoint> items = new Dictionary<(string, string, string), GroupCheckpoint>();
        public int Count => items.Count;
        internal GroupCheckpoint[] Capture(string playthrough)
        {
            var entries = new List<GroupCheckpoint>();
            foreach (var pair in items)
                if (pair.Key.Item1 == playthrough) entries.Add(pair.Value.Copy());
            return entries.ToArray();
        }
        public bool TryGet(string playthroughId, string dialogueId, string nodeId, out GroupCheckpoint checkpoint)
            => items.TryGetValue((playthroughId ?? "", dialogueId ?? "", nodeId ?? ""), out checkpoint);
        /// <summary>First commit wins: a second writer can never replace an answer that was already shown.</summary>
        public bool TryCommit(GroupCheckpoint checkpoint)
        {
            var key = (checkpoint.PlaythroughId ?? "", checkpoint.DialogueId ?? "", checkpoint.NodeId ?? "");
            if (items.ContainsKey(key)) return false;
            items[key] = checkpoint; return true;
        }
        /// <summary>Forgets one committed node (a stored answer that no longer exists in the graph).</summary>
        public bool Remove(string playthroughId, string dialogueId, string nodeId)
            => items.Remove((playthroughId ?? "", dialogueId ?? "", nodeId ?? ""));
        /// <summary>
        /// Forgets every committed node of one dialogue. Called when the dialogue ended normally: a finished
        /// passage must not make the next, fresh passage answer by itself.
        /// </summary>
        public int RemoveDialogue(string playthroughId, string dialogueId)
        {
            var doomed = new List<(string, string, string)>();
            foreach (var key in items.Keys) if (key.Item1 == (playthroughId ?? "") && key.Item2 == (dialogueId ?? "")) doomed.Add(key);
            foreach (var key in doomed) items.Remove(key);
            return doomed.Count;
        }
        /// <summary>Explicit story reset of one playthrough.</summary>
        public void Clear(string playthroughId)
        {
            var doomed = new List<(string, string, string)>();
            foreach (var key in items.Keys) if (key.Item1 == (playthroughId ?? "")) doomed.Add(key);
            foreach (var key in doomed) items.Remove(key);
        }
        public void ClearAll() => items.Clear();
    }
}
