using System;
using Unity.Netcode;

namespace DarkFantasy.Map
{
    public struct MapReadingState : INetworkSerializable, IEquatable<MapReadingState>
    {
        private ulong author;
        private bool reading, immediate;
        private int floor;
        private uint revision;
        public ulong Author => author;
        public bool IsReading => reading;
        public bool Immediate => immediate;
        public int Floor => floor;
        public uint Revision => revision;
        public MapReadingState(ulong author, bool reading, bool immediate, int floor = 0, uint revision = 0)
        { this.author = author; this.reading = reading; this.immediate = !reading && immediate; this.floor = floor; this.revision = revision; }
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref author);
            serializer.SerializeValue(ref reading);
            serializer.SerializeValue(ref immediate);
            serializer.SerializeValue(ref floor);
            serializer.SerializeValue(ref revision);
        }
        public bool Equals(MapReadingState other) => author == other.author && reading == other.reading && immediate == other.immediate && floor == other.floor && revision == other.revision;
        public override bool Equals(object obj) => obj is MapReadingState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(author, reading, immediate, floor, revision);
    }
}
