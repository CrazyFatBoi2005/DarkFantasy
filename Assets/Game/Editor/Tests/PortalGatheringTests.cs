using DarkFantasy.Net;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class PortalGatheringTests
    {
        [Test] public void EmptyPartyCannotDepart()
        { var gate = new PortalGathering(); gate.Tick(new ulong[0], 0, true, 5f); Assert.IsFalse(gate.Complete); }
        [Test] public void MissingOrLoadingBodyBlocksDeparture()
        { var gate = new PortalGathering(); gate.Tick(new ulong[] { 0, 1 }, 1, true, 5f); Assert.IsFalse(gate.Complete);
          gate.Tick(new ulong[] { 0, 1 }, 2, false, 5f); Assert.IsFalse(gate.Complete); }
        [Test] public void EntirePartyMustStayForThreeContinuousSeconds()
        { var gate = new PortalGathering(); var ids = new ulong[] { 0, 1 };
          gate.Tick(ids, 2, true, 2f); Assert.IsFalse(gate.Complete);
          gate.Tick(ids, 1, true, 1f); Assert.AreEqual(0f, gate.Progress);
          gate.Tick(ids, 2, true, 2f); Assert.IsFalse(gate.Complete);
          gate.Tick(ids, 2, true, 1f); Assert.IsTrue(gate.Complete); }
        [Test] public void ChangedMembershipRestartsTimerEvenAtSameCount()
        { var gate = new PortalGathering(); gate.Tick(new ulong[] { 0, 1 }, 2, true, 2.9f);
          gate.Tick(new ulong[] { 0, 2 }, 2, true, 0.1f); Assert.Less(gate.Progress, 0.1f); }
        [Test] public void MemberOrderDoesNotRestartTimer()
        { var gate = new PortalGathering(); gate.Tick(new ulong[] { 0, 1 }, 2, true, 2f);
          gate.Tick(new ulong[] { 1, 0 }, 2, true, 1f); Assert.IsTrue(gate.Complete); }
        [Test] public void DisconnectRestartsTimerForRemainingParty()
        { var gate = new PortalGathering(); gate.Tick(new ulong[] { 0, 1 }, 2, true, 2.9f);
          gate.Tick(new ulong[] { 0 }, 1, true, 0.1f); Assert.IsFalse(gate.Complete); }
        [Test] public void PortalIncludesPlatformButNotApproachOrWrongFloor()
        { Assert.IsTrue(PortalGathering.Contains(new Vector3(-25.8f, 0.4f, 0f)));
          Assert.IsFalse(PortalGathering.Contains(new Vector3(-22f, 0.4f, 0f)));
          Assert.IsFalse(PortalGathering.Contains(new Vector3(-25.8f, -3f, 0f))); }
    }
}
