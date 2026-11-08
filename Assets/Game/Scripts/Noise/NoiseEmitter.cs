using UnityEngine;
namespace DarkFantasy.Noise
{
    public sealed class NoiseEmitter : MonoBehaviour
    {
        [SerializeField] NoiseChannel channel;
        [SerializeField] NoiseKind kind = NoiseKind.Impact;
        [SerializeField, Range(0, 1)] float intensity = .8f;
        public NoiseKind Kind => kind;
        public void Configure(NoiseChannel target, NoiseKind category) { channel = target; kind = category; }
        public bool Emit() => channel != null && channel.Submit(new NoiseEvent(name, transform.position, Time.unscaledTimeAsDouble, intensity, kind));
    }
}
