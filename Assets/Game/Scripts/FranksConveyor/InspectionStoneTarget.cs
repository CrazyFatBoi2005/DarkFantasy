using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    // A solid target lets the ordinary swept stone bounce off the animal. The sorting volume
    // and passive pen animals keep their existing interaction and movement colliders.
    [DisallowMultipleComponent]
    public sealed class InspectionStoneTarget : MonoBehaviour
    {
        internal static InspectionStoneTarget Fit(GameObject animal)
        {
            var clearance = animal.GetComponent<BoxCollider>();
            var marker = animal.transform.Find("InspectionPoint");
            if (!clearance || !marker) return null;
            var root = new GameObject("Inspection stone target");
            root.transform.SetParent(animal.transform, false);
            var target = root.AddComponent<InspectionStoneTarget>();

            Vector3 size = clearance.size;
            float radius = Mathf.Min(size.x, size.y) * .47f;
            var torso = root.AddComponent<CapsuleCollider>();
            torso.direction = 2;
            torso.center = clearance.center;
            torso.radius = radius;
            torso.height = Mathf.Max(2f * radius, size.z);
            var head = root.AddComponent<SphereCollider>();
            head.center = Vector3.Lerp(animal.transform.InverseTransformPoint(marker.position), clearance.center, .16f);
            head.radius = radius * .64f;
            root.SetActive(false);
            return target;
        }
    }
}
