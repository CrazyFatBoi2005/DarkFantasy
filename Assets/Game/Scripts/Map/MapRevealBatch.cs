using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Map
{
    public struct MapRevealBatch : INetworkSerializable, IEquatable<MapRevealBatch>
    {
        private Vector4 a, b, c, d;
        private byte count;
        public int Count => count;
        public Vector4 Get(int index) => index == 0 ? a : index == 1 ? b : index == 2 ? c : d;
        public static MapRevealBatch From(IReadOnlyList<Vector4> values, int start)
        {
            int n = Mathf.Min(4, values.Count - start);
            return new MapRevealBatch { count = (byte)n, a = values[start],
                b = n > 1 ? values[start + 1] : default, c = n > 2 ? values[start + 2] : default,
                d = n > 3 ? values[start + 3] : default };
        }
        public bool Equals(MapRevealBatch other) => count == other.count && a.Equals(other.a)
            && b.Equals(other.b) && c.Equals(other.c) && d.Equals(other.d);
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref count); serializer.SerializeValue(ref a);
            serializer.SerializeValue(ref b); serializer.SerializeValue(ref c); serializer.SerializeValue(ref d);
        }
    }
}
