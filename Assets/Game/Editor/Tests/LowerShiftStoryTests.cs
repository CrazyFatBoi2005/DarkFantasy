using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;

namespace DarkFantasy.EditorTests
{
    public class LowerShiftStoryTests
    {
        private static CargoSnapshot Open(int i, int generation) => new()
        {
            Index = i, DedicatedIntake = true, Dock = -1, Generation = generation, Motion = CargoMotion.Docked, InspectedAt = 12,
            Released = (1 << i) - 1,
        };

        [Test]
        public void FirstDeliveryNeedsInspectionAndTravelEvenWhenTheManifestCallsForPenOne()
        {
            var story = new LowerShiftStory { ReadBook = true };
            var first = Open(0, 1);
            Assert.That(story.Instruction(ConveyorPhase.Arrival, first, 0), Is.EqualTo(LowerShiftCue.Welcome));
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, first, 0), Is.EqualTo(LowerShiftCue.Inspect));
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, first, 5, 12), Is.False);
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, first, 0), Is.EqualTo(LowerShiftCue.Route));
            first.Dock = 0;
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, first, 5, 12), Is.False);
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, first, 0), Is.EqualTo(LowerShiftCue.Stamp));
            var second = Open(1, 2);
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, second, 1), Is.EqualTo(LowerShiftCue.Route));
            second.Dock = 1;
            second.Motion = CargoMotion.Moving;
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, second, 1), Is.EqualTo(LowerShiftCue.Route));
            second.Motion = CargoMotion.Docked;
            Assert.That(story.Instruction(ConveyorPhase.DayDelivery, second, 1), Is.EqualTo(LowerShiftCue.Stamp));
        }

        [Test]
        public void CoverAndPhysicalLeavesStayWithinTheFiveSpreadsAndShareOneTurn()
        {
            var story = new LowerShiftStory();
            Assert.That(story.CanTurnGuide(1, 0), Is.False);
            Assert.That(story.CanTurnGuide(-1, 0), Is.False);
            Assert.That(story.CanTurnGuide(0, 0), Is.True);
            story.TurnGuide(0, 0);
            Assert.That(story.CanTurnGuide(1, .01), Is.False, "The other player's simultaneous click must not skip the first spread.");
            for (int i = 1; i < LowerShiftStory.GuideSpecies; i++)
            {
                Assert.That(story.GuideSpread, Is.EqualTo(i));
                Assert.That(story.CanTurnGuide(1, i), Is.True);
                story.TurnGuide(1, i);
            }
            Assert.That(story.CanTurnGuide(1, 6), Is.False);
            for (int i = 0; i < LowerShiftStory.GuideSpecies; i++)
            {
                Assert.That(story.CanTurnGuide(-1, 7+i), Is.True);
                story.TurnGuide(-1, 7+i);
            }
            Assert.That(story.GuideSpread, Is.Zero);
            Assert.That(story.CanTurnGuide(0, 13), Is.True);
        }

        [Test]
        public void TurningLeafCarriesBothSpreadsWithoutSwappingInkOnTheStationaryPage()
        {
            var select = typeof(LowerFieldGuide).GetMethod("PrintedSpreads", BindingFlags.Static | BindingFlags.NonPublic);
            object Faces(int from, int to, bool turning) => select.Invoke(null, new object[] { from, to, turning });
            Assert.That(Faces(2, 3, turning: true), Is.EqualTo((2, 3, 2, 3)));
            Assert.That(Faces(3, 2, turning: true), Is.EqualTo((2, 3, 2, 3)));
            Assert.That(Faces(2, 3, turning: false), Is.EqualTo((3, 3, 3, 3)));
            Assert.That(Faces(0, 1, turning: false), Is.EqualTo((1, 1, 1, 1)));
        }

        [Test]
        public void RustAnswersOnceAtAnOpenedInspectionWindowAfterTheFirstRelease()
        {
            var story = new LowerShiftStory();
            var rust = Open(2, 3);
            rust.InspectedAt = 0;
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, rust, 6, 12), Is.False);
            rust.InspectedAt = 12;
            rust.Released = 0;
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, rust, 6, 12), Is.False);
            rust.Released = 3;
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, rust, 6, 12), Is.True);
            Assert.That(story.Active, Is.EqualTo(ShiftIncident.Rust));
            Assert.That(story.CanFocus(6, 3, 13.5, 1.5f, .5f), Is.False);
            story.Active = ShiftIncident.None;
            Assert.That(story.Inspect(ConveyorPhase.DayDelivery, rust, 6, 13), Is.False);
        }

        [Test]
        public void OnlyTheFirstInspectorWhoWitnessedThisDeliveryCanBeFocusedDuringTheSecondBeat()
        {
            var story = new LowerShiftStory();
            var dog = Open(6, 8);
            Assert.That(story.Inspect(ConveyorPhase.NightDelivery, dog, 12, 12), Is.True);
            Assert.That(story.Inspect(ConveyorPhase.NightDelivery, dog, 13, 12), Is.False);
            Assert.That(story.CanFocus(12, 8, 13, 1.5f, .5f), Is.False);
            Assert.That(story.CanFocus(12, 8, 13.6, 1.5f, .5f), Is.True);
            Assert.That(story.CanFocus(13, 8, 13.6, 1.5f, .5f), Is.False);
            Assert.That(story.CanFocus(12, -1, 13.6, 1.5f, .5f), Is.False, "A late observer has no live start cue.");
            Assert.That(story.CanFocus(12, 8, 14, 1.5f, .5f), Is.False);
        }

        [Test]
        public void CheckpointRewindAndNightTargetStartNeverRearmTheDog()
        {
            var story = new LowerShiftStory();
            var before = story;
            var dog = Open(6, 8);
            story.Inspect(ConveyorPhase.NightDelivery, dog, 12, 12);
            story.Rewind(before);
            Assert.That(story.Active, Is.EqualTo(ShiftIncident.None));
            dog.Generation++;
            Assert.That(story.Inspect(ConveyorPhase.NightDelivery, dog, 13, 18), Is.False);
            Assert.That(story.Inspect(ConveyorPhase.NightDelivery, Open(7, 9), 13, 18), Is.False);
        }

        [Test]
        public void LateJoinPacketCarriesProgressAndTheIncidentClockWithoutAStartCue()
        {
            var source = new LowerShiftStory { ReadBook = true, Edited = true, Inspected = true };
            source.Inspect(ConveyorPhase.NightDelivery, Open(6, 21), 19, 41);
            source.TurnGuide(0, 40);
            source.TurnGuide(1, 41);
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteNetworkSerializable(source);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out LowerShiftStory received);
            Assert.That(received.Equals(source), Is.True);
            Assert.That(received.CanFocus(19, -1, 42.6, 1.5f, .5f), Is.False);
        }
    }
}
