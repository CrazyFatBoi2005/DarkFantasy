using UnityEngine;

namespace DarkFantasy
{
    [RequireComponent(typeof(NetworkArtifact))]
    public sealed class ArtifactEventTrigger : MonoBehaviour
    {
        [SerializeField, Tooltip("Explicit actor for scripted activation; collision actor is used when empty.")]
        private Transform source;
        [SerializeField] private ArtifactUseMode mode;
        [SerializeField] private bool onCollision;
        [SerializeField, Min(0)] private float minimumImpactSpeed = 1;
        private ulong sequence;
        public bool TriggerFrom(Transform actor)
        {
            var artifact = GetComponent<NetworkArtifact>();
            if (!actor || artifact.IsSpawned && !artifact.IsServer) return false;
            var direction = transform.position - actor.position;
            if (direction.sqrMagnitude < .001f) direction = actor.forward;
            return artifact.ServerEventUse(mode, actor, new Ray(actor.position, direction.normalized), ++sequence);
        }
        public void Trigger() { if (source) TriggerFrom(source); }
        private void OnCollisionEnter(Collision collision)
        {
            if (!onCollision || collision.relativeVelocity.sqrMagnitude < minimumImpactSpeed * minimumImpactSpeed) return;
            var target = collision.collider.GetComponentInParent<ArtifactTarget>();
            TriggerFrom(source ? source : target ? target.transform : null);
        }
    }
}
