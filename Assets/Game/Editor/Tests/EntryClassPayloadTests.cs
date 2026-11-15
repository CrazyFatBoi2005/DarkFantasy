using DarkFantasy.Net;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class EntryClassPayloadTests
    {
        [Test] public void ValidClassesRoundTrip()
        {
            foreach (ushort id in new ushort[] { 1, 2, 4, 64 })
            {
                Assert.That(EntryClassPayload.TryDecode(EntryClassPayload.Encode(id), out ushort decoded), Is.True);
                Assert.That(decoded, Is.EqualTo(id));
            }
        }
        [Test] public void AnUnassignedClassCannotEnterThePayload()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => EntryClassPayload.Encode(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => EntryClassPayload.Encode(65));
        }
        [Test] public void MissingTruncatedOrUnsupportedPayloadsAreRejected()
        {
            foreach (var bytes in new[] { new byte[0], new byte[6], new byte[] { 68, 70, 67, 1, 1 },
                new byte[] { 68, 70, 67, 2, 1, 0 }, new byte[] { 68, 70, 67, DarkFantasy.Equipment.EquipmentRules.SnapshotVersion, 65, 0 } })
            {
                Assert.That(EntryClassPayload.TryDecode(bytes, out ushort id), Is.False);
                Assert.That(id, Is.Zero);
            }
            Assert.That(EntryClassPayload.TryDecode(null, out _), Is.False);
        }
        [Test] public void ClassEntryPayloadRequiresTheCurrentEquipmentProtocol()
        {
            byte[] payload = EntryClassPayload.Encode(1);
            Assert.That(payload[3], Is.EqualTo(DarkFantasy.Equipment.EquipmentRules.SnapshotVersion));
            foreach (byte oldVersion in new byte[] { 1, 2, 255 })
            {
                payload[3] = oldVersion;
                Assert.That(EntryClassPayload.TryDecode(payload, out _), Is.False);
            }
        }    }
}
