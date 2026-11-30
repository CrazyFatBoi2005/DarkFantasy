using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    // The shared server-clock carriage pose drives the portcullis on every observer, including late joiners.
    [DefaultExecutionOrder(200)]
    public sealed class FreightTunnelGate : MonoBehaviour
    {
        [SerializeField] private Transform carriage;
        [SerializeField] private Transform leaf;

        private void LateUpdate()
        {
            if (!carriage || !leaf) return;
            var local = transform.InverseTransformPoint(carriage.position);
            float open = Mathf.Abs(local.x) < 2f ? Mathf.InverseLerp(4.65f, 1.80f, Mathf.Abs(local.z)) : 0f;
            leaf.localPosition = Vector3.up * (3.18f * Mathf.SmoothStep(0f, 1f, open));
        }
    }
}
