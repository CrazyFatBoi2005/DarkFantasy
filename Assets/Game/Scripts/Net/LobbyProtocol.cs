using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace DarkFantasy.Net
{
    /// <summary>One row of the lobby list.</summary>
    public struct LobbyMember : IEquatable<LobbyMember>
    {
        public ulong ClientId;
        public string Name;
        public bool Ready;

        public bool Equals(LobbyMember other) =>
            ClientId == other.ClientId && Name == other.Name && Ready == other.Ready;

        public override bool Equals(object obj) => obj is LobbyMember other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Name, Ready);
        public override string ToString() => $"{ClientId}:{Name}{(Ready ? " [ready]" : "")}";
    }

    /// <summary>
    /// Wire format for the lobby snapshot. The host never sends deltas — the list is a handful of
    /// rows that changes a few times per session, so a full resend is cheaper to write than a diff
    /// and cannot desync.
    /// </summary>
    public static class LobbyCodec
    {
        public const int MaxNameChars = 16;

        /// <summary>id + 4-byte string length + UTF-16 chars + ready flag.</summary>
        public const int MaxMemberBytes = 8 + 4 + MaxNameChars * 2 + 1;

        /// <summary>member count + started flag.</summary>
        public const int HeaderBytes = 4 + 1;

        public static int MaxPayloadBytes(int memberCount) => HeaderBytes + MaxMemberBytes * memberCount;

        public static string ClampName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Player";
            raw = raw.Trim();
            return raw.Length <= MaxNameChars ? raw : raw.Substring(0, MaxNameChars);
        }

        public static void Write(FastBufferWriter writer, IReadOnlyList<LobbyMember> members, bool started)
        {
            writer.WriteValueSafe(members.Count);
            writer.WriteValueSafe(started);
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                writer.WriteValueSafe(m.ClientId);
                writer.WriteValueSafe(ClampName(m.Name));
                writer.WriteValueSafe(m.Ready);
            }
        }

        public static void Read(FastBufferReader reader, List<LobbyMember> into, out bool started)
        {
            reader.ReadValueSafe(out int count);
            reader.ReadValueSafe(out started);
            into.Clear();
            for (int i = 0; i < count; i++)
            {
                var m = new LobbyMember();
                reader.ReadValueSafe(out m.ClientId);
                reader.ReadValueSafe(out m.Name);
                reader.ReadValueSafe(out m.Ready);
                into.Add(m);
            }
        }
    }
}
