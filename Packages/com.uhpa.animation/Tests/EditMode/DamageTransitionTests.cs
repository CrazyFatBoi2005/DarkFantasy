using NUnit.Framework;
using UHPA.Body;
using UHPA.Transitions;
namespace UHPA.Tests
{
    public sealed class DamageTransitionTests
    {
        private static DamageTransitionController Controller() => new DamageTransitionController(new BodyState(LimbAvailability.All, HandMask.Both, 0), new TransitionPolicy());
        [Test]
        public void RepeatedDamageDoesNotRepeatEffects()
        {
            var c = Controller();
            var damage = new DamageEvent(1, 1, LimbAvailability.LeftLeg);
            Assert.That(c.ApplyDamage(damage).EnterPhysics, Is.True);
            var repeat = c.ApplyDamage(damage);
            Assert.That(repeat.EnterPhysics, Is.False);
            Assert.That(repeat.ReleaseHands.HasValue, Is.False);
        }
        [Test]
        public void OlderRevisionCannotUndoDamage()
        {
            var c = Controller();
            c.ApplyDamage(new DamageEvent(2, 2, LimbAvailability.LeftLeg));
            c.ApplyDamage(new DamageEvent(1, 1, LimbAvailability.RightArm));
            Assert.That(c.State.Available.HasFlag(LimbAvailability.LeftLeg), Is.False);
            Assert.That(c.State.Available.HasFlag(LimbAvailability.RightArm), Is.True);
        }
        [Test]
        public void MissingAckBlocksSupportNotPhysicsFall()
        {
            var c = Controller();
            var e = c.ApplyDamage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
            Assert.That(e.EnterPhysics, Is.True);
            var next = c.Tick(1, new BodyFeedback { PhysicsSettled = true, RecoveryAllowed = true, SupportValid = true });
            Assert.That(next.BeginRecovery, Is.False);
            Assert.That(c.State.OccupiedHands, Is.EqualTo(HandMask.Both));
        }
        [Test]
        public void StaleHandAckIsIgnored()
        {
            var c = Controller();
            var e = c.ApplyDamage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
            var request = e.ReleaseHands.Value;
            c.Tick(1, new BodyFeedback { HandAck = new HandReleaseAck(request.ActionId, 0, HandMask.Both, true), PhysicsSettled = true, RecoveryAllowed = true, SupportValid = true });
            Assert.That(c.State.OccupiedHands, Is.EqualTo(HandMask.Both));
        }
        [Test]
        public void DamageDuringRecoveryInvalidatesTheOldAction()
        {
            var c = Controller();
            var e = c.ApplyDamage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
            var r = e.ReleaseHands.Value;
            var recovery = c.Tick(1, new BodyFeedback { HandAck = new HandReleaseAck(r.ActionId, r.BodyRevision, r.Hands, true), PhysicsSettled = true, RecoveryAllowed = true, SupportValid = true });
            Assert.That(recovery.BeginRecovery, Is.True);
            var changed = c.ApplyDamage(new DamageEvent(2, 2, LimbAvailability.LeftArm));
            Assert.That(changed.EnterPhysics, Is.True);
            c.Tick(.1f, new BodyFeedback { RecoveryCompleted = true, RecoveryActionId = recovery.ActionId, BodyRevision = 1, SupportValid = true });
            Assert.That(c.Mode, Is.Not.EqualTo(TransitionMode.Crawling));
        }
    }
}
