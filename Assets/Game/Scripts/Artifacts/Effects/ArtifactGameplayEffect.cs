using UnityEngine;
using DarkFantasy.Skeleton;

namespace DarkFantasy
{
    public readonly struct ArtifactEffectContext
    {
        public readonly Transform Actor;
        public readonly ArtifactTarget Target;
        public readonly Vector3 Point;
        public readonly ulong ActivationId;
        public readonly int Tick;
        public ArtifactEffectContext(Transform actor,ArtifactTarget target,Vector3 point,ulong activationId=0,int tick=0)
        { Actor=actor;Target=target;Point=point;ActivationId=activationId;Tick=tick; }
    }
    public abstract class ArtifactGameplayEffect : ScriptableObject
    {
        [SerializeField] private bool optional;
        public bool Optional => optional;
        public virtual string ConflictKey => null;
        public abstract bool CanApply(ArtifactEffectContext context,out string reason);
        public virtual bool CanPreview(ArtifactEffectContext context,out string reason) => CanApply(context,out reason);
        public abstract void Apply(ArtifactEffectContext context);
    }
}
