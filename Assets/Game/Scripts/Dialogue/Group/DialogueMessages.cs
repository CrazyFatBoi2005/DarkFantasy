using System;
using Unity.Netcode;

namespace DarkFantasy.Dialogue
{
    // Wire structs. Strings and arrays are normalised to non-null before writing; the reader allocates fresh ones.
    public struct ChoiceMsg : INetworkSerializable
    {
        public string Id, Text;
        public float VoiceTempo;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) { Id = Id ?? ""; Text = Text ?? ""; }
            serializer.SerializeValue(ref Id); serializer.SerializeValue(ref Text); serializer.SerializeValue(ref VoiceTempo);
        }
    }

    public struct VoterMsg : INetworkSerializable
    {
        public ulong ClientId;
        public string Name;
        public int Weight;
        public bool Confirmed, SkipConfirmed;
        /// <summary>Index into the choices, or -1 when this player has no visible vote.</summary>
        public int Pick;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) Name = Name ?? "";
            serializer.SerializeValue(ref ClientId); serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Weight); serializer.SerializeValue(ref Pick);
            serializer.SerializeValue(ref Confirmed); serializer.SerializeValue(ref SkipConfirmed);
        }
    }

    public struct SectorMsg : INetworkSerializable
    {
        public ulong ClientId;
        public int ChoiceIndex, Weight, StartUnit;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId); serializer.SerializeValue(ref ChoiceIndex);
            serializer.SerializeValue(ref Weight); serializer.SerializeValue(ref StartUnit);
        }
    }

    /// <summary>
    /// Complete state of one Group session. Always sent whole, so a late or desynced client needs no history;
    /// <see cref="Version"/> orders snapshots, duplicates are harmless.
    /// </summary>
    public struct GroupSnapshot : INetworkSerializable
    {
        public int SessionId, Version, Revision;
        public byte Phase;
        public string SourceId, NodeId, NodeSpeaker, Line, Notice;
        public ulong InitiatorId;
        public ChoiceMsg[] Choices;
        public VoterMsg[] Voters;
        public int ChosenIndex, LineSkipVotes;
        public bool Unanimous, Replayed;
        public ulong ResultSpeakerId;
        public string ResultSpeakerName;
        public int TotalWeight, WinningUnit, WinnerSector;
        public SectorMsg[] Sectors;
        /// <summary>Server time at which the wheel starts to move; 0 when there is no wheel.</summary>
        public double WheelStart;
        public double WheelAssemblyStart;
        public float SectorRevealSeconds, SpinSeconds, HoldSeconds, VoiceTempo;
        public bool WheelSkipped;
        /// <summary>Server time at which the current phase ends by itself; 0 while it waits for people (voting).</summary>
        public double PhaseEnd;
        /// <summary>The shared result voice overlaps its visual hold, rather than adding a second wait.</summary>
        public double ResultLineStart, ResultLineEnd;

        public GroupPhase Kind => (GroupPhase)Phase;
        public bool IsTerminal => Kind == GroupPhase.Ended || Kind == GroupPhase.Cancelled;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
            {
                SourceId = SourceId ?? ""; NodeId = NodeId ?? ""; NodeSpeaker = NodeSpeaker ?? ""; Line = Line ?? ""; Notice = Notice ?? "";
                ResultSpeakerName = ResultSpeakerName ?? "";
                Choices = Choices ?? Array.Empty<ChoiceMsg>(); Voters = Voters ?? Array.Empty<VoterMsg>(); Sectors = Sectors ?? Array.Empty<SectorMsg>();
            }
            serializer.SerializeValue(ref SessionId); serializer.SerializeValue(ref Version); serializer.SerializeValue(ref Revision);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref SourceId); serializer.SerializeValue(ref NodeId); serializer.SerializeValue(ref NodeSpeaker);
            serializer.SerializeValue(ref Line); serializer.SerializeValue(ref Notice);
            serializer.SerializeValue(ref InitiatorId);
            serializer.SerializeValue(ref Choices); serializer.SerializeValue(ref Voters);
            serializer.SerializeValue(ref LineSkipVotes);
            serializer.SerializeValue(ref ChosenIndex); serializer.SerializeValue(ref Unanimous); serializer.SerializeValue(ref Replayed);
            serializer.SerializeValue(ref ResultSpeakerId); serializer.SerializeValue(ref ResultSpeakerName);
            serializer.SerializeValue(ref TotalWeight); serializer.SerializeValue(ref WinningUnit); serializer.SerializeValue(ref WinnerSector);
            serializer.SerializeValue(ref Sectors);
            serializer.SerializeValue(ref WheelStart); serializer.SerializeValue(ref SpinSeconds); serializer.SerializeValue(ref HoldSeconds);
            serializer.SerializeValue(ref WheelAssemblyStart); serializer.SerializeValue(ref SectorRevealSeconds);
            serializer.SerializeValue(ref WheelSkipped);
            serializer.SerializeValue(ref PhaseEnd); serializer.SerializeValue(ref VoiceTempo);
            serializer.SerializeValue(ref ResultLineStart); serializer.SerializeValue(ref ResultLineEnd);
        }
    }

    /// <summary>A line an observer may show over its speaker. Carries only text that is already being spoken.</summary>
    public struct SoloLineMsg : INetworkSerializable
    {
        public int RunId;
        public string SourceId, SpeakerName, Text;
        public bool PlayerSpeaker;
        public ulong PlayerClientId;
        public float RemainingSeconds, TotalSeconds;
        /// <summary>True removes the line of this run (end, cancel, replacement by silence).</summary>
        public bool Clear;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) { SourceId = SourceId ?? ""; SpeakerName = SpeakerName ?? ""; Text = Text ?? ""; }
            serializer.SerializeValue(ref RunId); serializer.SerializeValue(ref SourceId); serializer.SerializeValue(ref SpeakerName);
            serializer.SerializeValue(ref Text); serializer.SerializeValue(ref PlayerSpeaker); serializer.SerializeValue(ref PlayerClientId);
            serializer.SerializeValue(ref RemainingSeconds); serializer.SerializeValue(ref TotalSeconds); serializer.SerializeValue(ref Clear);
        }
    }

    /// <summary>Private state of a Solo conversation, sent only to the one participant.</summary>
    public struct SoloNodeMsg : INetworkSerializable
    {
        public int RunId, Revision;
        public string SourceId, Speaker, Text;
        public float VoiceTempo, LineSeconds;
        public ChoiceMsg[] Choices;
        /// <summary>True while the chosen answer is being spoken; choices are not offered.</summary>
        public bool Waiting;
        public bool Ended;
        /// <summary>True for a closing line (a node without choices): shown as a subtitle, nothing to answer, the run ends by itself.</summary>
        public bool Closing;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter) { SourceId = SourceId ?? ""; Speaker = Speaker ?? ""; Text = Text ?? ""; Choices = Choices ?? Array.Empty<ChoiceMsg>(); }
            serializer.SerializeValue(ref RunId); serializer.SerializeValue(ref Revision);
            serializer.SerializeValue(ref SourceId); serializer.SerializeValue(ref Speaker); serializer.SerializeValue(ref Text);
            serializer.SerializeValue(ref VoiceTempo); serializer.SerializeValue(ref LineSeconds);
            serializer.SerializeValue(ref Choices); serializer.SerializeValue(ref Waiting); serializer.SerializeValue(ref Ended); serializer.SerializeValue(ref Closing);
        }
    }
}
