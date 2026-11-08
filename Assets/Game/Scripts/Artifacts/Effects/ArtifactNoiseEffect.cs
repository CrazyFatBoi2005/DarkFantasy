using DarkFantasy.Noise;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Artifacts/Effects/Gameplay noise")]
    public sealed class ArtifactNoiseEffect : ArtifactGameplayEffect
    {
        [SerializeField, Range(0, 1)] private float intensity = .5f;
        [SerializeField] private NoiseKind kind = NoiseKind.Mechanism;
        private static NoiseChannel Channel(Transform actor)
        {
            if (!actor) return null;
            foreach (var root in actor.gameObject.scene.GetRootGameObjects())
            { var channel = root.GetComponentInChildren<NoiseChannel>(); if (channel) return channel; }
            return null;
        }
        public override bool CanApply(ArtifactEffectContext context, out string reason)
        {
            var network = context.Actor ? context.Actor.GetComponent<NetworkObject>() : null;
            bool allowed = context.Actor && Channel(context.Actor) && float.IsFinite(intensity) && intensity >= 0 && intensity <= 1
                && kind != NoiseKind.Microphone && (!network || !network.IsSpawned || network.NetworkManager.IsServer);
            reason = allowed ? null : "Gameplay noise requires an authoritative scene channel";
            return allowed;
        }
        public override void Apply(ArtifactEffectContext context)
        {
            var network = context.Actor.GetComponent<NetworkObject>();
            double now = network && network.IsSpawned ? network.NetworkManager.ServerTime.Time : Time.timeAsDouble;
            Channel(context.Actor).Submit(new NoiseEvent("artifact:" + context.ActivationId + ":" + context.Tick, context.Point, now, intensity, kind));
        }
    }
}
