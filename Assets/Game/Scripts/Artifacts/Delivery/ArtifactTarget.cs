using UnityEngine;
using Unity.Netcode;
using DarkFantasy.Skeleton;
using DarkFantasy.Interaction;

namespace DarkFantasy
{
    [System.Flags] public enum ArtifactRelationship { None = 0, Self = 1, Ally = 2, Enemy = 4, Neutral = 8, Object = 16, All = 31 }
    public enum ArtifactTargetMode { Self, Aim, Point, AreaAtPoint, AreaAtUser }
    public interface IArtifactCapability { bool SupportsArtifact(string capability); }

    [DisallowMultipleComponent]
    public sealed class ArtifactTarget : MonoBehaviour
    {
        [SerializeField] private ulong offlineId;
        [SerializeField] private int team;
        [SerializeField] private bool isCreature = true;
        [SerializeField] private Transform aimPoint;
        [SerializeField] private string[] capabilities = System.Array.Empty<string>();
        private static ulong nextRuntimeId;
        private static int epoch;
        private int assignedEpoch=-1;
        private ulong runtimeId;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetIds(){nextRuntimeId=0;epoch++;}
        public ulong Id
        {
            get
            {
                var n=GetComponent<NetworkObject>();if(n&&n.IsSpawned)return n.NetworkObjectId+1;
                if(offlineId!=0)return offlineId;
                if(assignedEpoch!=epoch){runtimeId=(1UL<<63)|++nextRuntimeId;assignedEpoch=epoch;}
                return runtimeId;
            }
        }
        public int Team => team;
        public bool IsCreature => isCreature;
        public Vector3 Position => aimPoint ? aimPoint.position : transform.position;
        private void Start()
        {
            var physical = InteractionVolume.FindPhysical(this);
            // The player capsule changes with crouch and polymorph. Fixed prop volumes can be authored independently.
            if (physical && physical is not CharacterController) InteractionVolume.Ensure(this, physical);
        }
        public bool Supports(string capability)
        {
            if (string.IsNullOrEmpty(capability)) return true;
            if (capability == "disassemble" && GetComponent<SkeletonBody>()) return true;
            foreach (string value in capabilities) if (value == capability) return true;
            foreach (var c in GetComponents<MonoBehaviour>()) if (c is IArtifactCapability provider && provider.SupportsArtifact(capability)) return true;
            return false;
        }
        public static ArtifactRelationship Relation(ArtifactTarget actor, ArtifactTarget target)
        {
            if (!target) return ArtifactRelationship.None;
            if (actor == target) return ArtifactRelationship.Self;
            if (!target.isCreature) return ArtifactRelationship.Object;
            if (!actor || actor.team == 0 || target.team == 0) return ArtifactRelationship.Neutral;
            return actor.team == target.team ? ArtifactRelationship.Ally : ArtifactRelationship.Enemy;
        }
    }
}
