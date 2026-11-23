using System.Collections.Generic;
using DarkFantasy.Dialogue;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class GroupDialogueStartTests
    {
        private static List<PlayerPresence> Roster(params float[] distances)
        {
            var list = new List<PlayerPresence>();
            for (int i = 0; i < distances.Length; i++)
                list.Add(new PlayerPresence { ClientId = (ulong)i, Name = "Игрок " + (i + 1), HasBody = true, Alive = true, Distance = distances[i] });
            return list;
        }

        private static StartDecision Group(List<PlayerPresence> roster, float radius = 6f, bool fallback = false, System.Func<ulong, bool> busy = null, bool sourceBusy = false)
            => GroupStartCheck.Evaluate(DialogueMode.Group, fallback, 0, roster, radius, busy, sourceBusy);

        [Test] public void Row4_OneMemberOutsideTheRadiusBlocksEveryoneAndNamesTheMissing()
        {
            var d = Group(Roster(1f, 2f, 3f, 20f));
            Assert.IsFalse(d.Allowed); Assert.AreEqual(StartRefusal.TeamIncomplete, d.Refusal);
            CollectionAssert.AreEqual(new ulong[] { 3 }, d.Missing);
            StringAssert.StartsWith("Gather the whole party: 3/4 nearby", d.Message); StringAssert.Contains("Waiting for: Игрок 4", d.Message);
        }

        [Test] public void Row5_PlayerExactlyOnTheBoundaryIsInsideAndFurtherIsNot()
        {
            Assert.IsTrue(Group(Roster(6f, 6f)).Allowed);
            Assert.IsFalse(Group(Roster(6f, 6.01f)).Allowed); // beyond the 1 mm RadiusTolerance
            Assert.IsFalse(GroupStartCheck.InRange(new PlayerPresence { Distance = float.NaN }, 6f));
        }

        [Test] public void Row6_OnePlayerCannotStartGroupAndTheRefusalSaysWhy()
        {
            var d = Group(Roster(1f));
            Assert.IsFalse(d.Allowed); Assert.AreEqual(StartRefusal.NeedTeam, d.Refusal); Assert.AreEqual("This conversation requires a party", d.Message);
        }

        [Test] public void Row6_SoloFallbackRunsOnePlayerGroupAsSoloButStillChecksDistance()
        {
            var ok = Group(Roster(1f), 6f, true);
            Assert.IsTrue(ok.Allowed); Assert.IsTrue(ok.AsSolo);
            Assert.IsFalse(Group(Roster(9f), 6f, true).Allowed);
            // The fallback never lets a real team skip the voting: two players still need the whole team.
            var team = Group(Roster(1f, 1f), 6f, true);
            Assert.IsTrue(team.Allowed); Assert.IsFalse(team.AsSolo);
        }

        [Test] public void Row7_ConcurrentStartsCreateExactlyOneSession()
        {
            var registry = new DialogueSessionRegistry();
            var team = new ulong[] { 0, 1, 2 };
            Assert.IsTrue(registry.TryReserve("orb", team, out int first));
            Assert.IsFalse(registry.TryReserve("orb", team, out int second));
            Assert.AreEqual(0, second); Assert.AreEqual(1, registry.ActiveCount); Assert.IsTrue(registry.IsSourceBusy("orb"));
        }

        [Test] public void TheBoundaryHasASmallExplicitTolerance()
        {
            Assert.IsTrue(GroupStartCheck.Evaluate(DialogueMode.Group, false, 0, Roster(1f, 6f + GroupStartCheck.RadiusTolerance * .5f), 6f, null, false).Allowed);
            Assert.IsFalse(GroupStartCheck.Evaluate(DialogueMode.Group, false, 0, Roster(1f, 6.01f), 6f, null, false).Allowed);
        }

        [Test] public void PlayerCannotBeInTwoDialogues()
        {
            var registry = new DialogueSessionRegistry();
            Assert.IsTrue(registry.TryReserve("a", new ulong[] { 0, 1 }, out int id));
            Assert.IsFalse(registry.TryReserve("b", new ulong[] { 1, 2 }, out _), "Player 1 is busy.");
            Assert.IsFalse(registry.IsPlayerBusy(2), "A failed reserve must not leave partial state.");
            registry.Release(id);
            Assert.IsTrue(registry.TryReserve("b", new ulong[] { 1, 2 }, out _));
        }

        [Test] public void BusyParticipantAndBusySourceRefuseWithAReason()
        {
            var busy = Group(Roster(1f, 1f), 6f, false, id => id == 1);
            Assert.AreEqual(StartRefusal.ParticipantBusy, busy.Refusal); StringAssert.Contains("Игрок 2", busy.Message);
            Assert.AreEqual(StartRefusal.SourceBusy, Group(Roster(1f, 1f), 6f, false, null, true).Refusal);
        }

        [Test] public void MemberWithoutBodyOrNotAliveIsNeverSilentlyDropped()
        {
            var noBody = Roster(1f, 1f); var p = noBody[1]; p.HasBody = false; noBody[1] = p;
            Assert.AreEqual(StartRefusal.TeamIncomplete, Group(noBody).Refusal);
            var dead = Roster(1f, 1f); p = dead[1]; p.Alive = false; dead[1] = p;
            Assert.AreEqual(StartRefusal.ParticipantUnavailable, Group(dead).Refusal);
        }

        [Test] public void SoloModeIgnoresTheRestOfTheTeam()
        {
            var d = GroupStartCheck.Evaluate(DialogueMode.Solo, false, 0, Roster(1f, 90f, 90f), 6f, null, false);
            Assert.IsTrue(d.Allowed); Assert.IsTrue(d.AsSolo);
        }

        [Test] public void InitiatorMustBeInTheRoster()
        {
            var d = GroupStartCheck.Evaluate(DialogueMode.Group, false, 77, Roster(1f, 1f), 6f, null, false);
            Assert.AreEqual(StartRefusal.InitiatorNotInTeam, d.Refusal);
        }
    }
}
