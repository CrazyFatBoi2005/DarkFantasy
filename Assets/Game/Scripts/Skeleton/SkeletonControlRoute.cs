using System;
using Unity.Netcode;

namespace DarkFantasy.Skeleton
{
    public struct SkeletonRouteStamp : INetworkSerializable, IEquatable<SkeletonRouteStamp>
    {
        public uint OwnSkullRevision, ResidentSkullRevision;
        public ulong ResidentSkull;
        public bool Equals(SkeletonRouteStamp other) => OwnSkullRevision == other.OwnSkullRevision
            && ResidentSkullRevision == other.ResidentSkullRevision && ResidentSkull == other.ResidentSkull;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref OwnSkullRevision); s.SerializeValue(ref ResidentSkullRevision); s.SerializeValue(ref ResidentSkull);
        }
    }

    /// <summary>Identity routing is independent of input devices, rendering and transport ownership.</summary>
    public readonly struct SkeletonControlRoute
    {
        public readonly ulong ActionBody, CameraBody, ReferencePlayer;
        public readonly bool CanAct;
        public bool IsForeign => CameraBody != 0 && CameraBody != ActionBody;
        private SkeletonControlRoute(ulong actionBody, ulong cameraBody, ulong reference, bool allowed)
        { ActionBody = actionBody; CameraBody = cameraBody; ReferencePlayer = reference; CanAct = allowed; }
        public static SkeletonControlRoute Resolve(ulong player, PartLocation ownSkullLocation, ulong ownSkullTarget,
            ulong residentPlayer, bool playerConnected, bool residentConnected)
            => new SkeletonControlRoute(player, ownSkullLocation == PartLocation.Installed ? ownSkullTarget : 0,
                residentPlayer, playerConnected && residentConnected && ownSkullLocation == PartLocation.Installed
                    && ownSkullTarget != 0 && residentPlayer != 0);
    }
}
