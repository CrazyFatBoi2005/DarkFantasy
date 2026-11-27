using System;

namespace DarkFantasy.Dialogue
{
    /// <summary>Revisions order requests; a line's identity determines whether its voice restarts.</summary>
    public static class DialoguePresentationState
    {
        public static bool IsNpcLine(GroupPhase phase) => phase == GroupPhase.Line || phase == GroupPhase.Voting;

        public static bool ContinuesNpcLine(GroupSnapshot previous, GroupSnapshot next)
            => IsNpcLine(previous.Kind) && IsNpcLine(next.Kind)
                && previous.SessionId == next.SessionId && previous.NodeId == next.NodeId
                && previous.NodeSpeaker == next.NodeSpeaker && previous.Line == next.Line
                && Math.Abs(previous.VoiceTempo - next.VoiceTempo) < .0001f;

        public static bool ResultIsSpeaking(GroupSnapshot snapshot, double serverNow)
            => snapshot.ChosenIndex >= 0 && snapshot.Choices != null && snapshot.ChosenIndex < snapshot.Choices.Length
                && (snapshot.Kind == GroupPhase.Unanimous || snapshot.Kind == GroupPhase.ChosenLine
                    || snapshot.Kind == GroupPhase.Wheel && serverNow >= snapshot.ResultLineStart);
    }
}
