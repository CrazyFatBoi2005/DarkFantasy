using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Guards the two rules that are easy to break while tuning feel: a sprint jump must keep
    /// its momentum in the air, and shift must not add any once the feet have left the ground.
    /// </summary>
    public class MovementSpeedTests
    {
        private const float Walk = 3.5f;
        private const float Sprint = 6f;

        [Test]
        public void Grounded_ShiftPicksSprintSpeed()
        {
            Assert.That(
                FirstPersonController.ResolveTargetSpeed(true, true, Walk, Sprint, Walk),
                Is.EqualTo(Sprint));
            Assert.That(
                FirstPersonController.ResolveTargetSpeed(true, false, Walk, Sprint, Walk),
                Is.EqualTo(Walk));
        }

        [Test]
        public void SprintJump_KeepsMomentumWithoutHoldingShift()
        {
            float cap = FirstPersonController.ResolveAirSpeedCap(Walk, Sprint);

            Assert.That(
                FirstPersonController.ResolveTargetSpeed(false, false, Walk, Sprint, cap),
                Is.EqualTo(Sprint),
                "Releasing shift mid-air must not shave the speed carried into the jump.");
        }

        [Test]
        public void WalkJump_ShiftInAirAddsNothing()
        {
            float cap = FirstPersonController.ResolveAirSpeedCap(Walk, Walk);

            Assert.That(
                FirstPersonController.ResolveTargetSpeed(false, true, Walk, Sprint, cap),
                Is.EqualTo(Walk),
                "Shift pressed after take-off must not raise the cap.");
        }

        [Test]
        public void AirSpeedCap_NeverDropsBelowWalkSpeed()
        {
            Assert.That(FirstPersonController.ResolveAirSpeedCap(Walk, 0.4f), Is.EqualTo(Walk));
            Assert.That(FirstPersonController.ResolveAirSpeedCap(Walk, 5.2f), Is.EqualTo(5.2f));
        }
    }
}
