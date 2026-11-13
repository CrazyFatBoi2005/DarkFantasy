using System;
using System.Collections.Generic;

namespace DarkFantasy.Dialogue
{
    /// <summary>What the authority knows about one team member at the moment of the start request.</summary>
    public struct PlayerPresence
    {
        public ulong ClientId;
        public string Name;
        public bool HasBody;
        public bool Alive;
        /// <summary>Distance from the dialogue center to the player root.</summary>
        public float Distance;
    }

    public enum StartRefusal : byte { None, NeedTeam, TeamIncomplete, ParticipantBusy, SourceBusy, ParticipantUnavailable, InitiatorNotInTeam, TooFar }

    public readonly struct StartDecision
    {
        public readonly bool Allowed;
        public readonly bool AsSolo;
        public readonly StartRefusal Refusal;
        public readonly string Message;
        public readonly IReadOnlyList<ulong> Missing;
        public readonly int Near, Total;
        public StartDecision(bool allowed, bool asSolo, StartRefusal refusal, string message, IReadOnlyList<ulong> missing, int near, int total)
        { Allowed = allowed; AsSolo = asSolo; Refusal = refusal; Message = message; Missing = missing; Near = near; Total = total; }
        public static StartDecision Refuse(StartRefusal refusal, string message, IReadOnlyList<ulong> missing = null, int near = 0, int total = 0)
            => new StartDecision(false, false, refusal, message, missing ?? Array.Empty<ulong>(), near, total);
    }

    /// <summary>Pure start rules (spec 5). The caller gathers positions; this decides, so tests need no scene.</summary>
    public static class GroupStartCheck
    {
        public static StartDecision Evaluate(DialogueMode mode, bool allowSoloFallback, ulong initiator, IReadOnlyList<PlayerPresence> roster,
            float radius, Func<ulong, bool> isPlayerBusy, bool sourceBusy)
        {
            if (sourceBusy) return StartDecision.Refuse(StartRefusal.SourceBusy, DialogueTexts.SourceBusy);
            int initiatorIndex = IndexOf(roster, initiator);
            if (initiatorIndex < 0) return StartDecision.Refuse(StartRefusal.InitiatorNotInTeam, DialogueTexts.NotInTeam);

            bool asSolo = mode == DialogueMode.Solo;
            if (mode == DialogueMode.Group && roster.Count < 2)
            {
                // A Group dialogue never runs for one player unless the source explicitly allows the tutorial fallback.
                if (!allowSoloFallback) return StartDecision.Refuse(StartRefusal.NeedTeam, DialogueTexts.NeedTeam, null, 1, 1);
                asSolo = true;
            }

            if (asSolo)
            {
                var me = roster[initiatorIndex];
                if (isPlayerBusy != null && isPlayerBusy(initiator)) return StartDecision.Refuse(StartRefusal.ParticipantBusy, DialogueTexts.Busy(me.Name));
                if (me.HasBody && !me.Alive) return StartDecision.Refuse(StartRefusal.ParticipantUnavailable, DialogueTexts.Dead(me.Name));
                if (!me.HasBody) return StartDecision.Refuse(StartRefusal.ParticipantUnavailable, DialogueTexts.Unavailable(me.Name));
                if (!InRange(me, radius)) return StartDecision.Refuse(StartRefusal.TooFar, DialogueTexts.TooFar, new[] { initiator }, 0, 1);
                return new StartDecision(true, true, StartRefusal.None, null, Array.Empty<ulong>(), 1, 1);
            }

            // Unavailable or busy members block the start for everyone; nobody is silently dropped from the roster.
            for (int i = 0; i < roster.Count; i++)
                if (isPlayerBusy != null && isPlayerBusy(roster[i].ClientId))
                    return StartDecision.Refuse(StartRefusal.ParticipantBusy, DialogueTexts.Busy(roster[i].Name));
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].HasBody && !roster[i].Alive)
                    return StartDecision.Refuse(StartRefusal.ParticipantUnavailable, DialogueTexts.Dead(roster[i].Name));

            var missing = new List<ulong>(); var names = new List<string>();
            for (int i = 0; i < roster.Count; i++)
                if (!roster[i].HasBody || !InRange(roster[i], radius)) { missing.Add(roster[i].ClientId); names.Add(roster[i].Name); }
            int near = roster.Count - missing.Count;
            if (missing.Count > 0)
                return StartDecision.Refuse(StartRefusal.TeamIncomplete,
                    DialogueTexts.TeamIncomplete(near, roster.Count) + "\n" + DialogueTexts.Missing(string.Join(", ", names)), missing, near, roster.Count);
            return new StartDecision(true, false, StartRefusal.None, null, Array.Empty<ulong>(), near, roster.Count);
        }

        /// <summary>Tolerance of the radius check in metres: float noise from transforms must not decide between "on the boundary" and "just outside".</summary>
        public const float RadiusTolerance = .001f;

        /// <summary>The boundary belongs to the radius: distance equal to the radius (within <see cref="RadiusTolerance"/>) still counts as near.</summary>
        public static bool InRange(PlayerPresence presence, float radius)
            => !float.IsNaN(presence.Distance) && presence.Distance <= radius + RadiusTolerance;

        private static int IndexOf(IReadOnlyList<PlayerPresence> roster, ulong id)
        { for (int i = 0; i < roster.Count; i++) if (roster[i].ClientId == id) return i; return -1; }
    }

    /// <summary>
    /// Server-side bookkeeping: one session per source, one session per player. TryReserve is all-or-nothing, so
    /// two simultaneous start requests produce exactly one session.
    /// </summary>
    public sealed class DialogueSessionRegistry
    {
        private int next = 1;
        private readonly Dictionary<string, int> bySource = new Dictionary<string, int>();
        private readonly Dictionary<ulong, int> byPlayer = new Dictionary<ulong, int>();
        private readonly Dictionary<int, (string source, ulong[] players)> sessions = new Dictionary<int, (string, ulong[])>();
        public int ActiveCount => sessions.Count;
        public bool IsSourceBusy(string sourceId) => bySource.ContainsKey(sourceId ?? "");
        public bool IsPlayerBusy(ulong clientId) => byPlayer.ContainsKey(clientId);
        public int SessionOfPlayer(ulong clientId) => byPlayer.TryGetValue(clientId, out var id) ? id : 0;

        public bool TryReserve(string sourceId, IReadOnlyList<ulong> players, out int sessionId)
        {
            sessionId = 0; sourceId = sourceId ?? "";
            if (players == null || players.Count == 0 || bySource.ContainsKey(sourceId)) return false;
            var seen = new HashSet<ulong>();
            for (int i = 0; i < players.Count; i++) if (byPlayer.ContainsKey(players[i]) || !seen.Add(players[i])) return false;
            sessionId = next++;
            var copy = new ulong[players.Count]; for (int i = 0; i < copy.Length; i++) copy[i] = players[i];
            bySource[sourceId] = sessionId; sessions[sessionId] = (sourceId, copy);
            foreach (var p in copy) byPlayer[p] = sessionId;
            return true;
        }

        public void Release(int sessionId)
        {
            if (!sessions.TryGetValue(sessionId, out var entry)) return;
            sessions.Remove(sessionId); bySource.Remove(entry.source);
            foreach (var p in entry.players) if (byPlayer.TryGetValue(p, out var id) && id == sessionId) byPlayer.Remove(p);
        }
    }
}
