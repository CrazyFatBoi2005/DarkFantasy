using Unity.Collections;
using Unity.Netcode;

namespace DarkFantasy.Hints
{
    /// <summary>Everything a recipient needs to play one run. Sent only to the listeners of the run.</summary>
    public struct HintRunStartMsg : INetworkSerializable
    {
        public uint RunId;
        public FixedString64Bytes EncounterId;
        public FixedString64Bytes RouteId;
        public FixedString64Bytes Speaker;
        public byte Audience, Focus, Arrival;
        public float Arrive, Perch, Speak, Leave;
        public int Listeners;
        /// <summary>Phrases joined by the record separator (U+001E).</summary>
        public string Texts;
        public string AudioKeys;
        public float[] LineSeconds, LineVoiceTempos;

        public const char Separator = '\u001E';

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref RunId);
            serializer.SerializeValue(ref EncounterId);
            serializer.SerializeValue(ref RouteId);
            serializer.SerializeValue(ref Speaker);
            serializer.SerializeValue(ref Audience);
            serializer.SerializeValue(ref Focus);
            serializer.SerializeValue(ref Arrival);
            serializer.SerializeValue(ref Arrive);
            serializer.SerializeValue(ref Perch);
            serializer.SerializeValue(ref Speak);
            serializer.SerializeValue(ref Leave);
            serializer.SerializeValue(ref Listeners);
            if (serializer.IsWriter) { Texts = Texts ?? string.Empty; AudioKeys = AudioKeys ?? string.Empty; LineSeconds = LineSeconds ?? System.Array.Empty<float>(); LineVoiceTempos = LineVoiceTempos ?? System.Array.Empty<float>(); }
            serializer.SerializeValue(ref Texts);
            serializer.SerializeValue(ref AudioKeys);
            serializer.SerializeValue(ref LineSeconds);
            serializer.SerializeValue(ref LineVoiceTempos);
        }
    }
}
