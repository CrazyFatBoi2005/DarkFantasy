using UnityEngine;
namespace UHPA.Playground
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LabHeldItem : MonoBehaviour
    {
        [SerializeField, Tooltip("Failure injection for the release handshake test.")] private bool releaseAllowed = true;
        private Rigidbody body;
        public bool ReleaseAllowed
        {
            get => releaseAllowed; set => releaseAllowed = value;
        }
        public int DropCount
        {
            get; private set;
        }
        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }
        public void Attach()
        {
            if (body == null)
                body = GetComponent<Rigidbody>();
            body.isKinematic = true;
        }
        public bool Drop(Vector3 velocity, Vector3 angularVelocity)
        {
            if (!releaseAllowed)
                return false;
            if (body == null)
                body = GetComponent<Rigidbody>();
            transform.SetParent(null, true);
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;
            DropCount++;
            return true;
        }
    }
}
