using System.Collections.Generic;
using DarkFantasy.Dialogue;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class GroupDialogueWheelTests
    {
        private static VoteRound Round(int[] weights, int[] picks)
        {
            var voters = new List<Voter>(); for (int i = 0; i < weights.Length; i++) voters.Add(new Voter((ulong)i, weights[i]));
            var round = new VoteRound(1, "n", 1, voters, new[] { "a", "b", "c" });
            for (int i = 0; i < picks.Length; i++) round.TryVote((ulong)i, 1, "n", 1, new[] { "a", "b", "c" }[picks[i]]);
            return round;
        }

        [TestCase(0, 45d)]
        [TestCase(1, 135d)]
        [TestCase(2, 225d)]
        [TestCase(3, 315d)]
        public void RotatingRingLandsOnTheServerUnitAndReducedMotionWaitsForTheReveal(int unit, double unitAngle)
        {
            var snapshot = new GroupSnapshot
            {
                WheelStart = 10d, SpinSeconds = 7f, ResultLineStart = 17d, WinningUnit = unit, TotalWeight = 4
            };
            double expectedAngle = 360d - unitAngle;
            double Rotation(double time, bool reducedMotion = false)
                => WheelMath.DiscRotation(time, snapshot, 5, WheelMath.DefaultAccelerationFraction, reducedMotion);

            Assert.That(Rotation(9.7d), Is.Zero);
            Assert.That(Rotation(9.9d), Is.LessThan(0d), "The disc winds back.");
            Assert.That(Rotation(10d), Is.LessThan(Rotation(9.9d)), "The wind-up ends at the start of the forward spin.");
            Assert.That(Rotation(11d), Is.GreaterThan(0d));
            Assert.That(Rotation(16.99d, true), Is.Zero);
            Assert.That(Rotation(17d), Is.EqualTo(expectedAngle).Within(1e-7));
            Assert.That(Rotation(17d, true), Is.EqualTo(expectedAngle).Within(1e-7));
            snapshot.WheelSkipped = true;
            Assert.That(Rotation(10.1d), Is.EqualTo(expectedAngle).Within(1e-7));
        }

        [Test]
        public void SpinClicksFollowWeightedSectorChangesAcrossRotations()
        {
            var wheel = new GroupSnapshot
            {
                WheelStart = 10d, SpinSeconds = 7f, ResultLineStart = 17d, TotalWeight = 4,
                Sectors = new[]
                {
                    new SectorMsg { StartUnit = 0, Weight = 1 },
                    new SectorMsg { StartUnit = 1, Weight = 2 },
                    new SectorMsg { StartUnit = 3, Weight = 1 }
                }
            };
            int At(double angle) => WheelMath.SpinningSectorIndex(11d, angle, wheel, false);

            Assert.That(At(-16d), Is.EqualTo(0));
            Assert.That(At(1d), Is.EqualTo(2), "The first crossing wraps to the last sector.");
            Assert.That(At(89d), Is.EqualTo(2));
            Assert.That(At(91d), Is.EqualTo(1));
            Assert.That(At(269d), Is.EqualTo(1), "A double-weight sector keeps the same index for 180 degrees.");
            Assert.That(At(271d), Is.EqualTo(0));
            Assert.That(At(361d), Is.EqualTo(2));
            Assert.That(WheelMath.SpinningSectorIndex(9.9d, -16d, wheel, false), Is.EqualTo(-1));
            Assert.That(WheelMath.SpinningSectorIndex(17d, 0d, wheel, false), Is.EqualTo(-1));
            Assert.That(WheelMath.SpinningSectorIndex(11d, 0d, wheel, true), Is.EqualTo(-1));
            wheel.WheelSkipped = true;
            Assert.That(At(11d), Is.EqualTo(-1));
        }

        [Test]
        public void SectorsAppearWholeAtTheirScheduledTimes()
        {
            Assert.That(WheelMath.RevealedSectors(9.99d, 10d, .65d, 3), Is.Zero);
            Assert.That(WheelMath.RevealedSectors(10d, 10d, .65d, 3), Is.EqualTo(1));
            Assert.That(WheelMath.RevealedSectors(10.64d, 10d, .65d, 3), Is.EqualTo(1));
            Assert.That(WheelMath.RevealedSectors(10.65d, 10d, .65d, 3), Is.EqualTo(2));
            Assert.That(WheelMath.RevealedSectors(11.30d, 10d, .65d, 3), Is.EqualTo(3));
            Assert.That(WheelMath.RevealedSectors(14d, 10d, .65d, 3), Is.EqualTo(3));
        }

        [Test]
        public void EverySectorRaisesTheCuePitchEvenInALargeGroup()
        {
            const int count = 12;
            Assert.That(WheelMath.SectorCuePitch(0, count), Is.EqualTo(1f));
            for (int i = 1; i < count; i++)
                Assert.That(WheelMath.SectorCuePitch(i, count), Is.GreaterThan(WheelMath.SectorCuePitch(i - 1, count)));
            Assert.That(WheelMath.SectorCuePitch(count - 1, count), Is.EqualTo(2f).Within(.001f));
        }

        [Test] public void IntervalsFollowVoterOrderAndWeights()
        {
            var round = Round(new[] { 2, 1, 1 }, new[] { 0, 1, 2 });
            var layout = new WheelLayout(WeightedPick.BuildSectors(round), 0);
            Assert.AreEqual(4, layout.TotalWeight);
            int[] expectedSector = { 0, 0, 1, 2 };
            for (int unit = 0; unit < 4; unit++) Assert.AreEqual(expectedSector[unit], new WheelLayout(WeightedPick.BuildSectors(round), unit).WinnerSector);
            Assert.AreEqual(180f, layout.SweepDegrees(0), .001f); Assert.AreEqual(90f, layout.SweepDegrees(1), .001f);
            Assert.AreEqual(180f, layout.StartDegrees(1), .001f);
        }

        [Test] public void PickUsesTheInjectedGeneratorAndRejectsOutOfRangeUnits()
        {
            var round = Round(new[] { 1, 1, 1 }, new[] { 0, 1, 2 });
            var fixedRng = new GroupDialogueFixtures.FixedRandom { Unit = 2 };
            Assert.AreEqual(2, WeightedPick.Pick(round, fixedRng).WinnerSector);
            fixedRng.Unit = 3; Assert.Throws<System.InvalidOperationException>(() => WeightedPick.Pick(round, fixedRng));
            var incomplete = Round(new[] { 1, 1 }, new[] { 0 });
            Assert.Throws<System.InvalidOperationException>(() => WeightedPick.Pick(incomplete, fixedRng));
        }

        [Test] public void SeededGeneratorOnlyProducesUnitsInsideTheTotalWeight()
        {
            var round = Round(new[] { 2, 1, 1 }, new[] { 0, 1, 2 }); var rng = new SystemVoteRandom(12345);
            for (int i = 0; i < 200; i++) { var layout = WeightedPick.Pick(round, rng); Assert.That(layout.WinningUnit, Is.InRange(0, 3)); Assert.That(layout.WinnerSector, Is.InRange(0, 2)); }
        }

        [Test] public void Row13_WheelParksTheServerChosenUnitUnderThePointerAtTheSameTimeForEveryFrameRate()
        {
            var round = Round(new[] { 2, 1, 1 }, new[] { 0, 1, 2 });
            for (int unit = 0; unit < 4; unit++)
            {
                var layout = new WheelLayout(WeightedPick.BuildSectors(round), unit);
                double final = WheelMath.FinalRotation(layout.WinningUnitDegrees, 4);
                Assert.AreEqual(final, WheelMath.RotationAt(1.0, final), 1e-6, "Spin ends exactly on the target.");
                Assert.AreEqual(final, WheelMath.RotationAt(5.0, final), 1e-6, "A late client evaluates a later time and sees the final pose.");
                double pointerAngle = ((layout.WinningUnitDegrees + final) % 360.0 + 360.0) % 360.0;
                Assert.That(pointerAngle < 1e-6 || pointerAngle > 360.0 - 1e-6, "The drawn unit is under the pointer.");
                int winner = layout.WinnerSector;
                Assert.That(layout.WinningUnitDegrees, Is.InRange(layout.StartDegrees(winner), layout.StartDegrees(winner) + layout.SweepDegrees(winner)));
            }
        }

        [Test] public void RotationIsMonotoneAndStartsAtRest()
        {
            double final = WheelMath.FinalRotation(100, 4), previous = -1;
            Assert.AreEqual(0.0, WheelMath.RotationAt(0.0, final), 1e-9);
            for (int i = 0; i <= 200; i++) { double r = WheelMath.RotationAt(i / 200.0, final); Assert.GreaterOrEqual(r, previous); previous = r; }
        }

        [Test] public void DefaultSpinBrakesEarlierAndKeepsMovingThroughTheFinalQuarter()
        {
            const double rotation = 1080d;
            const double formerAcceleration = .25d;
            double a = WheelMath.DefaultAccelerationFraction;
            const double step = .001d;
            double SpeedAt(double t) => (WheelMath.RotationAt(t + step, rotation) - WheelMath.RotationAt(t - step, rotation)) / (2d * step);
            Assert.That(a, Is.LessThan(formerAcceleration));
            Assert.That(SpeedAt(a), Is.GreaterThan(SpeedAt(formerAcceleration)));
            Assert.That(SpeedAt(formerAcceleration), Is.GreaterThan(SpeedAt(.75d)));
            double finalQuarter = rotation - WheelMath.RotationAt(.75d, rotation);
            Assert.That(finalQuarter, Is.GreaterThan(25d), "The last approach should remain visible.");
            Assert.That(SpeedAt(1d), Is.LessThan(1d), "The pointer should not reveal a moving sector.");
        }

        [Test] public void NormalizedTimeIsClamped()
        {
            Assert.AreEqual(0.0, WheelMath.Normalized(1.0, 2.0, 2.0)); Assert.AreEqual(.5, WheelMath.Normalized(3.0, 2.0, 2.0), 1e-9);
            Assert.AreEqual(1.0, WheelMath.Normalized(9.0, 2.0, 2.0)); Assert.AreEqual(1.0, WheelMath.Normalized(0.0, 2.0, 0.0));
        }

        [Test] public void CheckpointStoreKeepsTheFirstCommitAndClearsOnePlaythrough()
        {
            var store = new GroupCheckpointStore();
            Assert.IsTrue(store.TryCommit(new GroupCheckpoint { PlaythroughId = "p", DialogueId = "d", NodeId = "n", ChoiceId = "a" }));
            Assert.IsFalse(store.TryCommit(new GroupCheckpoint { PlaythroughId = "p", DialogueId = "d", NodeId = "n", ChoiceId = "b" }));
            store.TryGet("p", "d", "n", out var saved); Assert.AreEqual("a", saved.ChoiceId);
            store.TryCommit(new GroupCheckpoint { PlaythroughId = "other", DialogueId = "d", NodeId = "n", ChoiceId = "a" });
            store.Clear("p"); Assert.IsFalse(store.TryGet("p", "d", "n", out _)); Assert.IsTrue(store.TryGet("other", "d", "n", out _));
        }

        [Test] public void Row18_LongTextReadingTimeIsClampedAndEmptyTextStillWaits()
        {
            Assert.AreEqual(3f, DialogueTiming.ReadingSeconds(""), 1e-6);
            Assert.AreEqual(14f, DialogueTiming.ReadingSeconds(new string('я', 5000)), 1e-6);
            Assert.AreEqual(80f / 12f, DialogueTiming.ReadingSeconds(new string('я', 80)), 1e-5);
        }

        [Test] public void RoundRejectsNonPositiveWeightsAndDuplicateVoters()
        {
            Assert.Throws<System.ArgumentException>(() => new VoteRound(1, "n", 1, new[] { new Voter(0, 0) }, new[] { "a" }));
            Assert.Throws<System.ArgumentException>(() => new VoteRound(1, "n", 1, new[] { new Voter(0, 1), new Voter(0, 1) }, new[] { "a" }));
        }
    }
}
