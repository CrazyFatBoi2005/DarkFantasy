using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Box volume tested by position, not by physics callbacks: a remote player's body on the server is moved
    /// by transform replication, which is not a reliable source of trigger events.
    /// </summary>
    public sealed class TutorialVolume : MonoBehaviour
    {
        [SerializeField] private Vector3 center;
        [SerializeField] private Vector3 size = new Vector3(3f, 3f, 3f);

        public Vector3 Center => center;
        public Vector3 Size => size;
        public void Configure(Vector3 localCenter, Vector3 localSize) { center = localCenter; size = localSize; }

        public bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world) - center;
            var half = size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        public Vector3 WorldCenter => transform.TransformPoint(center);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(.6f, .3f, 1f, .6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(center, size);
        }
    }
}
