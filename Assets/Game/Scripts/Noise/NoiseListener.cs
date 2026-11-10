using UnityEngine;
namespace DarkFantasy.Noise
{
    public sealed class NoiseListener : MonoBehaviour
    {
        [SerializeField] NoiseChannel channel;
        [SerializeField] bool allKinds = true;
        [SerializeField] NoiseKind kind = NoiseKind.Impact;
        [SerializeField, Range(0, 1)] float minimumIntensity;
        public int Count { get; private set; }
        public NoiseEvent Last { get; private set; }
        public void Configure(NoiseChannel target, bool anyKind, NoiseKind category, float minimum = 0)
        {
            Unsubscribe(); channel = target; allKinds = anyKind; kind = category; minimumIntensity = minimum;
            if (isActiveAndEnabled) Subscribe();
        }
        public static bool Matches(NoiseEvent value, bool anyKind, NoiseKind category, float minimum) =>
            (anyKind || value.Kind == category) && value.Intensity >= minimum;
        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();
        void Subscribe() { if (channel != null) { channel.Confirmed -= Receive; channel.Confirmed += Receive; } }
        void Unsubscribe() { if (channel != null) channel.Confirmed -= Receive; }
        void Receive(NoiseEvent value)
        {
            if (!Matches(value, allKinds, kind, minimumIntensity)) return;
            Last = value; Count++;
        }
    }
}
