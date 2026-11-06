using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Contacts
{
    public sealed class SupportContact
    {
        private readonly Collider collider; private readonly bool hasCollider; private readonly Vector3 point, normal;
        public BoneRole Role
        {
            get;
        }
        public Vector3 WorldPoint => hasCollider && collider != null ? collider.transform.TransformPoint(point) : point;
        public Vector3 Normal => hasCollider && collider != null ? collider.transform.TransformDirection(normal).normalized : normal;
        public bool Valid => !hasCollider || (collider != null && collider.enabled && collider.gameObject.activeInHierarchy);
        public SupportContact(BoneRole role, Vector3 worldPoint, Vector3 worldNormal, Collider surface = null)
        {
            Role = role;
            collider = surface;
            hasCollider = surface != null;
            point = hasCollider ? surface.transform.InverseTransformPoint(worldPoint) : worldPoint;
            normal = hasCollider ? surface.transform.InverseTransformDirection(worldNormal) : worldNormal;
        }
    }
}
