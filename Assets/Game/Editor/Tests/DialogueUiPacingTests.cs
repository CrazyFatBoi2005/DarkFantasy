using System.Globalization;
using DarkFantasy.Dialogue;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class DialogueUiPacingTests
    {
        private static GroupSnapshot Line(GroupPhase phase=GroupPhase.Line)=>new GroupSnapshot{
            SessionId=7,NodeId="gate",NodeSpeaker="Страж",Line="Стойте. Кто такие?",Revision=1,Phase=(byte)phase,VoiceTempo=1
        };
        [Test] public void OpeningVotingDoesNotStartTheSameNpcLineAgain()
        {
            var before=Line();var after=Line(GroupPhase.Voting);after.Revision=2;after.Version=5;
            Assert.That(DialoguePresentationState.ContinuesNpcLine(before,after),Is.True);
        }
        [Test] public void ReenteringTheSameNodeAfterAnAnswerStartsANewLine()
        {
            Assert.That(DialoguePresentationState.ContinuesNpcLine(Line(GroupPhase.ChosenLine),Line()),Is.False);
        }
        [Test] public void AChangedParticipantLineMustRestartEvenAtTheSameNode()
        {
            var before=Line();var after=Line(GroupPhase.Voting);after.Line="Different intellect variant";
            Assert.That(DialoguePresentationState.ContinuesNpcLine(before,after),Is.False);
            after=before;after.SessionId++;Assert.That(DialoguePresentationState.ContinuesNpcLine(before,after),Is.False);
        }
        [Test] public void WheelVoiceStartsAtTheServerStopInsteadOfAfterItsHold()
        {
            var snapshot=Line(GroupPhase.Wheel);snapshot.Choices=new[]{new ChoiceMsg{Text="Мы друзья."}};snapshot.ChosenIndex=0;snapshot.ResultLineStart=10;
            Assert.That(DialoguePresentationState.ResultIsSpeaking(snapshot,9.999),Is.False);
            Assert.That(DialoguePresentationState.ResultIsSpeaking(snapshot,10),Is.True);
            snapshot.Phase=(byte)GroupPhase.ChosenLine;Assert.That(DialoguePresentationState.ResultIsSpeaking(snapshot,10.9),Is.True);
        }
        [Test] public void CompactSectorNamesKeepWholeTextElementsAndShowWeightOnce()
        {
            string owner=string.Concat(System.Linq.Enumerable.Repeat("е\u0301",11));
            string label=DialogueTexts.CompactSectorLabel(2,owner,2);
            Assert.That(label.Split('\n').Length,Is.EqualTo(2));StringAssert.StartsWith("№3\n",label);
            StringAssert.Contains("×2",label);Assert.That(label.Split('×').Length,Is.EqualTo(2));
            string shortened=label.Split('\n')[1].Split(' ')[0];Assert.That(StringInfo.ParseCombiningCharacters(shortened).Length,Is.EqualTo(10));
        }
    }
}
