using UnityEngine;
using DarkFantasy.Skeleton;

namespace DarkFantasy
{
    [CreateAssetMenu(menuName="Dark Fantasy/Artifacts/Effects/Disassemble Skeleton")]
    public sealed class DisassembleSkeletonEffect : ArtifactGameplayEffect
    {
        public override string ConflictKey => "skeleton-assembly";
        public override bool CanApply(ArtifactEffectContext context,out string reason)
        {
            var body=context.Target ? context.Target.GetComponent<SkeletonBody>() : null;
            bool can=ArtifactSkeletonDisassembly.CanApply(body);
            reason=can ? null : "Target has no detachable skeleton parts";
            return can;
        }
        public override bool CanPreview(ArtifactEffectContext context,out string reason)
        {
            var body=context.Target?context.Target.GetComponent<SkeletonBody>():null;
            bool valid=body&&body.World&&!(body.GetComponent<PigTransformation>()?.Active??false)&&ArtifactSkeletonDisassembly.HasDetachableParts(body.World.State,body.BodyId);
            reason=valid?null:"Target has no detachable skeleton parts";return valid;
        }
        public override void Apply(ArtifactEffectContext context)
        {
            if (!ArtifactSkeletonDisassembly.Apply(context.Target ? context.Target.GetComponent<SkeletonBody>() : null))
                throw new System.InvalidOperationException("Disassembly target changed after validation");
        }
    }
}
