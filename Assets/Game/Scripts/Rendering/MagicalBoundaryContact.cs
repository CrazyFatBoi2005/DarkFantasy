using UnityEngine;

namespace DarkFantasy.Rendering
{
    [DisallowMultipleComponent]
    public sealed class MagicalBoundaryContact : MonoBehaviour
    {
        private static readonly int Contact = Shader.PropertyToID("_Contact");

        [SerializeField] private MeshRenderer curtain;
        [SerializeField, Min(.01f)] private float revealSeconds = .18f;
        [SerializeField, Min(.01f)] private float fadeSeconds = .36f;
        [Tooltip("Keeps the effect steady across gaps between controller hit callbacks.")]
        [SerializeField, Min(0f)] private float contactGraceSeconds = .07f;

        private MaterialPropertyBlock properties;
        private Vector3 contactPoint;
        private float lastContact = float.NegativeInfinity;
        private float strength;

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            curtain.enabled = false;
        }

        internal void ShowContact(ControllerColliderHit hit)
        {
            var point = hit.point;
            var body = hit.controller.bounds;
            point.y = Mathf.Lerp(body.min.y, body.max.y, .72f);
            contactPoint = point - Vector3.Project(point - transform.position, transform.forward);
            lastContact = Time.time;
        }

        private void LateUpdate()
        {
            bool touching = Time.time - lastContact <= contactGraceSeconds;
            float previousStrength = strength;
            strength = Mathf.MoveTowards(strength, touching ? 1f : 0f,
                Time.deltaTime / (touching ? revealSeconds : fadeSeconds));

            if (strength <= 0f)
            {
                if (previousStrength > 0f) curtain.enabled = false;
                return;
            }

            properties.SetVector(Contact, new Vector4(contactPoint.x, contactPoint.y, contactPoint.z, strength));
            curtain.SetPropertyBlock(properties);
            if (previousStrength <= 0f) curtain.enabled = true;
        }

        private void OnDisable()
        {
            lastContact = float.NegativeInfinity;
            strength = 0f;
            curtain.enabled = false;
        }
    }
}
