using System;
using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UHPA.Gait;

namespace UHPA.Tests
{
    /// <summary>
    /// UHPAGaitState stores its previous input as UHPAGaitPreviousInput (the input without the 2,280 byte mantle plan).
    /// These tests keep that copy in step with UHPAGaitInput: a field added to one must be added to the other.
    /// </summary>
    public class UHPAGaitInputLayoutTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Test]
        public void PreviousInputHasEveryInputFieldWithTheSameType()
        {
            var previous = typeof(UHPAGaitPreviousInput);
            foreach (var field in typeof(UHPAGaitInput).GetFields(Fields))
            {
                if (field.Name == nameof(UHPAGaitInput.Mantle)) continue;
                var copy = previous.GetField(field.Name, Fields);
                Assert.That(copy, Is.Not.Null, $"UHPAGaitPreviousInput lacks UHPAGaitInput.{field.Name}");
                Assert.That(copy.FieldType, Is.EqualTo(field.FieldType), field.Name);
            }
            foreach (var field in previous.GetFields(Fields))
            {
                if (field.Name == nameof(UHPAGaitInput.Mantle)) continue;
                Assert.That(typeof(UHPAGaitInput).GetField(field.Name, Fields), Is.Not.Null,
                    $"UHPAGaitPreviousInput.{field.Name} has no UHPAGaitInput field");
            }
        }

        [Test]
        public void PreviousInputRoundTripsEveryFieldAndKeepsMantleHeader()
        {
            var random = new System.Random(1234);
            var bytes = new byte[Marshal.SizeOf<UHPAGaitInput>()];
            random.NextBytes(bytes);
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            UHPAGaitInput input;
            try { input = Marshal.PtrToStructure<UHPAGaitInput>(handle.AddrOfPinnedObject()); }
            finally { handle.Free(); }
            input.Mantle.Active = 1;
            input.Mantle.Time = .625f;
            input.Mantle.Plan.Valid = 1;

            var back = UHPAGaitPreviousInput.From(input).ToInput();

            foreach (var field in typeof(UHPAGaitInput).GetFields(Fields))
            {
                if (field.Name == nameof(UHPAGaitInput.Mantle)) continue;
                AssertSame(field.GetValue(input), field.GetValue(back), field.Name);
            }
            Assert.That(back.Mantle.Active, Is.EqualTo(1));
            Assert.That(back.Mantle.Time, Is.EqualTo(.625f));
            Assert.That(back.Mantle.Plan.Valid, Is.EqualTo(1), "Plan.Valid is the only plan content kept");
            Assert.That(back.Mantle.Plan.Height, Is.Zero);
        }

        private static void AssertSame(object expected, object actual, string path)
        {
            var type = expected.GetType();
            if (type.IsPrimitive || type.IsEnum)
            {
                if (expected is float f) Assert.That(BitConverter.SingleToInt32Bits((float)actual), Is.EqualTo(BitConverter.SingleToInt32Bits(f)), path);
                else Assert.That(actual, Is.EqualTo(expected), path);
                return;
            }
            foreach (var field in type.GetFields(Fields))
                AssertSame(field.GetValue(expected), field.GetValue(actual), path + "." + field.Name);
        }
    }
}
