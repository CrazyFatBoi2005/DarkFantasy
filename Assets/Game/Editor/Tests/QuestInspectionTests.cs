using DarkFantasy.Inspection;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class QuestInspectionTests
    {
        [Test]
        public void CopyRequiresIssueAndNeverDuplicatesOrRerollsThought()
        {
            var copy = new QuestCopy();
            Assert.IsNull(copy.Read(4)); Assert.IsFalse(copy.Interpreted);
            Assert.IsTrue(copy.Issue()); Assert.IsFalse(copy.Issue());
            string first = copy.Read(-1);
            Assert.AreEqual(first, copy.Read(4)); Assert.AreEqual(-1, copy.IntelligenceAtReading);
        }
        [Test]
        public void PersonalCopiesDoNotShareInterpretationOrOwnership()
        {
            var low = new QuestCopy(); var high = new QuestCopy();
            low.Issue(); Assert.IsFalse(high.Owned); high.Issue();
            Assert.AreNotEqual(low.Read(-1), high.Read(4));
            Assert.AreNotEqual(QuestCopy.Thought(1), QuestCopy.Thought(4));
        }
        [Test]
        public void DoorConditionsRejectWrongItemsAndPreventDuplicateTransfers()
        {
            var state = new ItemExchangeState("seal"); state.CanIssue = false;
            Assert.IsFalse(state.TryIssue()); state.CanIssue = true;
            Assert.IsTrue(state.TryIssue()); Assert.IsFalse(state.TryIssue());
            Assert.IsFalse(state.TryReceive("seal")); state.CanReceive = true;
            Assert.IsFalse(state.TryReceive("wrong")); Assert.IsFalse(state.TryReceive(null));
            Assert.IsFalse(state.Received); Assert.IsTrue(state.TryReceive("seal"));
            Assert.IsFalse(state.TryReceive("seal"));
        }
    }
}
