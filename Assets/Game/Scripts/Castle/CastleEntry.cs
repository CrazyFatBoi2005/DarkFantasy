using System;
using Unity.Netcode;

namespace DarkFantasy.Castle
{
    /// <summary>Replicated per-player economy row (the server alone writes it).</summary>
    public struct CastleEntry : INetworkSerializable, IEquatable<CastleEntry>
    {
        public const byte FirstPickFlag = 1;
        public const byte InspectedFlag = 2;
        public ulong ClientId;
        public int Balance;
        /// <summary>Bit per <see cref="TutorialStep"/> completed in the tutorial.</summary>
        public byte Steps;
        public byte Flags;
        /// <summary>Bit per step whose real system is missing for this player (the obstacle is open and pays nothing).</summary>
        public byte Skipped;
        /// <summary>Corridor index plus one; 0 means the player has no corridor (a veteran who is free in the hub).</summary>
        public byte CorridorPlusOne;
        /// <summary>The item bought as the first pick (0 before it).</summary>
        public ushort FirstItem;

        public bool FirstPick => (Flags & FirstPickFlag) != 0;
        public bool Inspected => (Flags & InspectedFlag) != 0;
        public int Corridor => CorridorPlusOne - 1;
        public bool HasStep(TutorialStep step) => step != TutorialStep.None && (Steps & (1 << (int)step)) != 0;
        public bool IsSkipped(TutorialStep step) => step != TutorialStep.None && (Skipped & (1 << (int)step)) != 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId); serializer.SerializeValue(ref Balance);
            serializer.SerializeValue(ref Steps); serializer.SerializeValue(ref Flags);
            serializer.SerializeValue(ref Skipped); serializer.SerializeValue(ref CorridorPlusOne);
            serializer.SerializeValue(ref FirstItem);
        }

        public bool Equals(CastleEntry other) =>
            ClientId == other.ClientId && Balance == other.Balance && Steps == other.Steps && Flags == other.Flags &&
            Skipped == other.Skipped && CorridorPlusOne == other.CorridorPlusOne && FirstItem == other.FirstItem;
        public override bool Equals(object obj) => obj is CastleEntry other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Balance, Steps, Flags, Skipped, CorridorPlusOne, FirstItem);
    }
}
