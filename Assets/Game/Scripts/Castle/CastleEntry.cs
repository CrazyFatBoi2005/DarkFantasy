using System;
using Unity.Netcode;

namespace DarkFantasy.Castle
{
    /// <summary>Replicated per-player economy row (the server alone writes it).</summary>
    public struct CastleEntry : INetworkSerializable, IEquatable<CastleEntry>
    {
        public const byte FirstPickFlag = 1;
        public ulong ClientId;
        public int Balance;
        /// <summary>Bit per <see cref="TutorialStep"/> completed in the tutorial.</summary>
        public byte Steps;
        public byte Flags;
        public bool FirstPick => (Flags & FirstPickFlag) != 0;
        public bool HasStep(TutorialStep step) => (Steps & (1 << (int)step)) != 0;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId); serializer.SerializeValue(ref Balance);
            serializer.SerializeValue(ref Steps); serializer.SerializeValue(ref Flags);
        }
        public bool Equals(CastleEntry other) => ClientId == other.ClientId && Balance == other.Balance && Steps == other.Steps && Flags == other.Flags;
        public override bool Equals(object obj) => obj is CastleEntry other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Balance, Steps, Flags);
    }
}
