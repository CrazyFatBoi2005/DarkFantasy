using Unity.Netcode;
namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactTransportProbeEffect : ArtifactGameplayEffect
    {
        public static bool Allowed = true;
        public static int ServerApplications;
        public override bool CanApply(ArtifactEffectContext context, out string reason) { reason = Allowed ? null : "Probe target refused"; return Allowed && context.Target; }
        public override void Apply(ArtifactEffectContext context)
        {
            var actor = context.Actor.GetComponent<NetworkObject>();
            if (actor && actor.NetworkManager && actor.NetworkManager.IsServer) ServerApplications++;
            else throw new System.InvalidOperationException("Client executed authoritative effect");
        }
    }
}
