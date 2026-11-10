using DarkFantasy.Skeleton;

namespace DarkFantasy
{
    public static class ArtifactSkeletonDisassembly
    {
        public static bool HasDetachableParts(SkeletonAssemblyState state, ulong body)
            => state != null && (state.Installed(body,SkeletonSlot.Skull) != null || state.Installed(body,SkeletonSlot.LeftArm) != null || state.Installed(body,SkeletonSlot.RightArm) != null);
        public static bool CanApply(SkeletonBody body)
            => body && !(body.GetComponent<PigTransformation>()?.Active ?? false) && body.World && body.World.Authority && body.World.Body(body.BodyId) == body && HasDetachableParts(body.World.State,body.BodyId);
        public static bool Apply(SkeletonBody body)
        {
            // Disassemble itself drops carried items; never call it as a query.
            return CanApply(body) && body.World.Disassemble(body.BodyId);
        }
    }
}
