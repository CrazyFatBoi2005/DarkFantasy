using System;
using System.Collections.Generic;
using System.IO;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class DialogueRuntimeTests
    {
        private static DialogueGraph Graph() => DialogueGraph.Parse(File.ReadAllText("docs/game-design/Конвеер Фрэнка/old-worker-dialogue.json"));
        [Test] public void EntryRulesRespectNightAndPersonalFlags()
        {
            var graph=Graph(); var flags=new HashSet<string>();
            Assert.That(graph.Entry("first_shift",flags).Id,Is.EqualTo("worker.intro"));
            Assert.That(graph.Entry("night",flags).Id,Is.EqualTo("worker.night"));
            flags.Add("worker.met"); Assert.That(graph.Entry("first_shift",flags).Id,Is.EqualTo("worker.repeat"));
            Assert.That(graph.Entry("rest",flags).Id,Is.EqualTo("worker.after"));
            flags.Add("worker.after_seen");Assert.That(graph.Entry("rest",flags).Id,Is.EqualTo("worker.repeat"));
        }
        [Test] public void StaleAndForeignChoicesCannotAdvance()
        {
            var flags=new HashSet<string>(); var session=new DialogueSession(Graph(),flags);session.Open("first_shift");
            int revision=session.Revision;var id=session.Current.Choices[0].Id;
            Assert.That(session.Choose("unknown",revision),Is.False);
            Assert.That(session.Choose(id,revision),Is.True);
            Assert.That(session.Choose(id,revision),Is.False);
            Assert.That(flags.Contains("worker.met"),Is.True);
        }
        [Test] public void ClosingAndReopeningRejectsPriorResponse()
        {
            var session=new DialogueSession(Graph(),new HashSet<string>());session.Open("first_shift");var old=session.Revision;
            session.Close();session.Open("night");Assert.That(session.Choose(session.Current.Choices[0].Id,old),Is.False);
        }
        [Test] public void ClosingInteractorReleasesOnlyOwnLease()
        {
            var player=new GameObject("dialogue test");
            try { var gate=player.AddComponent<PlayerActionLocks>();var other=gate.Acquire();var interactor=player.AddComponent<WorkerDialogueInteractor>();interactor.Close();Assert.That(gate.IsBlocked,Is.True);other.Dispose();Assert.That(gate.IsBlocked,Is.False); }
            finally { UnityEngine.Object.DestroyImmediate(player); }
        }
        [TestCase(4,0,6,4)]
        [TestCase(5,1,6,5)]
        [TestCase(4,2,6,-1)]
        [TestCase(0,0,0,-1)]
        public void QuickChoicesRespectPage(int selected,int slot,int count,int expected)
        { Assert.That(WorkerDialogueInteractor.ResolveQuickChoice(selected,slot,count),Is.EqualTo(expected)); }
        [Test] public void InvalidGraphFailsBeforePresentation()
        { Assert.Throws<ArgumentException>(()=>DialogueGraph.Parse("{}")); }
    }
}
