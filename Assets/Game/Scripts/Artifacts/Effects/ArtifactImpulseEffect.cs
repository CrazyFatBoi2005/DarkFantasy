using UnityEngine;

namespace DarkFantasy
{
    [CreateAssetMenu(menuName="Dark Fantasy/Artifacts/Effects/Impulse")]
    public sealed class ArtifactImpulseEffect : ArtifactGameplayEffect
    {
        [SerializeField, Min(0)] private float strength = 3;
        [SerializeField] private float upward = .5f;
        public override bool CanApply(ArtifactEffectContext context,out string reason)
        {
            var body=context.Target ? context.Target.GetComponent<Rigidbody>() : null;
            bool valid=body && !body.isKinematic && float.IsFinite(strength) && strength >= 0 && float.IsFinite(upward);
            reason=valid ? null : "Target has no dynamic body";return valid;
        }
        public override void Apply(ArtifactEffectContext context)
        {
            var body=context.Target.GetComponent<Rigidbody>();
            Vector3 direction=context.Actor ? context.Target.Position-context.Actor.position : Vector3.forward;
            body.AddForce((direction.normalized+Vector3.up*upward)*strength,ForceMode.Impulse);
        }
    }
}
