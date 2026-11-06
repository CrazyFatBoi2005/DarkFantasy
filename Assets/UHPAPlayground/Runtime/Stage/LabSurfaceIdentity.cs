using UnityEngine;
namespace UHPA.Playground
{
    public sealed class LabSurfaceIdentity : MonoBehaviour
    {
        [SerializeField, Tooltip("Stable scenario identifier, independent of runtime instance IDs.")] private string surfaceId;
        public string Id => surfaceId;
        public void Initialize(string id)
        {
            surfaceId = id;
        }
        public Vector3 ToLocalPoint(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint);
        public Vector3 ToWorldPoint(Vector3 localPoint) => transform.TransformPoint(localPoint);
    }
}
