using System.Collections.Generic;
using DarkFantasy.Net;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;

namespace DarkFantasy.EditorTests
{
    public class LobbyProtocolTests
    {
        static List<LobbyMember> Roundtrip(IReadOnlyList<LobbyMember> sent, bool started, out bool readStarted)
        {
            var received = new List<LobbyMember>();
            var writer = new FastBufferWriter(LobbyCodec.MaxPayloadBytes(sent.Count), Allocator.Temp);
            using (writer)
            {
                LobbyCodec.Write(writer, sent, started);
                var reader = new FastBufferReader(writer, Allocator.Temp);
                using (reader)
                {
                    LobbyCodec.Read(reader, received, out readStarted);
                }
            }

            return received;
        }

        [Test]
        public void Roundtrip_PreservesEveryMemberAndTheStartedFlag()
        {
            var sent = new List<LobbyMember>
            {
                new LobbyMember { ClientId = 0, Name = "Host", Ready = true },
                new LobbyMember { ClientId = 7, Name = "Guest", Ready = false },
                new LobbyMember { ClientId = 18446744073709551615, Name = "Edge", Ready = true }
            };

            var received = Roundtrip(sent, started: true, out bool started);

            Assert.IsTrue(started);
            CollectionAssert.AreEqual(sent, received);
        }

        [Test]
        public void Roundtrip_EmptyLobbyIsLegal()
        {
            var received = Roundtrip(new List<LobbyMember>(), started: false, out bool started);

            Assert.IsFalse(started);
            Assert.AreEqual(0, received.Count);
        }

        /// <summary>The budget must survive the worst case, or a long name overflows the buffer at runtime.</summary>
        [Test]
        public void MaxPayloadBytes_FitsClampedNamesAtFullLength()
        {
            var sent = new List<LobbyMember>();
            for (int i = 0; i < 8; i++)
            {
                sent.Add(new LobbyMember
                {
                    ClientId = (ulong)i,
                    Name = new string('W', LobbyCodec.MaxNameChars),
                    Ready = i % 2 == 0
                });
            }

            var received = Roundtrip(sent, started: false, out _);

            CollectionAssert.AreEqual(sent, received);
        }

        [Test]
        public void ClampName_TrimsOverlongNamesAndFallsBackOnBlanks()
        {
            Assert.AreEqual("Player", LobbyCodec.ClampName("   "));
            Assert.AreEqual("Player", LobbyCodec.ClampName(null));
            Assert.AreEqual(LobbyCodec.MaxNameChars, LobbyCodec.ClampName(new string('W', 64)).Length);
            Assert.AreEqual("Vlad", LobbyCodec.ClampName("  Vlad  "));
        }

        /// <summary>A name written over the cap must still decode to the clamped form on the far side.</summary>
        [Test]
        public void Roundtrip_ClampsNamesLongerThanTheCap()
        {
            var sent = new List<LobbyMember>
            {
                new LobbyMember { ClientId = 3, Name = new string('W', 200), Ready = false }
            };

            var received = Roundtrip(sent, started: false, out _);

            Assert.AreEqual(LobbyCodec.MaxNameChars, received[0].Name.Length);
        }
    }
}
