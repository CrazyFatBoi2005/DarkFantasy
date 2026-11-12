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
    }

    /// <summary>Server-side store keyed by (playthrough, dialogue, node). Lives as long as its owner; not persisted.</summary>
    public sealed class GroupCheckpointStore
    {
        private readonly Dictionary<(string, string, string), GroupCheckpoint> items = new Dictionary<(string, string, string), GroupCheckpoint>();
        public int Count => items.Count;
        public bool TryGet(string playthroughId, string dialogueId, string nodeId, out GroupCheckpoint checkpoint)
            => items.TryGetValue((playthroughId ?? "", dialogueId ?? "", nodeId ?? ""), out checkpoint);
        /// <summary>First commit wins: a second writer can never replace an answer that was already shown.</summary>
        public bool TryCommit(GroupCheckpoint checkpoint)
        {
            var key = (checkpoint.PlaythroughId ?? "", checkpoint.DialogueId ?? "", checkpoint.NodeId ?? "");
            if (items.ContainsKey(key)) return false;
            items[key] = checkpoint; return true;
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
