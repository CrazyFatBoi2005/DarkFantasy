using System;
using System.Collections.Generic;

namespace DarkFantasy.Hints
{
    /// <summary>Who hears a hint. Personal: one player, one private raven. Team: all listeners fixed at start.</summary>
    public enum HintAudience : byte { Personal = 0, Team = 1 }

    /// <summary>Free: players keep control. Staged: the existing Event Focus turns each listener's view to the raven.</summary>
    public enum HintFocusMode : byte { Free = 0, Staged = 1 }

    /// <summary>Flight: the raven flies in and lands. VentHatch: it pushes the flap of a small vent hatch with its head.</summary>
    public enum HintArrivalMode : byte { Flight = 0, VentHatch = 1 }

    /// <summary>How the director chooses recipients when a scenario calls ServerTrigger(id) without a client id.</summary>
    public enum HintRecipientRule : byte { AllConnected = 0, HostOnly = 1, ExplicitClientIds = 2 }

    /// <summary>
    /// Life cycle of one run. Queued: waiting for every listener to be free. Arriving: raven flies in (or pushes the hatch).
    /// Perched: landed and calm, speech has not begun. Speaking: subtitles and optional audio. Leaving: take-off and departure.
    /// Done: nothing of this run exists any more.
    /// </summary>
    public enum HintRunState : byte { Queued = 0, Arriving = 1, Perched = 2, Speaking = 3, Leaving = 4, Done = 5 }

    /// <summary>
    /// Why a run ended. These are different things for the scenario:
    /// Completed - the speech finished by itself (no task knowledge).
    /// Skipped - the listeners voted to skip. It never means the task was done.
    /// Cancelled - the scenario, a removed source, a disconnect, expiry or an error stopped it.
    /// TaskDoneEarly - the taught action was performed before the speech ended (or before it began) and the encounter ends on it.
    /// </summary>
    public enum HintEndReason : byte { Completed = 0, Skipped = 1, Cancelled = 2, TaskDoneEarly = 3 }

    public enum HintVoteResult : byte { Accepted, AcceptedAndSkipped, Duplicate, UnknownRun, WrongState, NotListener }

    /// <summary>One phrase of a hint. The first release uses one phrase, but the skip unit is always the whole hint.</summary>
    [Serializable]
    public struct HintLineDef
    {
        public string Text;
        /// <summary>Optional key resolved to an AudioClip by <c>HintAudio.Resolver</c>. Missing audio is the normal case.</summary>
        public string AudioKey;
        /// <summary>Explicit duration in seconds. 0 means: clip length if there is a clip, else reading time of the text.</summary>
        public float Seconds, VoiceTempo;
    }

    /// <summary>Plain, engine-free description of one encounter. The Inspector component builds one of these.</summary>
    public sealed class HintEncounterDef
    {
        public string Id;
        public HintAudience Audience = HintAudience.Personal;
        public HintFocusMode Focus = HintFocusMode.Free;
        public HintArrivalMode Arrival = HintArrivalMode.Flight;
        public HintRecipientRule Recipients = HintRecipientRule.AllConnected;
        public ulong[] ExplicitClients = Array.Empty<ulong>();
        public string RouteId;
        public string Speaker = "Necromancer";
        public HintLineDef[] Lines = Array.Empty<HintLineDef>();
        /// <summary>Higher goes first among WAITING runs of one player. A running speech is never interrupted.</summary>
        public int Priority;
        /// <summary>If true the run ends as TaskDoneEarly when the taught action is performed (team: by all listeners).</summary>
        public bool EndOnTaskDone;
        /// <summary>A queued run older than this is dropped as Cancelled: its moment has passed.</summary>
        public float MaxQueueSeconds = 20f;
    }

    /// <summary>Durations of the phases. The director fills it from the route, the lines and the reading time.</summary>
    public struct HintTimings
    {
        public float Arrive, Perch, Speak, Leave;
        public static HintTimings Default => new HintTimings { Arrive = 3f, Perch = .6f, Speak = 3f, Leave = 2.5f };
    }

