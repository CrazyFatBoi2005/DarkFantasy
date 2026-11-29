using System;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FrankHuntRoom : MonoBehaviour
    {
        [SerializeField, Tooltip("Trigger volumes that cover the walkable parts of one room.")]
        private BoxCollider[] areas = Array.Empty<BoxCollider>();
        [SerializeField, Tooltip("Walkable point Frank investigates when he hears this room from outside.")]
        private Transform investigationPoint;

        public Transform InvestigationPoint => investigationPoint;

        public bool Contains(Vector3 position)
        {
            foreach (var area in areas)
            {
                if (!area) continue;
                Vector3 relative = area.transform.InverseTransformPoint(position) - area.center;
                Vector3 half = area.size * .5f;
                if (Mathf.Abs(relative.x) <= half.x && relative.y >= -half.y &&
                    relative.y < half.y && Mathf.Abs(relative.z) <= half.z)
                    return true;
            }
            return false;
        }

        public void Configure(BoxCollider[] roomAreas, Transform arrival)
        {
            areas = roomAreas;
            investigationPoint = arrival;
        }
    }
}
