using UnityEngine;
namespace DarkFantasy
{
    [CreateAssetMenu(menuName="Dark Fantasy/Artifacts/Effects/Pig transformation")]
    public sealed class PigTransformationEffect : ArtifactGameplayEffect
    {
        [SerializeField, Min(.1f), Tooltip("Seconds in pig form after a successful hit.")] private float duration=5f;
        public float Duration => duration;
        public override string ConflictKey => "player-form";
        public override bool CanApply(ArtifactEffectContext context,out string reason)
        {
            var form=context.Target?context.Target.GetComponent<PigTransformation>():null;
            bool self=context.Actor&&context.Target&&(context.Actor==context.Target.transform||context.Actor.IsChildOf(context.Target.transform));
            bool valid=!self&&context.Actor&&form&&form.CanBeTargeted&&float.IsFinite(duration)&&duration>0;
            reason=valid?null:"Нужен другой игрок, способный превратиться";return valid;
        }
        public override void Apply(ArtifactEffectContext context)
        {
            if(!CanApply(context,out var reason)||!context.Target.GetComponent<PigTransformation>().TryTransform(duration))throw new System.InvalidOperationException(reason??"Pig form rejected");
        }
    }
}