    /// <summary>Public end notification of a run.</summary>
    public readonly struct HintRunEnded
    {
        public readonly string EncounterId;
        public readonly uint RunId;
        public readonly ulong[] Recipients;
        public readonly HintEndReason Reason;
        /// <summary>Recipients that reported the taught action before the run ended.</summary>
        public readonly ulong[] TaskDoneBy;
        public HintRunEnded(string encounterId, uint runId, ulong[] recipients, HintEndReason reason, ulong[] taskDoneBy)
        { EncounterId = encounterId; RunId = runId; Recipients = recipients; Reason = reason; TaskDoneBy = taskDoneBy; }
        public override string ToString() => EncounterId + "#" + RunId + " " + Reason;
    }

    /// <summary>Stable-id rules shared by every part of the system.</summary>
    public static class HintIds
    {
        /// <summary>Largest id in UTF-8 bytes. Ids travel in FixedString64Bytes.</summary>
        public const int MaxBytes = 60;
        public static bool IsValid(string id) => !string.IsNullOrWhiteSpace(id) && System.Text.Encoding.UTF8.GetByteCount(id) <= MaxBytes;
    }

    /// <summary>
    /// A set of client ids with "everyone" and "everyone except" semantics. It is the one structure behind barrier admission,
    /// world text visibility and signal activity, so personal and team states share the same, tested rules.
    /// </summary>
    public sealed class HintClientSet
    {
        private bool all;
        private readonly HashSet<ulong> include = new HashSet<ulong>();
        private readonly HashSet<ulong> exclude = new HashSet<ulong>();
        public bool IsAll => all;
        public IReadOnlyCollection<ulong> Included => include;
        public IReadOnlyCollection<ulong> Excluded => exclude;
        public bool IsEmpty => !all && include.Count == 0;

        public bool Has(ulong clientId) => !exclude.Contains(clientId) && (all || include.Contains(clientId));

        /// <summary>Adds one client. Returns true only if the answer of <see cref="Has"/> changed (idempotent).</summary>
        public bool Add(ulong clientId)
        {
            bool before = Has(clientId);
            exclude.Remove(clientId);
            if (!all) include.Add(clientId);
            return !before;
        }

        public bool Remove(ulong clientId)
        {
            bool before = Has(clientId);
            include.Remove(clientId);
            if (all) exclude.Add(clientId);
            return before;
        }

        public bool AddAll()
        {
            bool changed = !(all && exclude.Count == 0);
            all = true; include.Clear(); exclude.Clear();
            return changed;
        }

        public bool Clear()
        {
            bool changed = all || include.Count > 0 || exclude.Count > 0;
            all = false; include.Clear(); exclude.Clear();
            return changed;
        }

        public void CopyFrom(HintClientSet other)
        {
            all = other.all; include.Clear(); exclude.Clear();
            foreach (var c in other.include) include.Add(c);
            foreach (var c in other.exclude) exclude.Add(c);
        }

        /// <summary>Drops every trace of a client that left the session, without changing the answer for any other client.</summary>
        public bool Forget(ulong clientId)
        {
            bool changed = include.Remove(clientId);
            changed |= exclude.Remove(clientId);
            return changed;
        }

        public bool SameAs(HintClientSet other) => all == other.all && include.SetEquals(other.include) && exclude.SetEquals(other.exclude);

        /// <summary>Restores one entry written by <see cref="HintReplication"/>.</summary>
        internal void Restore(byte op, ulong clientId)
        {
            switch (op)
            {
                case HintStateEntry.OpAll: all = true; include.Clear(); break;
                case HintStateEntry.OpInclude: if (!all) include.Add(clientId); break;
                case HintStateEntry.OpExclude: exclude.Add(clientId); break;
            }
        }
    }
}
